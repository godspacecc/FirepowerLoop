using System.Threading;
using Cysharp.Threading.Tasks;
using QFramework;

namespace Game
{
    /// <summary>
    /// 保存远端版本查询结果；成功时包含版本号，失败时包含错误说明。
    /// </summary>
    public readonly struct RemoteResourceVersionProbeResult
    {
        private RemoteResourceVersionProbeResult(
            bool success,
            string version,
            string error,
            bool invalidVersionResponse = false)
        {
            Success = success;
            Version = version ?? string.Empty;
            Error = error ?? string.Empty;
            InvalidVersionResponse = invalidVersionResponse;
        }

        public bool Success { get; }
        public string Version { get; }
        public string Error { get; }
        /// <summary>服务器响应成功，但正文不是可用的版本号。</summary>
        public bool InvalidVersionResponse { get; }

        public static RemoteResourceVersionProbeResult Ok(string version)
        {
            return new RemoteResourceVersionProbeResult(true, version, string.Empty);
        }

        public static RemoteResourceVersionProbeResult Fail(string error)
        {
            return new RemoteResourceVersionProbeResult(false, string.Empty, error);
        }

        /// <summary>读取版本文件正文，并区分响应内容损坏与网络请求失败。</summary>
        internal static RemoteResourceVersionProbeResult FromVersionFile(string content)
        {
            string version = content?.Trim();
            if (string.IsNullOrWhiteSpace(version))
                return new RemoteResourceVersionProbeResult(false, string.Empty, "资源服务器版本为空", true);
            for (int i = 0; i < version.Length; i++)
            {
                char character = version[i];
                if (character == '<' || character == '>' || character == '\r' || character == '\n')
                    return new RemoteResourceVersionProbeResult(false, string.Empty, "资源服务器版本文件格式无效", true);
            }
            return Ok(version);
        }
    }

    /// <summary>
    /// 定义从资源服务器读取远端版本号的接口。
    /// </summary>
    public interface IRemoteResourceVersionProbe : IUtility
    {
        UniTask<RemoteResourceVersionProbeResult> ProbeAsync(
            string resourceServer,
            int timeoutSeconds);
    }

    /// <summary>支持取消正在进行的远端版本查询。</summary>
    public interface ICancellableRemoteResourceVersionProbe : IRemoteResourceVersionProbe
    {
        UniTask<RemoteResourceVersionProbeResult> ProbeAsync(
            string resourceServer,
            int timeoutSeconds,
            CancellationToken cancellationToken);
    }
}
