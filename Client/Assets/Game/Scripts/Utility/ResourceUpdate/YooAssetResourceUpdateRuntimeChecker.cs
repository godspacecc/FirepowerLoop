using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using YooAsset;

namespace Game
{
    /// <summary>
    /// 通过 YooAsset 检查远端资源版本，并统计需要下载的数据量。
    /// </summary>
    public sealed class YooAssetResourceUpdateRuntimeChecker :
        IResourceUpdateRuntimeChecker,
        ICancellableResourceUpdateRuntimeChecker
    {
        private const string PackageName = "DefaultPackage";
        private const int DownloadingMaxNumber = 10;
        private const int FailedTryAgain = 3;

        /// <summary>
        /// 首页只检查当前开放玩法需要的资源；其他模块在各自入口加载。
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

        /// <summary>静默检查只查询版本；用户主动检查时还会统计下载大小。</summary>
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
                // YooAsset 无法单独中止已开始的请求；取消后不再等待结果，也不启动后续检查。
                await UniTask.Yield(cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();

            if (versionOperation.Status != EOperationStatus.Succeed)
            {
                // YooAsset 在解析空文件时先返回失败，适配层把这个已知结果和传输错误区分开。
                bool emptyVersionFile = versionOperation.Error?.EndsWith(
                    "package version file content is empty !", StringComparison.OrdinalIgnoreCase) == true;
                return ResourceUpdateCheckResult.Fail(currentVersion, $"请求资源版本失败：{versionOperation.Error}", emptyVersionFile);
            }

            var version = RemoteResourceVersionProbeResult.FromVersionFile(versionOperation.PackageVersion);
            if (!version.Success)
                return ResourceUpdateCheckResult.Fail(currentVersion, version.Error, version.InvalidVersionResponse);

            var targetVersion = version.Version;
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
            // 下载量为零只表示本机已有所需文件；更新后的清单和代码仍需重启后生效。
            return ResourceUpdateCheckResult.Ok(new ResourceUpdateSnapshot(
                ResourceUpdateStatus.UpdateAvailable, currentVersion, targetVersion, count, bytes, string.Empty,
                requiresRestartToUpdate: true));
        }
    }
}
