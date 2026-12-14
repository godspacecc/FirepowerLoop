using System;
using System.IO;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.Flow
{
    /// <summary>验证 Boot 诊断的会话覆盖、容量及真实日志订阅；不执行资源下载或 Player 构建。</summary>
    public sealed class BootStartupLogTests
    {
        private string root;
        private IDisposable logger;
        private Type loggerType;
        private Type eventType;
        private string LogPath => Path.Combine(root, "Logs", "boot-startup.log");

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "FirepowerLoopBootLog-" + Guid.NewGuid().ToString("N"));
            loggerType = Type.GetType("Boot.BootStartupLogger, Boot");
            Assert.That(loggerType, Is.Not.Null, "缺少 Boot 启动日志记录器。");
            eventType = Type.GetType("Boot.BootStartupEvent, Boot");
            Assert.That(eventType, Is.Not.Null, "缺少 Boot 启动日志事件类型。");
        }

        [TearDown]
        public void TearDown()
        {
            logger?.Dispose();
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        private void Begin(int maxBytes = 262144)
        {
            logger = (IDisposable)Activator.CreateInstance(loggerType, root, "0.1.18", "Android", maxBytes);
        }

        private void Record(string eventName, string detail = null)
        {
            object eventTypeValue = Enum.Parse(eventType, eventName);
            loggerType.GetMethod("RecordEvent").Invoke(logger, new[] { eventTypeValue, detail });
        }

        [Test]
        public void NewSessionOverwritesOldRunAndKeepsVersionAndStages()
        {
            Begin();
            Record("ResourcesStarted", "old-run");
            logger.Dispose();
            Begin();
            Record("MainSceneStarted", "ResourceVersion=20261009133000");
            string text = File.ReadAllText(LogPath);
            Assert.That(text, Does.Not.Contain("old-run"));
            Assert.That(text, Does.Contain("0.1.18"));
            Assert.That(text, Does.Contain("Android"));
            Assert.That(text, Does.Contain("MainScene:Started"));
            Assert.That(text, Does.Contain("20261009133000"));
        }

        [Test]
        public void UnityErrorIncludesStackAndDisposeStopsCapturing()
        {
            Begin();
            LogAssert.Expect(LogType.Error, "boot-log-first-error");
            Debug.LogError("boot-log-first-error");
            string text = File.ReadAllText(LogPath);
            Assert.That(text, Does.Contain("boot-log-first-error"));
            Assert.That(text, Does.Contain(nameof(UnityErrorIncludesStackAndDisposeStopsCapturing)));
            LogAssert.Expect(LogType.Warning, "boot-log-missing-script-warning");
            Debug.LogWarning("boot-log-missing-script-warning");
            text = File.ReadAllText(LogPath);
            Assert.That(text, Does.Contain("boot-log-missing-script-warning"));
            logger.Dispose();
            LogAssert.Expect(LogType.Error, "boot-log-after-dispose");
            Debug.LogError("boot-log-after-dispose");
            Assert.That(File.ReadAllText(LogPath), Is.EqualTo(text));
        }

        [Test]
        public void ErrorFloodStaysBoundedAndLeavesRoomForNextStage()
        {
            Begin(4096);
            string error = new string('错', 6000);
            LogAssert.Expect(LogType.Error, error);
            Debug.LogError(error);
            Record("MainSceneCompleted");
            Assert.That(new FileInfo(LogPath).Length, Is.LessThanOrEqualTo(4096));
            string text = File.ReadAllText(LogPath);
            Assert.That(text, Does.Contain("[truncated]"));
            Assert.That(text, Does.Contain("MainScene:Completed"));
            Assert.DoesNotThrow(() => new UTF8Encoding(false, true).GetString(File.ReadAllBytes(LogPath)),
                "截断后的文件仍须是合法 UTF-8。");
        }

        [Test]
        public void UnwritableDirectoryDoesNotThrowOrBlockStartup()
        {
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "Logs"), "blocking-file");
            Assert.DoesNotThrow(() => Begin());
            Assert.DoesNotThrow(() => Record("MainSceneStarted"));
            Assert.DoesNotThrow(() => logger.Dispose());
        }
    }
}
