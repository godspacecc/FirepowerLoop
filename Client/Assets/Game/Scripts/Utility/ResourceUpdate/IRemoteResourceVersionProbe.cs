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
            string error)
        {
            Success = success;
            Version = version ?? string.Empty;
            Error = error ?? string.Empty;
        }

        public bool Success { get; }
        public string Version { get; }
        public string Error { get; }

        public static RemoteResourceVersionProbeResult Ok(string version)
        {
            return new RemoteResourceVersionProbeResult(true, version, string.Empty);
        }

        public static RemoteResourceVersionProbeResult Fail(string error)
        {
            return new RemoteResourceVersionProbeResult(false, string.Empty, error);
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
