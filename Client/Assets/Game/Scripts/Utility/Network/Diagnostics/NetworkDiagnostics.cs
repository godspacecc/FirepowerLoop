using System;
using ET;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Game.Network
{
    /// <summary>记录网络诊断信息；日志中的密码会被隐藏，不会改动实际收发的数据。</summary>
    public static class NetworkDiagnostics
    {
#if UNITY_EDITOR
        public static bool Enabled { get; private set; } = true;
#else
        public static bool Enabled { get; private set; }
#endif

        public static void SetEnabled(bool enabled)
        {
            Enabled = enabled;
            UnityEngine.Debug.Log($"[Network] 诊断日志已开启={enabled}");
        }

        public static void Log(string message)
        {
            if (!Enabled)
            {
                return;
            }

            UnityEngine.Debug.Log($"运行时操作失败：[Network] {message}");
        }

        internal static void LogSend(IMessage message)
        {
            LogProtocol("Send", message);
        }

        internal static void LogReceive(IMessage message)
        {
            LogProtocol("Receive", message);
        }

        /// <summary>格式化收发消息并隐藏密码；格式化失败时只记录错误类型，不输出原消息。</summary>
        private static void LogProtocol(string direction, IMessage message)
        {
            if (!Enabled)
            {
                return;
            }

            string messageType = message?.GetType().Name ?? "null";
            try
            {
                JToken snapshot = message == null ? JValue.CreateNull() : JToken.FromObject(message);
                MaskPasswords(snapshot);
                string json = snapshot.ToString(Formatting.None);
                UnityEngine.Debug.Log($"[Network] {direction} {messageType}={json}");
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogWarning($"[Network] {direction} {messageType} JSON序列化失败 error={exception.GetType().Name}");
            }
        }

        /// <summary>隐藏消息对象和列表中名为 Password 的字段，不区分大小写。</summary>
        private static void MaskPasswords(JToken snapshot)
        {
            if (snapshot is JObject obj)
            {
                foreach (JProperty property in obj.Properties())
                {
                    if (string.Equals(property.Name, "Password", StringComparison.OrdinalIgnoreCase))
                        property.Value = "***";
                    else
                        MaskPasswords(property.Value);
                }
            }
            else if (snapshot is JArray array)
            {
                foreach (JToken child in array) MaskPasswords(child);
            }
        }
    }
}
