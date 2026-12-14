using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Boot
{
    /// <summary>启动日志中固定事件的类型；动态进度和附加信息由单独参数记录。</summary>
    public enum BootStartupEvent
    {
        /// <summary>开始记录本次应用启动。</summary>
        SessionStarted,
        /// <summary>Launcher 开始初始化。</summary>
        BootAwake,
        /// <summary>Launcher 被销毁。</summary>
        BootDestroyed,
        /// <summary>开始初始化资源。</summary>
        ResourcesStarted,
        /// <summary>资源初始化完成。</summary>
        ResourcesCompleted,
        /// <summary>开始加载游戏程序集。</summary>
        AssembliesStarted,
        /// <summary>游戏程序集加载完成。</summary>
        AssembliesCompleted,
        /// <summary>开始加载主场景。</summary>
        MainSceneStarted,
        /// <summary>主场景加载操作返回结果。</summary>
        MainSceneResult,
        /// <summary>主场景加载器完成加载。</summary>
        MainSceneCompleted,
        /// <summary>重试加载主场景。</summary>
        MainSceneRetry,
        /// <summary>主场景上报了新的初始化阶段。</summary>
        MainStageChanged,
        /// <summary>主场景已准备就绪。</summary>
        MainReady
    }

    /// <summary>
    /// 为启动故障保留排查记录：启动事件、动态进度，以及 Unity 在启动期间报告的警告、错误和异常。
    /// 日志写入 Application.persistentDataPath/Logs/boot-startup.log；启动完成或 Launcher 销毁时停止监听。
    /// 写入失败不会影响游戏启动。
    /// </summary>
    public sealed class BootStartupLogger : IDisposable
    {
        public const string FileName = "boot-startup.log";
        /// <summary>单次启动日志的字节上限；错误最多占用四分之三，剩余容量用于启动事件和进度。</summary>
        public const int DefaultMaxBytes = 256 * 1024;
        private static readonly Encoding Utf8 = new UTF8Encoding(false);
        private readonly object writeLock = new object();
        private readonly string path;
        private readonly int maxBytes;
        private readonly int errorBudget;
        private int writtenBytes;
        private int errorBytes;
        private bool active;

        /// <summary>准备本次启动日志并开始监听 Unity 的警告、错误和异常；准备失败时停用记录。</summary>
        public BootStartupLogger(string persistentRoot, string applicationVersion, string platform,
            int maxBytes = DefaultMaxBytes)
        {
            this.maxBytes = Math.Max(256, maxBytes);
            errorBudget = this.maxBytes * 3 / 4;
            try
            {
                path = Path.Combine(persistentRoot, "Logs", FileName);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, string.Empty, Utf8);
                active = true;
                RecordEvent(BootStartupEvent.SessionStarted,
                    $"ApplicationVersion={applicationVersion}; Platform={platform}");
                Application.logMessageReceivedThreaded += OnLogReceived;
            }
            catch
            {
                active = false;
                // 诊断不可用时安静降级，避免递归报错和改变启动结果。
            }
        }

        /// <summary>记录固定的启动事件，并可附带版本、地址或状态等信息。</summary>
        public void RecordEvent(BootStartupEvent eventType, string detail = null)
        {
            string eventName = GetEventName(eventType);
            if (eventName == null)
                return;

            string content = string.IsNullOrWhiteSpace(detail)
                ? eventName
                : eventName + "; " + detail;
            Append("Stage", content, false);
        }

        /// <summary>单独记录主场景提供的动态进度文本。</summary>
        public void RecordProgress(string message)
        {
            if (!string.IsNullOrWhiteSpace(message))
                Append("Progress", "Main: " + message, false);
        }

        /// <summary>记录失败代码和阶段；完整诊断详情由 Boot 错误日志保存。</summary>
        public void RecordFailure(BootFailure failure)
        {
            if (failure == null)
                return;

            Append("Failure",
                $"Code={failure.Code}; Stage={failure.Stage}; RetryScope={failure.RetryScope}", true);
        }

        private static string GetEventName(BootStartupEvent eventType)
        {
            switch (eventType)
            {
                case BootStartupEvent.SessionStarted: return "Session:Started";
                case BootStartupEvent.BootAwake: return "Boot:Awake";
                case BootStartupEvent.BootDestroyed: return "Boot:Destroyed";
                case BootStartupEvent.ResourcesStarted: return "Resources:Started";
                case BootStartupEvent.ResourcesCompleted: return "Resources:Completed";
                case BootStartupEvent.AssembliesStarted: return "Assemblies:Started";
                case BootStartupEvent.AssembliesCompleted: return "Assemblies:Completed";
                case BootStartupEvent.MainSceneStarted: return "MainScene:Started";
                case BootStartupEvent.MainSceneResult: return "MainScene:Result";
                case BootStartupEvent.MainSceneCompleted: return "MainScene:Completed";
                case BootStartupEvent.MainSceneRetry: return "MainScene:Retry";
                case BootStartupEvent.MainStageChanged: return "Main:StageChanged";
                case BootStartupEvent.MainReady: return "Main:Ready";
                default: return null;
            }
        }

        private void OnLogReceived(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert || type == LogType.Warning)
                Append(type.ToString(), message + "\n" + stack, true);
        }

        private void Append(string kind, string content, bool isError)
        {
            lock (writeLock)
            {
                if (!active) return;
                int available = maxBytes - writtenBytes;
                if (isError) available = Math.Min(available, errorBudget - errorBytes);
                if (available < 64) return;
                try
                {
                    string text = $"[{DateTimeOffset.Now:O}] [{kind}] {content}\n";
                    byte[] bytes = Utf8.GetBytes(text);
                    if (bytes.Length > available)
                    {
                        byte[] marker = Utf8.GetBytes("\n[truncated]\n");
                        int prefixBytes = available - marker.Length;
                        // 截断点避开 UTF-8 多字节字符的中间，手机读取时不产生乱码。
                        while (prefixBytes > 0 && (bytes[prefixBytes] & 0xC0) == 0x80) prefixBytes--;
                        var truncated = new byte[prefixBytes + marker.Length];
                        Buffer.BlockCopy(bytes, 0, truncated, 0, prefixBytes);
                        Buffer.BlockCopy(marker, 0, truncated, prefixBytes, marker.Length);
                        bytes = truncated;
                    }
                    using (var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read))
                        stream.Write(bytes, 0, bytes.Length);
                    writtenBytes += bytes.Length;
                    if (isError) errorBytes += bytes.Length;
                }
                catch
                {
                    // 不从 Unity 日志回调中报告写入异常，避免再次触发自身。
                }
            }
        }

        /// <summary>停止监听 Unity 日志；之后不再记录，重复调用也安全。</summary>
        public void Dispose()
        {
            lock (writeLock) active = false;
            Application.logMessageReceivedThreaded -= OnLogReceived;
        }
    }
}
