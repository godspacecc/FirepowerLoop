using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using YooAsset;
using SharedBoot;

namespace Boot
{
    /// <summary>
    /// 负责安装包更新，以及启动资源的准备、校验和回退。
    /// </summary>
    public class ResourceBoot : MonoBehaviour
    {
        /// <summary>启动资源包的名称。</summary>
        private const string PACKAGE_NAME = "DefaultPackage";
        /// <summary>启动资源同时下载的文件数上限。</summary>
        private const int MAX_DOWNLOAD_COUNT = 10;
        /// <summary>远端资源版本请求的最长等待秒数。</summary>
        private const int REMOTE_VERSION_TIMEOUT_SECONDS = 8;
        /// <summary>远端资源清单请求的最长等待秒数。</summary>
        private const int REMOTE_MANIFEST_TIMEOUT_SECONDS = 15;
        /// <summary>保存上次成功启用的在线资源版本的键名。</summary>
        private const string LAST_SUCCESSFUL_HOST_VERSION_KEY = "FirepowerLoop.LastSuccessfulHostVersion";
        /// <summary>启动时需要的主流程和默认可用幸存者资源；下载与完整性检查使用相同范围。</summary>
        private static readonly string[] StartupResourceTags =
        {
            "startup", "arcade", "game-player", "survivor"
        };

        /// <summary>返回启动资源标签的副本，供下载量估算和资源检查使用。</summary>
        public static string[] GetStartupResourceTags() => (string[])StartupResourceTags.Clone();
        /// <summary>下载速度估算每次更新时的平滑比例。</summary>
        private const double DOWNLOAD_SPEED_SMOOTHING = 0.25d;

        /// <summary>编辑器中用于检查启动流程的资源模式。</summary>
        [Header("编辑器资源模式")]
        [SerializeField]
#if UNITY_EDITOR
        [Tooltip("编辑器运行时使用的资源加载模式")]
#endif
        private ResourcePlayMode _editorPlayMode = ResourcePlayMode.EditorSimulateMode;

        /// <summary>本次启动实际使用的资源模式。</summary>
        private ResourcePlayMode _actualPlayMode;
        /// <summary>启动资源是否已准备完成。</summary>
        private bool _isReady;
        /// <summary>最近一次资源初始化错误的标记。</summary>
        private string _lastError;
        /// <summary>当前使用的启动资源包。</summary>
        private ResourcePackage _package;
        /// <summary>当前启动资源下载任务。</summary>
        private ResourceDownloaderOperation _downloader;
        /// <summary>启动界面发出的整包更新交互入口。</summary>
        private IBootUpdateInteraction _updateInteraction;
        /// <summary>当前资源服务器地址。</summary>
        private string _resourceServer;
        /// <summary>资源初始化是否正在进行。</summary>
        private bool _isInitializing;
        /// <summary>地址更改后停止使用旧地址，并在当前操作结束后重新启动。</summary>
        private bool _serverChangeRequested;
        /// <summary>上次更新下载进度时已下载的字节数。</summary>
        private long _lastDownloadBytes;
        /// <summary>上次更新下载进度时的时间。</summary>
        private float _lastDownloadTime;
        /// <summary>平滑后的下载速度（字节/秒）；尚无有效数据时为 0。</summary>
        private double _smoothedDownloadBytesPerSecond;
        /// <summary>最近一次下载速度采样计算出的剩余时间。</summary>
        private double? _remainingSecondsEstimate;
        /// <summary>记录正在尝试和已确认的在线资源版本。</summary>
        private readonly ResourceVersionActivation _versionActivation = CreateVersionActivation();
        /// <summary>等待游戏主程序确认的在线资源版本。</summary>
        private string _pendingHostVersion;
        /// <summary>启动成功后要记录的资源来源。</summary>
        private BootResourceSource _pendingResourceSource;
        /// <summary>本次启动从服务器检测到的资源版本。</summary>
        private string _detectedHostVersion;
        /// <summary>Android 安装包更新流程。</summary>
        private ApkUpdateFlow _apkUpdate;
        /// <summary>Windows 安装包更新流程。</summary>
        private WindowsUpdateFlow _windowsUpdate;
        /// <summary>安装器已启动；启动器应结束，不能继续加载游戏主程序。</summary>
        public bool InstallerExitRequested { get; private set; }
        /// <summary>取消当前 Android 或 Windows 安装包更新的信号。</summary>
        private CancellationTokenSource _apkCancellation;
        /// <summary>Android 或 Windows 安装包更新是否正在运行。</summary>
        public bool IsApkUpdateActive { get; private set; }
        /// <summary>安装包更新开始或结束时触发。</summary>
        public event Action ApkUpdateActivityChanged;
        /// <summary>资源和整包更新流程发布的启动状态与下载进度。</summary>
        public event Action<BootPresentationUpdate> PresentationChanged;

        /// <summary>本次启动使用的资源模式。</summary>
        public ResourcePlayMode PlayMode => _actualPlayMode;
        /// <summary>启动资源是否已准备完成。</summary>
        public bool IsReady => _isReady;
        /// <summary>最近一次资源初始化错误的标记。</summary>
        public string LastError => _lastError;

#if UNITY_INCLUDE_TESTS
        public static Func<UniTask<string>> TestRawInitializationOutcome { get; set; }

        public static void ResetTestHooks()
        {
            TestRawInitializationOutcome = null;
        }
#endif

        private void Awake()
        {
            _isInitializing = false;
            _isReady = false;
            _lastError = null;
            _pendingHostVersion = null;
            _pendingResourceSource = BootResourceSource.EditorSimulate;
            _detectedHostVersion = string.Empty;
        }

        /// <summary>准备启动资源并检查游戏主程序所需文件；失败时返回对应错误。</summary>
        public async UniTask<BootOperationResult> InitializeAsync()
        {
            if (_updateInteraction == null)
            {
                throw new InvalidOperationException(
                    "ResourceBoot 尚未配置启动界面交互，不能启动资源流程。");
            }

            if (_isInitializing)
            {
                Debug.LogWarning("[ResourceBoot] 资源系统正在初始化，请勿重复触发。");
                return _isReady
                    ? BootOperationResult.Success()
                    : BootOperationResult.Failed(BootFailure.Create(
                        BootFailureCode.HostInitializationFailed,
                        BootFailureStage.ResourceInitialization,
                        BootRetryScope.ResourceInitialization,
                        DiagnosticFields(("resourcePackage", PACKAGE_NAME))));
            }

            if (_isReady)
                return BootOperationResult.Success();

            _isInitializing = true;
            _serverChangeRequested = false;
            _lastError = null;
            _pendingHostVersion = null;
            _pendingResourceSource = BootResourceSource.EditorSimulate;
            _detectedHostVersion = string.Empty;
            BootResourceStartupState.Reset();

            try
            {
#if UNITY_INCLUDE_TESTS
                if (TestRawInitializationOutcome != null)
                {
                    return await InitializeFromTestRawOutcome();
                }
#endif

                WindowsInstaller.InvalidatePreviousHostCache();
                YooAssets.Initialize();
                DeterminePlayMode();

                BootOperationResult packageResult = await InitializePackage();
                if (!packageResult.Succeeded)
                    return packageResult;

                if (InstallerExitRequested) return Success();
                BootResourceStartupState.Publish(new BootResourceStartupInfo(
                    _pendingResourceSource,
                    _resourceServer,
                    _package.GetPackageVersion(),
                    _detectedHostVersion));
                _isReady = true;
                _lastError = null;
                RefreshVersion();
                return BootOperationResult.Success();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                _lastError = "资源初始化异常";
                return BootOperationResult.Failed(BootFailure.Unexpected(e, BootFailureStage.ResourceInitialization));
            }
            finally
            {
                _isInitializing = false;
            }
        }

        /// <summary>取消上次版本尝试并重新初始化启动资源。</summary>
        public async UniTask<BootOperationResult> ReinitializeForRetryAsync()
        {
            _versionActivation.Cancel();
            _isReady = false;
            return await InitializeAsync();
        }

        /// <summary>资源服务器地址变化时调用；取消下载，并在当前操作结束后停止旧地址流程。</summary>
        internal void RequestServerChange()
        {
            _serverChangeRequested = true;
            _apkCancellation?.Cancel();
            if (_downloader != null && !_downloader.IsDone)
                _downloader.CancelDownload();
        }

        private void RefreshVersion()
        {
            if (_package == null)
                return;

            PublishPresentation(BootPresentationUpdate.Version(_package.GetPackageVersion(), _detectedHostVersion));
        }

        private static IReadOnlyDictionary<string, string> DiagnosticFields(params (string key, string value)[] fields)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var field in fields)
            {
                result[field.key] = field.value;
            }

            return result;
        }

        private BootOperationResult Fail(
            BootFailureCode code,
            BootFailureStage stage,
            BootRetryScope retryScope,
            params (string key, string value)[] fields)
        {
            _lastError = code.ToString();
            return BootOperationResult.Failed(BootFailure.Create(code, stage, retryScope, DiagnosticFields(fields)));
        }

        private BootOperationResult Success()
        {
            return BootOperationResult.Success();
        }

        private void DeterminePlayMode()
        {
#if UNITY_EDITOR
            _actualPlayMode = _editorPlayMode;
#else
            _actualPlayMode = ResourcePlayMode.HostPlayMode;
#endif
        }

        /// <summary>读取默认和玩家保存的资源服务器地址；在线模式读取失败时停止启动，离线模式仍用内置资源。</summary>
        private async UniTask<BootOperationResult> LoadBootstrapConfigAsync()
        {
            try
            {
                var config = await BootstrapConfig.LoadAsync();
                _resourceServer = config.ResourceServer;
                return null;
            }
            catch (Exception e)
            {
                if (_actualPlayMode == ResourcePlayMode.OfflinePlayMode)
                {
                    // 离线启动不需要服务器地址；读取失败后清空地址，避免沿用旧值或设备自身地址。
                    _resourceServer = string.Empty;
                    Debug.LogWarning($"[ResourceBoot] 内置模式资源更新地址读取失败：{e.GetType().Name}；继续使用内置资源。");
                    return null;
                }

                Debug.LogException(e);
                return Fail(
                    BootFailureCode.BootstrapConfigInvalid,
                    BootFailureStage.BootstrapConfig,
                    BootRetryScope.None,
                    ("resourcePackage", PACKAGE_NAME));
            }
        }

        /// <summary>根据当前模式初始化资源包。</summary>
        private async UniTask<BootOperationResult> InitializePackage()
        {
            await ResetPackageAsync();

            switch (_actualPlayMode)
            {
#if UNITY_EDITOR
                case ResourcePlayMode.EditorSimulateMode:
                    return await InitializeEditorSimulateMode();
#endif
                case ResourcePlayMode.OfflinePlayMode:
                    return await InitializeOfflineMode();
                case ResourcePlayMode.HostPlayMode:
                    return await InitializeHostMode();
                default:
                    return Fail(
                        BootFailureCode.HostInitializationFailed,
                        BootFailureStage.ResourceInitialization,
                        BootRetryScope.ResourceInitialization,
                        ("playMode", _actualPlayMode.ToString()));
            }
        }

        /// <summary>释放旧资源包并重新创建启动资源包。</summary>
        private async UniTask ResetPackageAsync()
        {
            var oldPackage = YooAssets.TryGetPackage(PACKAGE_NAME);
            if (oldPackage != null)
            {
                var destroyOperation = oldPackage.DestroyAsync();
                await destroyOperation.WaitAsync();
                YooAssets.RemovePackage(oldPackage);
            }

            _package = YooAssets.CreatePackage(PACKAGE_NAME);
            YooAssets.SetDefaultPackage(_package);
        }

#if UNITY_EDITOR
        /// <summary>在编辑器中使用模拟资源初始化启动资源。</summary>
        private async UniTask<BootOperationResult> InitializeEditorSimulateMode()
        {
            SetStatus("编辑器模拟模式...");

            var simulateResult = EditorSimulateModeHelper.SimulateBuild(PACKAGE_NAME);

            var parameters = new EditorSimulateModeParameters();
            parameters.EditorFileSystemParameters = FileSystemParameters.CreateDefaultEditorFileSystemParameters(simulateResult.PackageRootDirectory);

            var operation = _package.InitializeAsync(parameters);
            await operation.WaitAsync();

            if (operation.Status != EOperationStatus.Succeed)
            {
                return Fail(
                    BootFailureCode.HostInitializationFailed,
                    BootFailureStage.ResourceInitialization,
                    BootRetryScope.ResourceInitialization,
                    ("operationStatus", operation.Status.ToString()),
                    ("resourcePackage", PACKAGE_NAME));
            }

            _pendingResourceSource = BootResourceSource.EditorSimulate;
            return await EnsurePackageManifestAsync("编辑器模拟模式");
        }
#endif

        private async UniTask<BootOperationResult> InitializeOfflineMode()
        {
            // 离线模式只使用内置资源，不连接资源服务器；地址读取失败也不影响启动。
            await LoadBootstrapConfigAsync();
            SetStatus(BootTexts.BootStatusModeOffline);

            var parameters = new OfflinePlayModeParameters();
            parameters.BuildinFileSystemParameters = FileSystemParameters.CreateDefaultBuildinFileSystemParameters();

            var operation = _package.InitializeAsync(parameters);
            await operation.WaitAsync();

            if (operation.Status != EOperationStatus.Succeed)
            {
                return Fail(
                    BootFailureCode.BuiltinResourceInvalid,
                    BootFailureStage.ResourceInitialization,
                    BootRetryScope.None,
                    ("operationStatus", operation.Status.ToString()),
                    ("resourcePackage", PACKAGE_NAME));
            }

            _pendingResourceSource = BootResourceSource.BuiltinFallback;
            return await EnsurePackageManifestAsync("离线模式");
        }

        /// <summary>读取资源版本和清单，再检查启动所需资源。</summary>
        private async UniTask<BootOperationResult> EnsurePackageManifestAsync(string stage)
        {
            var versionOp = _package.RequestPackageVersionAsync(true, 30);
            await versionOp.WaitAsync();

            if (versionOp.Status != EOperationStatus.Succeed)
            {
                return Fail(
                    BootFailureCode.PackageVersionRequestFailed,
                    BootFailureStage.ResourceVersion,
                    BootRetryScope.ResourceInitialization,
                    ("operationStatus", versionOp.Status.ToString()),
                    ("resourcePackage", PACKAGE_NAME),
                    ("resourceStage", stage));
            }

            if (!string.IsNullOrEmpty(versionOp.PackageVersion))
            {
                _detectedHostVersion = versionOp.PackageVersion;
            }

            var manifestOp = _package.UpdatePackageManifestAsync(versionOp.PackageVersion, 30);
            await manifestOp.WaitAsync();

            if (manifestOp.Status != EOperationStatus.Succeed)
            {
                return Fail(
                    BootFailureCode.PackageManifestUpdateFailed,
                    BootFailureStage.ResourceManifest,
                    BootRetryScope.ResourceInitialization,
                    ("operationStatus", manifestOp.Status.ToString()),
                    ("resourceVersion", versionOp.PackageVersion),
                    ("resourceStage", stage));
            }

            RefreshVersion();
            return ValidateRequiredLocations();
        }

        /// <summary>依次尝试在线资源、上次成功的缓存和内置资源；全部失败时保留在线错误供玩家重试。</summary>
        private async UniTask<BootOperationResult> InitializeHostMode()
        {
            BootOperationResult configResult = await LoadBootstrapConfigAsync();
            if (configResult != null)
                return configResult;

            // 先处理安装包更新；安装器启动后结束流程，否则继续检查游戏资源。
            if (AndroidApkInstaller.Supported || WindowsInstaller.Supported)
            {
                IsApkUpdateActive = true;
                ApkUpdateActivityChanged?.Invoke();
                try
                {
                    using (_apkCancellation = CancellationTokenSource.CreateLinkedTokenSource(this.GetCancellationTokenOnDestroy()))
                    {
                        if (WindowsInstaller.Supported)
                            InstallerExitRequested = await _windowsUpdate.RunAsync(_resourceServer, _apkCancellation.Token);
                        else await _apkUpdate.RunAsync(_resourceServer, _apkCancellation.Token);
                    }
                }
                catch (OperationCanceledException) when (_serverChangeRequested) { }
                finally
                {
                    _apkCancellation = null;
                    IsApkUpdateActive = false;
                    ApkUpdateActivityChanged?.Invoke();
                }
                if (_serverChangeRequested) return Fail(BootFailureCode.HostInitializationFailed,
                    BootFailureStage.ResourceInitialization, BootRetryScope.ResourceInitialization);
            }

            if (InstallerExitRequested) return Success();
            _versionActivation.RecoverInterrupted();
            string lastSuccessVersion = _versionActivation.LastGoodVersion;
            bool hasCachedVersion = !string.IsNullOrEmpty(lastSuccessVersion);

            SetStatus(BootTexts.BootStatusResourcesSystemInitializing);

            var remoteServices = new RemoteServices(_resourceServer);
            var parameters = new HostPlayModeParameters();
            parameters.BuildinFileSystemParameters = FileSystemParameters.CreateDefaultBuildinFileSystemParameters();
            parameters.CacheFileSystemParameters = FileSystemParameters.CreateDefaultCacheFileSystemParameters(remoteServices);

            var operation = _package.InitializeAsync(parameters);
            await operation.WaitAsync();

            BootOperationResult hostFailure = BootOperationResult.Failed(BootFailure.Create(
                BootFailureCode.HostInitializationFailed,
                BootFailureStage.ResourceInitialization,
                BootRetryScope.ResourceInitialization,
                DiagnosticFields(("operationStatus", operation.Status.ToString()),
                    ("resourcePackage", PACKAGE_NAME), ("operationError", operation.Error))));

            if (operation.Status == EOperationStatus.Succeed)
            {
                if (_serverChangeRequested) return hostFailure;
                SetStatus(BootTexts.BootStatusResourcesVersionFetching);
                var versionOp = _package.RequestPackageVersionAsync(true, REMOTE_VERSION_TIMEOUT_SECONDS);
                await versionOp.WaitAsync();
                if (_serverChangeRequested) return hostFailure;

                string remoteVersion = versionOp.Status == EOperationStatus.Succeed ? versionOp.PackageVersion : null;
                _detectedHostVersion = remoteVersion ?? string.Empty;
                if (versionOp.Status == EOperationStatus.Succeed && _versionActivation.CanTry(remoteVersion))
                {
                    SetStatus(BootTexts.BootStatusResourcesManifestLoading);
                    var manifestOp = _package.UpdatePackageManifestAsync(
                        remoteVersion,
                        REMOTE_MANIFEST_TIMEOUT_SECONDS);
                    await manifestOp.WaitAsync();
                    if (_serverChangeRequested) return hostFailure;

                    if (manifestOp.Status == EOperationStatus.Succeed)
                    {
                        RefreshVersion();
                        BootOperationResult downloadResult = await DownloadResources(remoteVersion);
                        if (downloadResult.Succeeded)
                            return downloadResult;
                        hostFailure = downloadResult;
                    }
                    else
                    {
                        hostFailure = Fail(BootFailureCode.PackageManifestUpdateFailed,
                            BootFailureStage.ResourceManifest, BootRetryScope.ResourceInitialization,
                            ("resourceVersion", remoteVersion), ("operationError", manifestOp.Error));
                    }
                }
                else
                {
                    hostFailure = Fail(BootFailureCode.PackageVersionRequestFailed,
                        BootFailureStage.ResourceVersion, BootRetryScope.ResourceInitialization,
                        ("operationError", versionOp.Status == EOperationStatus.Succeed
                            ? "资源版本为空或此前启动失败，已跳过。" : versionOp.Error),
                        ("resourceVersion", remoteVersion));
                }
            }

            if (_serverChangeRequested) return hostFailure;
            if (hasCachedVersion)
            {
                SetStatus(BootTexts.BootStatusResourcesSwitchingCached(lastSuccessVersion));
                BootOperationResult cachedResult = await FallbackToCachedVersion(lastSuccessVersion);
                if (cachedResult.Succeeded)
                    return cachedResult;
            }

            if (_serverChangeRequested) return hostFailure;
            SetStatus(BootTexts.BootStatusResourcesSwitchingBuiltin);
            BootOperationResult builtinResult = await FallbackToBuiltin();
            return ResolveHostFallbackResult(builtinResult, hostFailure);
        }

        /// <summary>内置资源可用时继续启动；内置资源也不可用时返回在线错误，供玩家重试。</summary>
        private BootOperationResult ResolveHostFallbackResult(
            BootOperationResult builtinResult, BootOperationResult hostFailure)
        {
            if (builtinResult.Succeeded)
                return builtinResult;

            Debug.LogWarning($"[ResourceBoot] 内置回退不可用：{builtinResult.Failure.Code}；保留在线失败：{hostFailure.Failure.Code}");
            _lastError = hostFailure.Failure.Code.ToString();
            return hostFailure;
        }

#if UNITY_INCLUDE_TESTS
        private async UniTask<BootOperationResult> InitializeFromTestRawOutcome()
        {
            string outcome = await TestRawInitializationOutcome();
            switch (outcome)
            {
                case "installer-exit":
                    InstallerExitRequested = true;
                    return Success();
                case "success":
                    _isReady = true;
                    return Success();
                case "resource-download-failed":
                    return Fail(
                        BootFailureCode.ResourceDownloadFailed,
                        BootFailureStage.ResourceDownload,
                        BootRetryScope.ResourceInitialization,
                        ("resourcePackage", PACKAGE_NAME));
                case "host-final-builtin-invalid":
                    return Fail(
                        BootFailureCode.BuiltinResourceInvalid,
                        BootFailureStage.ResourceInitialization,
                        BootRetryScope.None,
                        ("resourcePackage", PACKAGE_NAME),
                        ("operationStatus", "Failed"));
                default:
                    return Fail(
                        BootFailureCode.HostInitializationFailed,
                        BootFailureStage.ResourceInitialization,
                        BootRetryScope.ResourceInitialization,
                        ("resourcePackage", PACKAGE_NAME),
                        ("operationStatus", outcome ?? "null"));
            }
        }
#endif

        /// <summary>下载指定在线资源版本并检查结果，供后续主程序加载成功后确认版本。</summary>
        private async UniTask<BootOperationResult> DownloadResources(string version)
        {
            SetStatus(BootTexts.BootStatusResourcesChecking);

            _downloader = CreateStartupResourceDownloader();
            if (_downloader.TotalDownloadCount == 0)
            {
                BootOperationResult availabilityResult = ValidateRequiredLocations();
                if (!availabilityResult.Succeeded)
                    return availabilityResult;

                if (!TrySelectHostVersion(version))
                    return FailUnavailableHostVersion(version);
                _pendingResourceSource = BootResourceSource.HostLatest;
                SetStatus(BootTexts.BootStatusResourcesUpToDate);
                RefreshVersion();
                return Success();
            }

            PublishPresentation(BootPresentationUpdate.Downloading(
                BootTexts.BootStatusResourcesDownloading, 0f, 0,
                (ulong)_downloader.TotalDownloadBytes, 0, _downloader.TotalDownloadCount, 0, null));
            _lastDownloadTime = Time.realtimeSinceStartup;
            _lastDownloadBytes = 0;
            _smoothedDownloadBytesPerSecond = 0d;
            _remainingSecondsEstimate = null;

            _downloader.DownloadUpdateCallback = OnDownloadUpdate;
            _downloader.DownloadErrorCallback = OnDownloadError;
            _downloader.BeginDownload();

            await _downloader.WaitAsync();

            if (_downloader.Status != EOperationStatus.Succeed)
            {
                return Fail(
                    BootFailureCode.ResourceDownloadFailed,
                    BootFailureStage.ResourceDownload,
                    BootRetryScope.ResourceInitialization,
                    ("operationStatus", _downloader.Status.ToString()),
                    ("resourceVersion", version),
                    ("operationError", _downloader.Error));
            }

            BootOperationResult validationResult = ValidateRequiredLocations();
            if (!validationResult.Succeeded)
                return validationResult;

            if (!TrySelectHostVersion(version))
                return FailUnavailableHostVersion(version);
            _pendingResourceSource = BootResourceSource.HostLatest;
            PublishPresentation(BootPresentationUpdate.Busy(BootTexts.BootStatusResourcesDownloadComplete));
            RefreshVersion();
            return Success();
        }

        /// <summary>尝试使用上次成功版本的本地缓存；准备或校验失败时返回错误。</summary>
        private async UniTask<BootOperationResult> FallbackToCachedVersion(string version)
        {
            await ResetPackageAsync();

            var remoteServices = new RemoteServices(_resourceServer);
            var parameters = new HostPlayModeParameters();
            parameters.BuildinFileSystemParameters = FileSystemParameters.CreateDefaultBuildinFileSystemParameters();
            parameters.CacheFileSystemParameters = FileSystemParameters.CreateDefaultCacheFileSystemParameters(remoteServices);

            var operation = _package.InitializeAsync(parameters);
            await operation.WaitAsync();
            if (operation.Status != EOperationStatus.Succeed)
                return Fail(BootFailureCode.HostInitializationFailed,
                    BootFailureStage.ResourceInitialization, BootRetryScope.ResourceInitialization,
                    ("resourceStage", "缓存初始化"), ("operationError", operation.Error));

            var manifestOp = _package.UpdatePackageManifestAsync(
                version,
                REMOTE_MANIFEST_TIMEOUT_SECONDS);
            await manifestOp.WaitAsync();
            if (manifestOp.Status != EOperationStatus.Succeed)
                return Fail(BootFailureCode.PackageManifestUpdateFailed,
                    BootFailureStage.ResourceManifest, BootRetryScope.ResourceInitialization,
                    ("resourceStage", "缓存清单"), ("operationError", manifestOp.Error));

            _downloader = CreateStartupResourceDownloader();
            if (_downloader.TotalDownloadCount > 0)
            {
                SetStatus(BootTexts.BootStatusCacheIncomplete(_downloader.TotalDownloadCount));
                return Fail(BootFailureCode.ResourceDownloadFailed,
                    BootFailureStage.ResourceDownload, BootRetryScope.ResourceInitialization,
                    ("resourceStage", "缓存资源"), ("missingFileCount", _downloader.TotalDownloadCount.ToString()));
            }

            BootOperationResult validationResult = ValidateRequiredLocations();
            if (!validationResult.Succeeded)
                return validationResult;

            if (!TrySelectHostVersion(version))
                return FailUnavailableHostVersion(version);
            _pendingResourceSource = BootResourceSource.HostCached;
            _detectedHostVersion = _detectedHostVersion ?? string.Empty;
            SetStatus(BootTexts.BootStatusCacheUsing(version));
            RefreshVersion();
            return Success();
        }

        /// <summary>在线资源不可用时，尝试使用安装包内置资源继续启动。</summary>
        private async UniTask<BootOperationResult> FallbackToBuiltin()
        {
            _actualPlayMode = ResourcePlayMode.OfflinePlayMode;
            await ResetPackageAsync();

            var parameters = new OfflinePlayModeParameters();
            parameters.BuildinFileSystemParameters = FileSystemParameters.CreateDefaultBuildinFileSystemParameters();

            var operation = _package.InitializeAsync(parameters);
            await operation.WaitAsync();

            if (operation.Status != EOperationStatus.Succeed)
            {
                return Fail(
                    BootFailureCode.BuiltinResourceInvalid,
                    BootFailureStage.ResourceInitialization,
                    BootRetryScope.None,
                    ("operationStatus", operation.Status.ToString()),
                    ("resourcePackage", PACKAGE_NAME));
            }

            BootOperationResult manifestResult = await EnsurePackageManifestAsync("内置资源");
            if (!manifestResult.Succeeded)
                return manifestResult;

            _pendingResourceSource = BootResourceSource.BuiltinFallback;
            SetStatus(BootTexts.BootStatusBuiltinUsing);
            RefreshVersion();
            return Success();
        }

        /// <summary>创建在线资源版本记录器。</summary>
        private static ResourceVersionActivation CreateVersionActivation() =>
            new ResourceVersionActivation(LAST_SUCCESSFUL_HOST_VERSION_KEY + ".good",
                LAST_SUCCESSFUL_HOST_VERSION_KEY, LAST_SUCCESSFUL_HOST_VERSION_KEY);

        /// <summary>清除已保存的在线资源版本记录，并调用提供的缓存清理操作。</summary>
        internal static void ClearHostVersionHistory(Func<bool> invalidateCache) =>
            CreateVersionActivation().Clear(invalidateCache);

        /// <summary>结束在线资源版本确认流程。</summary>
        private void OnDestroy() => _versionActivation.End();

        /// <summary>登记准备启用的版本；版本已被拒绝或另一进程正在校验时返回 false。</summary>
        private bool TrySelectHostVersion(string version)
        {
            if (!_versionActivation.Begin(version))
                return false;

            _pendingHostVersion = version;
            return true;
        }

        /// <summary>报告在线资源版本无法启用。</summary>
        private BootOperationResult FailUnavailableHostVersion(string version) =>
            Fail(BootFailureCode.PackageVersionRequestFailed, BootFailureStage.ResourceVersion,
                BootRetryScope.ResourceInitialization, ("resourceVersion", version),
                ("operationError", "资源版本已被拒绝或正由另一个实例验证。"));

        /// <summary>游戏主程序加载成功后确认本次在线资源版本。</summary>
        public void CommitSuccessfulHostVersion()
        {
            _versionActivation.Commit(_pendingHostVersion);
            _pendingHostVersion = null;
        }

        /// <summary>游戏主程序加载失败时撤销本次在线资源版本记录。</summary>
        internal void RejectHostVersionActivation()
        {
            _versionActivation.Reject(_pendingHostVersion);
            _pendingHostVersion = null;
        }

        /// <summary>检查启动所需资源和 AOT 程序集是否可用。</summary>
        private BootOperationResult ValidateRequiredLocations()
        {
            BootOperationResult availabilityResult = ValidateStartupResources();
            if (!availabilityResult.Succeeded)
                return availabilityResult;

            if (_actualPlayMode != ResourcePlayMode.EditorSimulateMode)
                return ValidateAotDlls();

            return Success();
        }

        /// <summary>
        /// 在加载游戏主程序前检查启动所需资源和启动标签资源是否可用。
        /// 资源地址存在不代表文件已准备好；可选资源缺失不会阻止启动。
        /// </summary>
        private BootOperationResult ValidateStartupResources()
        {
            foreach (var address in GetRequiredAddresses())
            {
                if (!_package.CheckLocationValid(address))
                {
                    return Fail(
                        address.Equals("Game.dll.bytes", StringComparison.OrdinalIgnoreCase)
                            ? BootFailureCode.GameDllMissing
                            : BootFailureCode.RequiredResourceMissing,
                        BootFailureStage.ResourceValidation,
                        BootRetryScope.None,
                        ("resourceAddress", address));
                }
            }

            if (_actualPlayMode == ResourcePlayMode.EditorSimulateMode)
                return Success();

            var checkedPaths = new HashSet<string>(StringComparer.Ordinal);
            foreach (string address in GetRequiredAddresses())
            {
                BootOperationResult result = ValidateAvailableAsset(_package.GetAssetInfo(address), checkedPaths);
                if (!result.Succeeded)
                    return result;
            }

            foreach (AssetInfo asset in _package.GetAssetInfos(StartupResourceTags))
            {
                BootOperationResult result = ValidateAvailableAsset(asset, checkedPaths);
                if (!result.Succeeded)
                    return result;
            }

            return Success();
        }

        /// <summary>检查指定资源是否已能从当前资源来源读取，不实际加载资源。</summary>
        private BootOperationResult ValidateAvailableAsset(AssetInfo asset, HashSet<string> checkedPaths)
        {
            if (!checkedPaths.Add(asset.AssetPath))
                return Success();

            string exceptionType = string.Empty;
            try
            {
                if (!_package.IsNeedDownloadFromRemote(asset))
                    return Success();
            }
            catch (Exception exception)
            {
                // 离线资源没有对应文件时，查询会抛出异常；按资源不可用处理。
                exceptionType = exception.GetType().FullName;
            }

            return Fail(
                _actualPlayMode == ResourcePlayMode.OfflinePlayMode
                    ? BootFailureCode.BuiltinResourceInvalid
                    : BootFailureCode.ResourceDownloadFailed,
                BootFailureStage.ResourceValidation,
                _actualPlayMode == ResourcePlayMode.OfflinePlayMode
                    ? BootRetryScope.None
                    : BootRetryScope.ResourceInitialization,
                ("resourceAddress", asset.Address), ("exceptionType", exceptionType));
        }

        /// <summary>报告 AOT 清单缺失或无效。</summary>
        private BootOperationResult FailAotValidation(BootFailureCode code, string dllName)
        {
            return Fail(code, BootFailureStage.AotList, BootRetryScope.None, ("dllName", dllName));
        }

        /// <summary>读取 AOT 程序集清单并检查其中的文件是否可用。</summary>
        private BootOperationResult ValidateAotDlls()
        {
            const string aotListAddress = "HybridCLRAssemblyList.bytes";
            if (!_package.CheckLocationValid(aotListAddress))
                return FailAotValidation(BootFailureCode.AotListInvalid, aotListAddress);

            var handle = _package.LoadAssetSync<TextAsset>(aotListAddress);
            try
            {
                if (handle.Status != EOperationStatus.Succeed)
                    return FailAotValidation(BootFailureCode.AotListInvalid, aotListAddress);

                var textAsset = handle.AssetObject as TextAsset;
                if (textAsset == null)
                    return FailAotValidation(BootFailureCode.AotListInvalid, aotListAddress);

                if (!AotAssemblyManifest.TryParse(textAsset.text, "Game", allowLegacyEntries: true,
                        out var dlls, out string invalidName))
                    return FailAotValidation(BootFailureCode.AotListInvalid, invalidName ?? aotListAddress);

                var checkedPaths = new HashSet<string>(StringComparer.Ordinal);
                foreach (string dllName in dlls)
                {
                    string dllAddress = dllName + ".bytes";
                    if (!_package.CheckLocationValid(dllAddress))
                        return Fail(BootFailureCode.AotDllMissing, BootFailureStage.AotList, BootRetryScope.None, ("dllName", dllName));

                    BootOperationResult available = ValidateAvailableAsset(_package.GetAssetInfo(dllAddress), checkedPaths);
                    if (!available.Succeeded)
                        return available;
                }

                return Success();
            }
            finally
            {
                handle.Release();
            }
        }

        /// <summary>列出启动前必须存在的场景、配置和程序文件；缺失时在启动阶段报告错误。</summary>
        private IEnumerable<string> GetRequiredAddresses()
        {
            yield return "Scenes/Main";
            yield return "tbitem.bytes";
            yield return "Game.dll.bytes";
            yield return "HybridCLRAssemblyList.bytes";
        }

        /// <summary>更新界面显示的进度、下载量和速度估算。</summary>
        private void OnDownloadUpdate(DownloadUpdateData data)
        {
            float progress = data.Progress;

            float currentTime = Time.realtimeSinceStartup;
            float deltaTime = currentTime - _lastDownloadTime;
            if (deltaTime >= 0.5f)
            {
                long bytesDiff = data.CurrentDownloadBytes - _lastDownloadBytes;
                long bytesPerSecond = deltaTime > 0 ? (long)(bytesDiff / deltaTime) : 0;
                if (bytesPerSecond > 0)
                {
                    _smoothedDownloadBytesPerSecond = _smoothedDownloadBytesPerSecond <= 0d
                        ? bytesPerSecond
                        : _smoothedDownloadBytesPerSecond +
                          (bytesPerSecond - _smoothedDownloadBytesPerSecond) * DOWNLOAD_SPEED_SMOOTHING;
                }

                long remainingBytes = Math.Max(0L, data.TotalDownloadBytes - data.CurrentDownloadBytes);
                _remainingSecondsEstimate = _smoothedDownloadBytesPerSecond > 0d
                    ? remainingBytes / _smoothedDownloadBytesPerSecond
                    : (double?)null;

                _lastDownloadBytes = data.CurrentDownloadBytes;
                _lastDownloadTime = currentTime;
            }

            PublishPresentation(BootPresentationUpdate.Downloading(
                BootTexts.BootStatusResourcesDownloading, progress,
                (ulong)data.CurrentDownloadBytes, (ulong)data.TotalDownloadBytes,
                data.CurrentDownloadCount, data.TotalDownloadCount,
                (ulong)Math.Max(0d, _smoothedDownloadBytesPerSecond), _remainingSecondsEstimate));
        }

        /// <summary>
        /// 创建启动资源下载任务；下载和缓存检查使用相同的资源范围。
        /// </summary>
        private ResourceDownloaderOperation CreateStartupResourceDownloader()
        {
            return _package.CreateResourceDownloader(StartupResourceTags, MAX_DOWNLOAD_COUNT, 3);
        }

        /// <summary>记录下载失败的文件和原因。</summary>
        private void OnDownloadError(DownloadErrorData data)
        {
            Debug.LogError($"[ResourceBoot] 下载错误：{data.FileName}，底层错误：{data.ErrorInfo}");
        }

        /// <summary>更新界面显示的启动状态。</summary>
        private void SetStatus(string status)
        {
            PublishPresentation(BootPresentationUpdate.StatusOnly(status));
        }

        /// <summary>配置整包更新交互入口，并创建当前平台所需的更新流程。</summary>
        public void Configure(IBootUpdateInteraction updateInteraction)
        {
            _updateInteraction = updateInteraction ??
                throw new ArgumentNullException(nameof(updateInteraction), "ResourceBoot 必须配置启动界面交互后才能启动。");
            if (_apkUpdate == null) _apkUpdate = new ApkUpdateFlow(PublishPresentation, _updateInteraction);
            if (_windowsUpdate == null) _windowsUpdate = new WindowsUpdateFlow(PublishPresentation, _updateInteraction);
        }

        /// <summary>把更新流程的显示数据发送给当前启动界面。</summary>
        private void PublishPresentation(BootPresentationUpdate update) => PresentationChanged?.Invoke(update);

        /// <summary>根据资源服务器地址生成资源文件的下载地址。</summary>
        private class RemoteServices : IRemoteServices
        {
            /// <summary>资源服务器的基础地址。</summary>
            private readonly string _remoteURL;

            public RemoteServices(string remoteURL)
            {
                _remoteURL = remoteURL;
            }

            /// <summary>生成资源文件的主下载地址。</summary>
            public string GetRemoteMainURL(string fileName)
            {
                return $"{_remoteURL}/{fileName}";
            }

            /// <summary>生成资源文件的备用下载地址。</summary>
            public string GetRemoteFallbackURL(string fileName)
            {
                return $"{_remoteURL}/{fileName}";
            }
        }
    }
}
