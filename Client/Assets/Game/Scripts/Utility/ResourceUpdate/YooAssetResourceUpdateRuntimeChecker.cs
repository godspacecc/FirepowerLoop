using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using YooAsset;

namespace Game
{
    /// <summary>
    /// 使用 YooAsset 查询远端包版本、清单和下载规模，失败时返回带上下文的检查结果。
    /// </summary>
    public sealed class YooAssetResourceUpdateRuntimeChecker :
        IResourceUpdateRuntimeChecker,
        ICancellableResourceUpdateRuntimeChecker
    {
        private const string PackageName = "DefaultPackage";
        private const int DownloadingMaxNumber = 10;
        private const int FailedTryAgain = 3;

        /// <summary>
        /// 首页更新提示只关心进入当前开放玩法所需的资源；其它功能模块由各自入口按需下载。
        /// </summary>
        private static readonly string[] MandatoryResourceTags = Boot.ResourceBoot.GetStartupResourceTags();

        public bool CanCheck => YooAssets.TryGetPackage(PackageName) != null;

        public UniTask<ResourceUpdateCheckResult> CheckAsync(int timeoutSeconds, bool versionOnly = false)
        {
            return CheckInternal(Math.Max(1, timeoutSeconds), versionOnly, CancellationToken.None);
        }

        public UniTask<ResourceUpdateCheckResult> CheckAsync(
            int timeoutSeconds,
            bool versionOnly,
            CancellationToken cancellationToken)
        {
            return CheckInternal(Math.Max(1, timeoutSeconds), versionOnly, cancellationToken);
        }

        /// <summary>静默入口只查询版本；主动入口继续预取清单并计算下载规模。</summary>
        private static async UniTask<ResourceUpdateCheckResult> CheckInternal(
            int timeoutSeconds,
            bool versionOnly,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var package = YooAssets.TryGetPackage(PackageName);
            if (package == null)
            {
                return ResourceUpdateCheckResult.Fail(string.Empty, "资源更新检查失败：DefaultPackage 为空");
            }

            var currentVersion = package.GetPackageVersion() ?? string.Empty;
            var versionOperation = package.RequestPackageVersionAsync(true, timeoutSeconds);
            while (!versionOperation.IsDone)
            {
                // YooAsset 2.3.x 不公开单项 Abort；取消会停止本检查等待并阻止后续阶段，已启动操作由包调度器运行至结束/超时。
                await UniTask.Yield(cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();

            if (versionOperation.Status != EOperationStatus.Succeed)
            {
                return ResourceUpdateCheckResult.Fail(currentVersion, $"请求资源版本失败：{versionOperation.Error}");
            }

            var targetVersion = versionOperation.PackageVersion ?? string.Empty;
            if (string.Equals(currentVersion, targetVersion, StringComparison.Ordinal))
            {
                return ResourceUpdateCheckResult.Ok(new ResourceUpdateSnapshot(
                    ResourceUpdateStatus.NoUpdate,
                    currentVersion,
                    targetVersion,
                    0,
                    0,
                    string.Empty));
            }

            if (versionOnly)
            {
                return ResourceUpdateCheckResult.Ok(new ResourceUpdateSnapshot(
                    ResourceUpdateStatus.UpdateAvailable, currentVersion, targetVersion, 0, 0, string.Empty,
                    requiresRestartToUpdate: true, hasKnownDownloadSize: false));
            }

            var preDownloadOperation = package.PreDownloadContentAsync(targetVersion, timeoutSeconds);
            while (!preDownloadOperation.IsDone)
            {
                await UniTask.Yield(cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();

            if (preDownloadOperation.Status != EOperationStatus.Succeed)
            {
                return ResourceUpdateCheckResult.Fail(currentVersion, $"预下载资源清单失败：{preDownloadOperation.Error}");
            }

            var downloader = preDownloadOperation.CreateResourceDownloader(
                MandatoryResourceTags,
                DownloadingMaxNumber,
                FailedTryAgain);
            var count = downloader?.TotalDownloadCount ?? 0;
            var bytes = downloader?.TotalDownloadBytes ?? 0L;
            // 下载规模只说明缺少多少文件；缓存齐全时，新版清单和代码仍要等重启后生效。
            return ResourceUpdateCheckResult.Ok(new ResourceUpdateSnapshot(
                ResourceUpdateStatus.UpdateAvailable, currentVersion, targetVersion, count, bytes, string.Empty,
                requiresRestartToUpdate: true));
        }
    }
}
