using System;
using Boot;
using Cysharp.Threading.Tasks;
using QFramework;

namespace Game
{
    /// <summary>
    /// 描述资源版本检查状态，区分未检查、检查中、无更新、有更新和检查失败。
    /// </summary>
    public enum ResourceUpdateStatus
    {
        /// <summary>尚未检查。</summary>
        NotChecked,
        /// <summary>正在检查。</summary>
        Checking,
        /// <summary>没有可用更新。</summary>
        NoUpdate,
        /// <summary>发现可用更新。</summary>
        UpdateAvailable,
        /// <summary>检查失败。</summary>
        CheckFailed
    }

    /// <summary>
    /// 表达一次资源版本检查的不可变快照，包含版本、下载规模、启动来源和仅在失败时使用的技术错误。
    /// </summary>
    public readonly struct ResourceUpdateSnapshot
    {
        /// <summary>创建一次资源版本检查快照。</summary>
        /// <param name="status">检查状态。</param>
        /// <param name="currentVersion">当前已加载的资源版本。</param>
        /// <param name="targetVersion">检查到的目标资源版本。</param>
        /// <param name="totalDownloadCount">待下载的文件数量。</param>
        /// <param name="totalDownloadBytes">待下载文件的总大小，单位为字节。</param>
        /// <param name="error">检查失败时的原因。</param>
        /// <param name="resourceSource">当前已启动的资源来源。</param>
        /// <param name="resourceServer">本次检查使用的资源服务器地址。</param>
        /// <param name="requiresRestartToUpdate">应用是否需要重启才能启用目标版本。</param>
        /// <param name="hasKnownDownloadSize">是否已知待下载文件数量和总大小。</param>
        /// <param name="errorReported">业务入口是否已记录本次错误。</param>
        public ResourceUpdateSnapshot(
            ResourceUpdateStatus status,
            string currentVersion,
            string targetVersion,
            int totalDownloadCount,
            long totalDownloadBytes,
            string error,
            BootResourceSource resourceSource = BootResourceSource.HostLatest,
            string resourceServer = "",
            bool requiresRestartToUpdate = false,
            bool hasKnownDownloadSize = true,
            bool errorReported = false)
        {
            Status = status;
            CurrentVersion = currentVersion ?? string.Empty;
            TargetVersion = targetVersion ?? string.Empty;
            TotalDownloadCount = Math.Max(0, totalDownloadCount);
            TotalDownloadBytes = Math.Max(0L, totalDownloadBytes);
            Error = error ?? string.Empty;
            ResourceSource = resourceSource;
            ResourceServer = resourceServer ?? string.Empty;
            RequiresRestartToUpdate = requiresRestartToUpdate;
            HasKnownDownloadSize = hasKnownDownloadSize;
            ErrorReported = errorReported;
        }

        /// <summary>本次检查的状态。</summary>
        public ResourceUpdateStatus Status { get; }
        /// <summary>当前已加载的资源版本。</summary>
        public string CurrentVersion { get; }
        /// <summary>检查到的目标资源版本。</summary>
        public string TargetVersion { get; }
        /// <summary>待下载的文件数量。</summary>
        public int TotalDownloadCount { get; }
        /// <summary>待下载文件的总大小，单位为字节。</summary>
        public long TotalDownloadBytes { get; }
        /// <summary>检查失败时的原因。</summary>
        public string Error { get; }
        /// <summary>当前已启动的资源来源。</summary>
        public BootResourceSource ResourceSource { get; }
        /// <summary>本次检查使用的资源服务器地址。</summary>
        public string ResourceServer { get; }
        /// <summary>启用目标资源版本是否需要重启应用。</summary>
        public bool RequiresRestartToUpdate { get; }
        /// <summary>待下载文件数量和总大小是否已知。</summary>
        public bool HasKnownDownloadSize { get; }
        /// <summary>界面收到已记录的失败时只负责呈现。</summary>
        public bool ErrorReported { get; }

        /// <summary>表示尚未进行资源版本检查的快照。</summary>
        public static ResourceUpdateSnapshot NotChecked =>
            new ResourceUpdateSnapshot(ResourceUpdateStatus.NotChecked, string.Empty, string.Empty, 0, 0, string.Empty);
    }

    /// <summary>
    /// 表示资源版本检查实现的返回结果，成功携带快照，失败保留当前版本和诊断原因。
    /// </summary>
    public readonly struct ResourceUpdateCheckResult
    {
        /// <summary>创建资源检查结果。</summary>
        /// <param name="success">检查是否成功。</param>
        /// <param name="snapshot">检查得到的资源状态。</param>
        /// <param name="error">检查失败时的原因。</param>
        public ResourceUpdateCheckResult(bool success, ResourceUpdateSnapshot snapshot, string error)
            : this(success, snapshot, error, false)
        {
        }

        private ResourceUpdateCheckResult(bool success, ResourceUpdateSnapshot snapshot, string error, bool invalidVersionResponse)
        {
            Success = success;
            Snapshot = snapshot;
            Error = error ?? string.Empty;
            InvalidVersionResponse = invalidVersionResponse;
        }

        /// <summary>检查是否成功。</summary>
        public bool Success { get; }
        /// <summary>检查得到的资源状态。</summary>
        public ResourceUpdateSnapshot Snapshot { get; }
        /// <summary>检查失败时的原因。</summary>
        public string Error { get; }
        /// <summary>资源服务器返回了不可用的版本文件。</summary>
        public bool InvalidVersionResponse { get; }

        /// <summary>创建成功的检查结果。</summary>
        /// <param name="snapshot">检查得到的资源状态。</param>
        public static ResourceUpdateCheckResult Ok(ResourceUpdateSnapshot snapshot)
        {
            return new ResourceUpdateCheckResult(true, snapshot, string.Empty);
        }

        /// <summary>创建失败的检查结果。</summary>
        /// <param name="currentVersion">当前已加载的资源版本。</param>
        /// <param name="error">检查失败的原因。</param>
        public static ResourceUpdateCheckResult Fail(string currentVersion, string error)
            => Fail(currentVersion, error, false);

        /// <summary>保留版本文件内容错误分类，供后台检查决定是否记录。</summary>
        internal static ResourceUpdateCheckResult Fail(string currentVersion, string error, bool invalidVersionResponse)
        {
            return new ResourceUpdateCheckResult(false,
                new ResourceUpdateSnapshot(ResourceUpdateStatus.CheckFailed, currentVersion, string.Empty, 0, 0, error),
                error, invalidVersionResponse);
        }
    }

    /// <summary>
    /// 定义运行时资源版本检查边界，只检查远端版本和下载规模，不执行下载更新。
    /// </summary>
    public interface IResourceUpdateRuntimeChecker : IUtility
    {
        /// <summary>当前是否具备查询资源版本的条件。</summary>
        bool CanCheck { get; }
        /// <summary>查询资源版本；可选择只查版本，或同时计算待下载资源的数量和大小。</summary>
        /// <param name="timeoutSeconds">单个网络操作的超时时间，单位为秒。</param>
        /// <param name="versionOnly">是否只查询版本。</param>
        UniTask<ResourceUpdateCheckResult> CheckAsync(int timeoutSeconds, bool versionOnly = false);
    }

    /// <summary>支持随调用方取消的运行时资源版本检查器。</summary>
    public interface ICancellableResourceUpdateRuntimeChecker : IResourceUpdateRuntimeChecker
    {
        /// <summary>查询资源版本，并在调用方取消时停止后续检查。</summary>
        /// <param name="timeoutSeconds">单个网络操作的超时时间，单位为秒。</param>
        /// <param name="versionOnly">是否只查询版本。</param>
        /// <param name="cancellationToken">调用方的取消信号。</param>
        UniTask<ResourceUpdateCheckResult> CheckAsync(
            int timeoutSeconds,
            bool versionOnly,
            System.Threading.CancellationToken cancellationToken);
    }

    /// <summary>
    /// 资源检查快照变化通知，供启动界面刷新状态展示。
    /// </summary>
    public readonly struct ResourceUpdateChangedEvent
    {
        /// <summary>创建包含最新资源检查状态的通知。</summary>
        /// <param name="snapshot">最新的资源检查状态。</param>
        public ResourceUpdateChangedEvent(ResourceUpdateSnapshot snapshot)
        {
            Snapshot = snapshot;
        }

        /// <summary>本次通知携带的资源检查状态。</summary>
        public ResourceUpdateSnapshot Snapshot { get; }
    }
}
