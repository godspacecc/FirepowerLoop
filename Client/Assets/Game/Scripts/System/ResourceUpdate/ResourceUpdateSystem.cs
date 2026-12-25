using System;
using System.Threading;
using System.Threading.Tasks;
using Boot;
using Cysharp.Threading.Tasks;
using QFramework;

namespace Game
{
    /// <summary>版本检查，负责查询远端资源和安装包版本并发布更新状态。</summary>
    public sealed class ResourceUpdateSystem : AbstractSystem
    {
        private const int DefaultTimeoutSeconds = 5;
        /// <summary>资源查询的在途请求；多个调用方共享，最后一个调用方退出时取消。</summary>
        private SharedOperation<ResourceUpdateSnapshot> currentCheck;
        /// <summary>资源和安装包共用的检查请求，不包含公告读取和界面提示。</summary>
        private SharedOperation<ResourceUpdateCheckWithNoticeResult> currentVersionCheck;
        /// <summary>当前手动更新检查；重复点击会等待同一次检查，完成后可再次提示应用更新。</summary>
        private SharedOperation<ResourceUpdateCheckWithNoticeResult> currentManualCheck;
        private CancellationTokenSource cancellation;
        private int generation;
        private ResourceUpdateSnapshot lastStableSnapshot;
        /// <summary>当前资源包启动时使用的服务器；更改检查地址不会切换正在运行的资源包。</summary>
        private string startupResourceServer = string.Empty;
        /// <summary>记录服务器地址变更顺序，避免较早的读取结果覆盖用户的新选择。</summary>
        private int serverSelectionRevision;

        /// <summary>最近一次资源版本检查的状态。</summary>
        public ResourceUpdateSnapshot Snapshot => this.GetModel<ResourceUpdateModel>().Snapshot.Value;

        protected override void OnInit()
        {
            cancellation = new CancellationTokenSource();
            lastStableSnapshot = Snapshot;
        }

        protected override void OnDeinit()
        {
            generation++;
            currentCheck?.Cancel();
            currentVersionCheck?.Cancel();
            currentManualCheck?.Cancel();
            cancellation?.Cancel();
            cancellation?.Dispose();
            cancellation = null;
        }

        /// <summary>记录资源包的真实启动地址和版本，并建立本次检查上下文。</summary>
        public void InitializeStartupInfo(BootResourceStartupInfo info)
        {
            serverSelectionRevision++;
            startupResourceServer = info.ResourceServer.TrimEnd('/');
            ResetCheckContext(info);
        }

        /// <summary>服务器地址保存成功后立即用于更新检查；忽略旧地址检查迟到的结果。</summary>
        public void ApplyResourceServer(string resourceServer)
        {
            if (!ResourceServerPreference.TryNormalize(resourceServer, out string server)) return;
            serverSelectionRevision++;
            if (string.Equals(server, Snapshot.ResourceServer.TrimEnd('/'), StringComparison.Ordinal)) return;

            ResetCheckContext(new BootResourceStartupInfo(
                Snapshot.ResourceSource, server, Snapshot.CurrentVersion, string.Empty));
        }

        /// <summary>恢复默认服务器地址并重新读取；用户之后再次选择时会忽略这次读取结果。</summary>
        public async UniTask ReloadResourceServerAsync()
        {
            int selectionRevision = ++serverSelectionRevision;
            var token = cancellation.Token;
            try
            {
                var result = await this.GetUtility<IResourceServerConfigProvider>().LoadAsync(token);
                if (!token.IsCancellationRequested && selectionRevision == serverSelectionRevision && result.Success)
                    ApplyResourceServer(result.ResourceServer);
            }
            catch (OperationCanceledException) { }
            catch (Exception exception)
            {
                Log.Warning($"[ResourceUpdateSystem] 读取资源服务器地址失败：{exception.GetType().Name}");
            }
        }

        /// <summary>清除界面显示的更新检查状态，不更改启动时记录的资源信息。</summary>
        private void ResetCheckContext(BootResourceStartupInfo info)
        {
            // 启动上下文变化后旧请求失效，候选和已知结果不得串到另一个资源服务器。
            generation++;
            currentCheck?.Cancel();
            currentVersionCheck?.Cancel();
            currentManualCheck?.Cancel();
            cancellation?.Cancel();
            cancellation?.Dispose();
            cancellation = new CancellationTokenSource();
            currentCheck = null;
            currentVersionCheck = null;
            currentManualCheck = null;
            var model = this.GetModel<ResourceUpdateModel>();
            model.ResourceUpdateAvailable = false;
            model.ApkUpdateAvailable = false;
            model.WindowsUpdateAvailable = false;
            model.PendingKnownUpdate = false;
            Publish(new ResourceUpdateSnapshot(
                ResourceUpdateStatus.NotChecked,
                info.ActiveVersion,
                info.HostVersion,
                0,
                0,
                string.Empty,
                info.Source,
                info.ResourceServer,
                false,
                false));
        }

        /// <summary>
        /// 检查远端资源更新并返回结果；检查进行中再次调用时，会等待同一次检查。
        /// </summary>
        public UniTask<ResourceUpdateSnapshot> CheckAsync(
            bool userInitiated,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (currentCheck == null || currentCheck.IsCompleted || currentCheck.IsCancellationRequested)
            {
                int requestGeneration = ++generation;
                currentCheck = new SharedOperation<ResourceUpdateSnapshot>(
                    token => CheckInternal(userInitiated, requestGeneration, token), cancellation.Token);
            }
            return currentCheck.WaitAsync(cancellationToken);
        }

        /// <summary>自动和手动检查共用版本查询；只有手动检查会读取公告，下载和安装由启动程序处理。</summary>
        /// <param name="userInitiated">是否由玩家主动发起检查。</param>
        /// <param name="cancellationToken">调用方的取消信号。</param>
        public UniTask<ResourceUpdateCheckWithNoticeResult> CheckWithNoticeAsync(
            bool userInitiated,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!userInitiated) return CheckVersionsAsync(false, cancellationToken);
            if (currentManualCheck == null || currentManualCheck.IsCompleted || currentManualCheck.IsCancellationRequested)
            {
                currentManualCheck = new SharedOperation<ResourceUpdateCheckWithNoticeResult>(
                    token => CheckWithNoticeInternal(true, token), cancellation.Token);
            }
            return currentManualCheck.WaitAsync(cancellationToken);
        }

        /// <summary>手动检查在版本查询后读取公告；自动检查不会请求公告。</summary>
        private async Task<ResourceUpdateCheckWithNoticeResult> CheckWithNoticeInternal(
            bool userInitiated,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var versions = await CheckVersionsAsync(userInitiated, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            var notice = await FetchNoticeAfterSuccessfulManualCheck(userInitiated, versions.Snapshot, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return new ResourceUpdateCheckWithNoticeResult(versions.Snapshot, notice, versions.ApplicationUpdate, versions.WindowsUpdate);
        }

        /// <summary>已有检查进行时复用它；检查结束后再次调用会重新检查。</summary>
        private UniTask<ResourceUpdateCheckWithNoticeResult> CheckVersionsAsync(
            bool userInitiated,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (currentVersionCheck == null || currentVersionCheck.IsCompleted || currentVersionCheck.IsCancellationRequested)
            {
                currentVersionCheck = new SharedOperation<ResourceUpdateCheckWithNoticeResult>(
                    token => CheckVersionsInternal(userInitiated, token), cancellation.Token);
            }
            return currentVersionCheck.WaitAsync(cancellationToken);
        }

        /// <summary>保存各服务器最近一次成功的检查结果；检查失败时保留已有更新提示。</summary>
        private async Task<ResourceUpdateCheckWithNoticeResult> CheckVersionsInternal(
            bool userInitiated,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var model = this.GetModel<ResourceUpdateModel>();
            model.PendingKnownUpdate = model.HasKnownUpdate;
            var snapshot = await CheckAsync(userInitiated, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            bool allSucceeded = snapshot.Status == ResourceUpdateStatus.NoUpdate || snapshot.Status == ResourceUpdateStatus.UpdateAvailable;
            ApkUpdateManifest applicationUpdate = null;
            var checker = this.GetUtility<IApplicationUpdateChecker>();
            if (checker != null && !cancellationToken.IsCancellationRequested &&
                !string.IsNullOrWhiteSpace(snapshot.ResourceServer))
            {
                try
                {
                    applicationUpdate = await checker.CheckAsync(snapshot.ResourceServer, cancellationToken);
                    if (!cancellationToken.IsCancellationRequested) model.ApkUpdateAvailable = applicationUpdate != null;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                catch (OperationCanceledException) { allSucceeded = false; }
                catch (Exception exception) { allSucceeded = false; Log.Warning($"[ResourceUpdateSystem] 安装包检查不可用：{exception.GetType().Name}"); }
                // 架构已释放或服务器已切换时，晚到的候选不能进入新界面。
                if (cancellationToken.IsCancellationRequested || snapshot.ResourceServer != Snapshot.ResourceServer)
                    applicationUpdate = null;
            }
            else allSucceeded = false;
            WindowsUpdateManifest windowsUpdate = null;
            var windowsChecker = this.GetUtility<IWindowsApplicationUpdateChecker>();
            if (windowsChecker != null && !cancellationToken.IsCancellationRequested &&
                !string.IsNullOrWhiteSpace(snapshot.ResourceServer))
            {
                try
                {
                    windowsUpdate = await windowsChecker.CheckAsync(snapshot.ResourceServer, cancellationToken);
                    if (!cancellationToken.IsCancellationRequested) model.WindowsUpdateAvailable = windowsUpdate != null;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                catch (OperationCanceledException) { allSucceeded = false; }
                catch (Exception e) { allSucceeded = false; Log.Warning($"[ResourceUpdateSystem] PC 安装包检查不可用：{e.GetType().Name}"); }
                if (cancellationToken.IsCancellationRequested || snapshot.ResourceServer != Snapshot.ResourceServer)
                    windowsUpdate = null;
            }
            else allSucceeded = false;
            if (!cancellationToken.IsCancellationRequested)
            {
                if (allSucceeded) model.PendingKnownUpdate = false;
                this.SendEvent(new ResourceUpdateChangedEvent(Snapshot));
            }
            cancellationToken.ThrowIfCancellationRequested();
            return new ResourceUpdateCheckWithNoticeResult(snapshot, ResourceUpdateNoticeResult.NoNotice, applicationUpdate, windowsUpdate);
        }

        /// <summary>更新资源检查状态；旧服务器返回的结果不能覆盖当前服务器的信息。</summary>
        private async Task<ResourceUpdateSnapshot> CheckInternal(
            bool userInitiated,
            int requestGeneration,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Snapshot.ResourceSource == BootResourceSource.BuiltinFallback ||
                !string.Equals(Snapshot.ResourceServer.TrimEnd('/'), startupResourceServer, StringComparison.Ordinal))
            {
                // 已初始化的 YooAsset 包仍指向原服务器；新服仅探测版本，真正切换仍交给重启流程。
                return await CheckRemoteVersion(requestGeneration, cancellationToken);
            }

            var checker = this.GetUtility<IResourceUpdateRuntimeChecker>();
            if (checker == null || !checker.CanCheck)
            {
                var failed = new ResourceUpdateSnapshot(ResourceUpdateStatus.CheckFailed,
                    Snapshot.CurrentVersion,
                    string.Empty,
                    0,
                    0,
                    "资源更新检查器不可用",
                    Snapshot.ResourceSource,
                    Snapshot.ResourceServer);
                Publish(failed);
                return failed;
            }

            Publish(new ResourceUpdateSnapshot(ResourceUpdateStatus.Checking,
                Snapshot.CurrentVersion,
                Snapshot.TargetVersion,
                Snapshot.TotalDownloadCount,
                Snapshot.TotalDownloadBytes,
                string.Empty,
                Snapshot.ResourceSource,
                Snapshot.ResourceServer));

            try
            {
                var result = await CheckRuntimeAsync(checker, !userInitiated, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (requestGeneration != generation)
                {
                    throw new OperationCanceledException(cancellationToken);
                }

                // 共享查询只由发起请求的一方记录，界面订阅与重复点击不会重复提交。
                if (!result.Success && result.InvalidVersionResponse)
                    Log.Error($"[ResourceUpdateSystem] 检查运行时资源版本失败：{result.Error}");

                var snapshot = result.Success
                    ? PreserveRuntimeContext(result.Snapshot, string.Empty)
                    : PreserveRuntimeContext(
                        new ResourceUpdateSnapshot(ResourceUpdateStatus.CheckFailed,
                            result.Snapshot.CurrentVersion,
                            result.Snapshot.TargetVersion,
                            result.Snapshot.TotalDownloadCount,
                            result.Snapshot.TotalDownloadBytes,
                            string.IsNullOrWhiteSpace(result.Error)
                                ? $"资源更新检查失败：{result.Snapshot.Error}"
                                : $"资源更新检查失败：{result.Error}",
                            errorReported: result.InvalidVersionResponse),
                        string.Empty);

                Publish(snapshot);
                return snapshot;
            }
            catch (OperationCanceledException)
            {
                if (requestGeneration == generation) Publish(lastStableSnapshot);
                throw;
            }
            catch (Exception e)
            {
                if (cancellationToken.IsCancellationRequested || requestGeneration != generation) throw;
                Log.Error($"[ResourceUpdateSystem] 检查运行时资源版本异常：{e}");
                var failed = new ResourceUpdateSnapshot(ResourceUpdateStatus.CheckFailed,
                    Snapshot.CurrentVersion,
                    string.Empty,
                    0,
                    0,
                    $"资源更新检查异常：{e.Message}",
                    Snapshot.ResourceSource,
                    Snapshot.ResourceServer, errorReported: true);
                Publish(failed);
                return failed;
            }
        }

        /// <summary>内置兜底或更换地址后只探测选定服务器版本，不激活清单或下载资源。</summary>
        private async Task<ResourceUpdateSnapshot> CheckRemoteVersion(
            int requestGeneration,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Publish(new ResourceUpdateSnapshot(
                ResourceUpdateStatus.Checking,
                Snapshot.CurrentVersion,
                Snapshot.TargetVersion,
                0,
                0,
                string.Empty,
                Snapshot.ResourceSource,
                Snapshot.ResourceServer,
                false,
                false));

            var probe = this.GetUtility<IRemoteResourceVersionProbe>();
            if (probe == null)
            {
                var failedProbe = RemoteVersionSnapshot(ResourceUpdateStatus.CheckFailed, string.Empty, "资源服务器版本探测器不可用", false);
                Publish(failedProbe);
                return failedProbe;
            }

            try
            {
                var result = await ProbeRemoteVersionAsync(probe, Snapshot.ResourceServer, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (requestGeneration != generation)
                {
                    throw new OperationCanceledException(cancellationToken);
                }

                ResourceUpdateSnapshot snapshot;
                if (!result.Success)
                {
                    if (result.InvalidVersionResponse)
                        Log.Error($"[ResourceUpdateSystem] 探测资源服务器版本失败：{result.Error}");
                    snapshot = RemoteVersionSnapshot(ResourceUpdateStatus.CheckFailed, string.Empty, result.Error, false,
                        errorReported: result.InvalidVersionResponse);
                }
                else if (string.Equals(result.Version, Snapshot.CurrentVersion, StringComparison.Ordinal))
                {
                    snapshot = RemoteVersionSnapshot(ResourceUpdateStatus.NoUpdate, result.Version, string.Empty, false);
                }
                else
                {
                    snapshot = RemoteVersionSnapshot(ResourceUpdateStatus.UpdateAvailable, result.Version, string.Empty, true);
                }

                Publish(snapshot);
                return snapshot;
            }
            catch (OperationCanceledException)
            {
                if (requestGeneration == generation) Publish(lastStableSnapshot);
                throw;
            }
            catch (Exception e)
            {
                if (cancellationToken.IsCancellationRequested || requestGeneration != generation) throw;
                Log.Error($"[ResourceUpdateSystem] 探测资源服务器版本异常：{e}");
                var failed = RemoteVersionSnapshot(ResourceUpdateStatus.CheckFailed, string.Empty, $"资源服务器版本探测异常：{e.Message}",
                    false, errorReported: true);
                Publish(failed);
                return failed;
            }
        }

        /// <summary>保留当前运行版本及真实启动来源，未知下载量不能显示成零下载。</summary>
        private ResourceUpdateSnapshot RemoteVersionSnapshot(
            ResourceUpdateStatus status,
            string targetVersion,
            string error,
            bool requiresRestartToUpdate,
            bool errorReported = false)
        {
            return new ResourceUpdateSnapshot(
                status,
                Snapshot.CurrentVersion,
                targetVersion,
                0,
                0,
                error,
                Snapshot.ResourceSource,
                Snapshot.ResourceServer,
                requiresRestartToUpdate,
                false, errorReported);
        }

        /// <summary>
        /// 保留启动来源与实际运行版本；成功检查按版本差异判定更新，缓存齐全仍需重启激活清单。
        /// </summary>
        private ResourceUpdateSnapshot PreserveRuntimeContext(
            ResourceUpdateSnapshot snapshot,
            string error)
        {
            var successful = snapshot.Status == ResourceUpdateStatus.NoUpdate ||
                             snapshot.Status == ResourceUpdateStatus.UpdateAvailable;
            var differentVersion = successful && !string.IsNullOrWhiteSpace(snapshot.TargetVersion) &&
                                   !string.Equals(snapshot.CurrentVersion, snapshot.TargetVersion, StringComparison.Ordinal);
            return new ResourceUpdateSnapshot(
                differentVersion ? ResourceUpdateStatus.UpdateAvailable : snapshot.Status,
                snapshot.CurrentVersion,
                snapshot.TargetVersion,
                snapshot.TotalDownloadCount,
                snapshot.TotalDownloadBytes,
                string.IsNullOrWhiteSpace(error) ? snapshot.Error : error,
                Snapshot.ResourceSource,
                Snapshot.ResourceServer,
                differentVersion,
                snapshot.HasKnownDownloadSize,
                snapshot.ErrorReported);
        }

        private UniTask<ResourceUpdateCheckResult> CheckRuntimeAsync(
            IResourceUpdateRuntimeChecker checker,
            bool versionOnly,
            CancellationToken cancellationToken)
        {
            if (checker is ICancellableResourceUpdateRuntimeChecker cancellable)
                return cancellable.CheckAsync(DefaultTimeoutSeconds, versionOnly, cancellationToken);

            return checker.CheckAsync(DefaultTimeoutSeconds, versionOnly)
                .AttachExternalCancellation(cancellationToken);
        }

        private UniTask<RemoteResourceVersionProbeResult> ProbeRemoteVersionAsync(
            IRemoteResourceVersionProbe probe,
            string resourceServer,
            CancellationToken cancellationToken)
        {
            if (probe is ICancellableRemoteResourceVersionProbe cancellable)
                return cancellable.ProbeAsync(resourceServer, DefaultTimeoutSeconds, cancellationToken);

            return probe.ProbeAsync(resourceServer, DefaultTimeoutSeconds)
                .AttachExternalCancellation(cancellationToken);
        }

        private async UniTask<ResourceUpdateNoticeResult> FetchNoticeAfterSuccessfulManualCheck(
            bool userInitiated,
            ResourceUpdateSnapshot snapshot,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!userInitiated ||
                (snapshot.Status != ResourceUpdateStatus.NoUpdate &&
                 snapshot.Status != ResourceUpdateStatus.UpdateAvailable) ||
                string.IsNullOrWhiteSpace(snapshot.ResourceServer) ||
                string.IsNullOrWhiteSpace(snapshot.TargetVersion))
            {
                return ResourceUpdateNoticeResult.NoNotice;
            }

            var client = this.GetUtility<IResourceUpdateNoticeClient>();
            if (client == null)
            {
                return ResourceUpdateNoticeResult.NoNotice;
            }

            var languageCode = this.GetModel<LocalizationModel>().CurrentLanguageCode.Value;
            var request = new ResourceUpdateNoticeRequest(
                snapshot.ResourceServer,
                snapshot.TargetVersion,
                languageCode,
                DefaultTimeoutSeconds);
            var result = client is ICancellableResourceUpdateNoticeClient cancellable
                ? await cancellable.FetchAsync(request, cancellationToken)
                : await client.FetchAsync(request).AttachExternalCancellation(cancellationToken);
            if (!result.Success)
            {
                Log.Warning($"[ResourceUpdateSystem] 资源更新公告不可用：{result.Error}");
                return ResourceUpdateNoticeResult.NoNotice;
            }

            return result;
        }

        private void Publish(ResourceUpdateSnapshot snapshot)
        {
            if (snapshot.Status != ResourceUpdateStatus.Checking)
                lastStableSnapshot = snapshot;
            var model = this.GetModel<ResourceUpdateModel>();
            if (snapshot.Status == ResourceUpdateStatus.UpdateAvailable || snapshot.Status == ResourceUpdateStatus.NoUpdate)
                model.ResourceUpdateAvailable = snapshot.Status == ResourceUpdateStatus.UpdateAvailable;
            model.Snapshot.Value = snapshot;
            this.SendEvent(new ResourceUpdateChangedEvent(snapshot));
        }

        /// <summary>多个界面同时检查时共用一次请求；一个界面取消不会影响其他界面，全部退出后才取消请求。</summary>
        private sealed class SharedOperation<T>
        {
            private readonly CancellationTokenSource cancellation;
            private readonly CancellationTokenRegistration cancellationRegistration;
            private readonly Task<T> task;
            private int waiterCount;
            private int cancellationRequested;

            public SharedOperation(Func<CancellationToken, Task<T>> operation, CancellationToken contextToken)
            {
                cancellation = CancellationTokenSource.CreateLinkedTokenSource(contextToken);
                cancellationRegistration = cancellation.Token.Register(() =>
                    Interlocked.Exchange(ref cancellationRequested, 1));
                task = RunAsync(operation);
            }

            public bool IsCompleted => task.IsCompleted;
            public bool IsCancellationRequested => Volatile.Read(ref cancellationRequested) != 0;

            public void Cancel()
            {
                if (task.IsCompleted) return;
                try { cancellation.Cancel(); }
                catch (ObjectDisposedException) { }
            }

            public async UniTask<T> WaitAsync(CancellationToken callerToken)
            {
                Interlocked.Increment(ref waiterCount);
                try
                {
                    return await task.AsUniTask().AttachExternalCancellation(callerToken);
                }
                finally
                {
                    if (Interlocked.Decrement(ref waiterCount) == 0 && !task.IsCompleted)
                        Cancel();
                }
            }

            private async Task<T> RunAsync(Func<CancellationToken, Task<T>> operation)
            {
                try
                {
                    return await operation(cancellation.Token);
                }
                finally
                {
                    cancellationRegistration.Dispose();
                    cancellation.Dispose();
                }
            }
        }
    }
}
