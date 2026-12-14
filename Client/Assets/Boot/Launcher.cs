using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Boot.UI;
using YooAsset;

namespace Boot
{
    /// <summary>主场景向 Launcher 报告的初始化阶段，用来更新启动页提示。</summary>
    public enum BootMainStartupStage
    {
        /// <summary>创建游戏系统并准备运行环境。</summary>
        InitializingGame,
        /// <summary>读取游戏运行所需的配置。</summary>
        LoadingGameConfig,
        /// <summary>准备玩家进入游戏后看到的开始界面。</summary>
        PreparingStartUI
    }

    /// <summary>
    /// 管理从 Boot 启动页到主场景就绪的流程，包括资源准备、程序集加载和失败处理。
    /// </summary>
    [RequireComponent(typeof(ResourceBoot))]
    public class Launcher : MonoBehaviour
    {
        [Header("界面引用")]
        [SerializeField] private HotUpdateView _updateView;
        [SerializeField] private Canvas _updateCanvas;

        /// <summary>当前负责推进启动流程的 Launcher；重复对象不能接管当前启动。</summary>
        private static Launcher current;
        /// <summary>执行资源初始化、版本检查和资源服务器更新的组件。</summary>
        private ResourceBoot _resourceBoot;
        /// <summary>记录启动阶段及 Unity 错误，供启动失败后定位问题；主场景就绪或对象销毁时停止记录。</summary>
        private BootStartupLogger _startupLog;
        /// <summary>标记启动或重试是否正在执行，用来阻止重复操作。</summary>
        private bool _isStarting;
        /// <summary>标记失败页按钮事件是否已绑定，避免重复订阅。</summary>
        private bool _viewEventsBound;
        /// <summary>标记 Launcher 是否正在销毁，防止异步流程继续访问已销毁的界面。</summary>
        private bool _destroying;
        /// <summary>当前展示给玩家的启动失败，用于显示详情和决定可执行的重试方式。</summary>
        private BootFailure _currentFailure;
        /// <summary>控制当前阶段是否允许修改资源服务器地址；资源准备完成后关闭。</summary>
        private bool _resourceServerAvailable = true;
        /// <summary>标记玩家正在编辑资源服务器地址，此时暂停处理正在进行的资源结果。</summary>
        private bool _resourceServerEditing;
        /// <summary>标记地址已保存，需要在当前资源操作结束后重新初始化资源。</summary>
        private bool _resourceServerRestartRequested;
        /// <summary>让启动流程等待地址编辑结束，避免旧地址的结果继续推进启动。</summary>
        private UniTaskCompletionSource _resourceServerEditGate;

        /// <summary>当前是否允许玩家修改资源服务器地址。</summary>
        public bool CanEditResourceServer => _resourceServerAvailable && !_resourceServerRestartRequested &&
            (!_resourceBoot || !_resourceBoot.IsApkUpdateActive);
        /// <summary>决定失败页是否显示资源服务器入口；仅在允许编辑且失败原因属于资源阶段时显示。</summary>
        public bool ShouldShowResourceServer => CanEditResourceServer && _currentFailure != null &&
            (_currentFailure.Code == BootFailureCode.BootstrapConfigInvalid ||
             _currentFailure.Code == BootFailureCode.HostInitializationFailed ||
             _currentFailure.Code == BootFailureCode.PackageVersionRequestFailed ||
             _currentFailure.Code == BootFailureCode.PackageManifestUpdateFailed ||
             _currentFailure.Code == BootFailureCode.ResourceDownloadFailed);
        /// <summary>资源服务器地址的编辑权限变化时通知失败页，以更新入口显示状态。</summary>
        public event Action<bool> ResourceServerAvailabilityChanged;
        /// <summary>当前启动流程的状态，用来拒绝启动结束后的重复上报和操作。</summary>
        private StartupTerminalState _terminalState = StartupTerminalState.Running;

#if UNITY_INCLUDE_TESTS
        public static Func<ResourcePackage> TestPackageResolver { get; set; }
        public static Func<UniTask<bool>> TestMainSceneLoader { get; set; }
        public static Action<string> TestClipboardWriter { get; set; }
        public static Func<BootFailure, bool> TestBootErrorLogWriter { get; set; }
        public static Action TestQuitPort { get; set; }

        public static void ResetTestPorts()
        {
            TestPackageResolver = null;
            TestMainSceneLoader = null;
            TestClipboardWriter = null;
            TestBootErrorLogWriter = null;
            TestQuitPort = null;
            DiagnosticReportSender.EndBoot();
            current = null;
        }

        public void InitializeForTests()
        {
            _updateView.InitializeForTests();
            InitializeOwner();
        }

        public UniTask StartForTestsAsync()
        {
            return RunStartupAsync();
        }
#endif

        /// <summary>描述 Launcher 当前所处的启动结束状态，避免不同终止结果互相覆盖。</summary>
        private enum StartupTerminalState
        {
            /// <summary>启动流程仍在执行。</summary>
            Running,
            /// <summary>安装器已启动，游戏即将退出。</summary>
            InstallerExitPending,
            /// <summary>主场景已就绪，正在收尾启动流程。</summary>
            ReadyPendingRelease,
            /// <summary>启动流程已完成，启动资源已释放。</summary>
            Released,
            /// <summary>启动流程因错误结束。</summary>
            Failed
        }

        /// <summary>更新主场景阶段对应的启动页提示和启动日志；无法接受上报时返回 false。</summary>
        public static bool TryReportMainStage(BootMainStartupStage stage)
        {
            if (!Enum.IsDefined(typeof(BootMainStartupStage), stage))
            {
                return false;
            }

            var owner = current;
            if (!owner || owner._terminalState != StartupTerminalState.Running)
            {
                return false;
            }

            owner.SetMainStage(stage);
            return true;
        }

        /// <summary>把主场景初始化进度显示在启动页并写入启动日志；仅接收当前流程的非空文本，最多 160 个字符。</summary>
        public static bool TryReportMainProgress(string message)
        {
            var owner = current;
            if (!owner || owner._terminalState != StartupTerminalState.Running || string.IsNullOrWhiteSpace(message))
                return false;

            string text = message.Length <= 160 ? message : message.Substring(0, 160);
            owner._updateView.RenderNormal(text);
            owner._startupLog?.RecordProgress(text);
            return true;
        }

        /// <summary>通知 Launcher 主场景已就绪，并开始提交版本和清理 Boot 启动界面。</summary>
        public static bool TryReportMainReady()
        {
            var owner = current;
            if (!owner || owner._terminalState != StartupTerminalState.Running)
            {
                return false;
            }

            owner._resourceBoot.CommitSuccessfulHostVersion();
            owner._terminalState = StartupTerminalState.ReadyPendingRelease;
            owner._startupLog?.RecordEvent(BootStartupEvent.MainReady);
            owner._startupLog?.Dispose();
            DiagnosticReportSender.MainReady();
            owner.ReleaseAfterNextFrameAsync().Forget();
            return true;
        }

        /// <summary>通知 Launcher 主场景初始化失败，并显示对应的失败页面。</summary>
        public static bool TryReportMainFailure()
        {
            return TryReportMainFailure(null);
        }

        /// <summary>报告主场景初始化失败，并附加供诊断使用的信息。</summary>
        public static bool TryReportMainFailure(IReadOnlyDictionary<string, string> diagnosticFields)
        {
            var owner = current;
            if (!owner || owner._terminalState != StartupTerminalState.Running)
            {
                return false;
            }

            owner._resourceBoot.RejectHostVersionActivation();
            owner._terminalState = StartupTerminalState.Failed;
            owner._updateView.gameObject.SetActive(true);
            owner.ShowFailure(BootFailure.Create(
                BootFailureCode.MainInitializationFailed,
                BootFailureStage.MainInitialization,
                BootRetryScope.None,
                diagnosticFields));
            return true;
        }

        /// <summary>必要时创建本次启动日志，并初始化 Launcher 的场景归属和资源组件。</summary>
        private void Awake()
        {
            if (!current)
            {
                _startupLog = new BootStartupLogger(Application.persistentDataPath, Application.version,
                    Application.platform.ToString());
                _startupLog.RecordEvent(BootStartupEvent.BootAwake,
                    "UnityVersion=" + Application.unityVersion);
                UpdatePackageCache.CleanCurrentInstallation();
            }
            InitializeOwner();
        }

        /// <summary>把固定启动事件及其附加信息写入当前启动日志；没有当前 Launcher 时忽略。</summary>
        public static void RecordStartupEvent(BootStartupEvent eventType, string detail = null)
        {
            if (current) current._startupLog?.RecordEvent(eventType, detail);
        }

        /// <summary>注册唯一启动负责人、保留启动界面，并订阅资源更新状态。</summary>
        private void InitializeOwner()
        {
            ValidateRequiredReferences();
            if (current && current != this)
            {
                Debug.LogWarning(
                    $"[Launcher] Boot 覆盖层所有者重复：当前={GetHierarchyPath(current.transform)}，拒绝覆盖={GetHierarchyPath(transform)}");
                if (_updateCanvas)
                {
                    _updateCanvas.gameObject.SetActive(false);
                    DestroyOwnedObject(_updateCanvas.gameObject);
                }

                enabled = false;
                return;
            }

            current = this;
            DiagnosticReportSender.BeginBoot();
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(gameObject);
                DontDestroyOnLoad(_updateCanvas.gameObject);
            }

            _resourceBoot = GetComponent<ResourceBoot>();
            if (!_resourceBoot)
            {
                throw MissingReference(nameof(_resourceBoot));
            }
            _resourceBoot.ApkUpdateActivityChanged -= OnApkUpdateActivityChanged;
            _resourceBoot.ApkUpdateActivityChanged += OnApkUpdateActivityChanged;
        }

        /// <summary>启动资源准备、程序集加载和主场景进入流程。</summary>
        private void Start()
        {
            RunStartupAsync().Forget();
        }

        /// <summary>推进启动期间的诊断信息采集。</summary>
        private void Update()
        {
            DiagnosticReportSender.TickBoot();
        }

        /// <summary>停止启动日志和事件监听，并取消等待中的资源地址编辑。</summary>
        private void OnDestroy()
        {
            _startupLog?.RecordEvent(BootStartupEvent.BootDestroyed);
            _startupLog?.Dispose();
            if (_resourceBoot) _resourceBoot.ApkUpdateActivityChanged -= OnApkUpdateActivityChanged;
            _destroying = true;
            _resourceServerEditGate?.TrySetCanceled();
            if (current != this)
            {
                return;
            }

            current = null;
            DiagnosticReportSender.EndBoot();
            if (_viewEventsBound)
            {
                _updateView.OnRetryClicked -= OnRetryClicked;
                _updateView.OnCopyDetailsClicked -= OnCopyDetailsClicked;
                _updateView.OnQuitClicked -= OnQuitClicked;
                _viewEventsBound = false;
            }
        }

        /// <summary>安装器更新状态变化时重新计算资源服务器地址入口的可用性。</summary>
        private void OnApkUpdateActivityChanged() => ResourceServerAvailabilityChanged?.Invoke(CanEditResourceServer);

        /// <summary>依次准备资源、加载游戏程序集并进入主场景；任一阶段失败时显示启动失败页。</summary>
        private async UniTask RunStartupAsync()
        {
            if (_isStarting)
            {
                Debug.LogWarning("[Launcher] 启动流程正在执行，请勿重复触发。");
                return;
            }

            _isStarting = true;

            try
            {
                _currentFailure = null;
                _startupLog?.RecordEvent(BootStartupEvent.ResourcesStarted);
                _updateView.gameObject.SetActive(true);
                _updateView.RenderBusy(BootTexts.BootStatusResourcesInitializing);

                _resourceBoot.Configure(_updateView);
                BindViewEvents();

                bool restartResources = _resourceServerRestartRequested;
                _resourceServerRestartRequested = false;
                BootOperationResult resourceResult;
                do
                {
                    _resourceServerAvailable = true;
                    ResourceServerAvailabilityChanged?.Invoke(CanEditResourceServer);
                    resourceResult = restartResources
                        ? await _resourceBoot.ReinitializeForRetryAsync()
                        : await _resourceBoot.InitializeAsync();
                    if (!this || _destroying) return;
                    // 地址编辑期间暂停处理旧服务器的结果；保存后先记下重启意图，等当前资源操作结束。
                    if (_resourceServerEditing)
                        await _resourceServerEditGate.Task;
                    if (!this || _destroying) return;
                    restartResources = _resourceServerRestartRequested;
                    _resourceServerRestartRequested = false;
                } while (restartResources);
                if (_resourceBoot.InstallerExitRequested)
                {
                    _terminalState = StartupTerminalState.InstallerExitPending;
                    _resourceServerAvailable = false;
                    ResourceServerAvailabilityChanged?.Invoke(false);
                    _updateView.RenderBusy(BootTexts.BootStatusInstallerExit);
                    OnQuitClicked();
                    return;
                }
                if (!RequireResult(resourceResult, BootFailureStage.ResourceInitialization, out resourceResult))
                {
                    return;
                }

                if (!resourceResult.Succeeded)
                {
                    ShowFailure(resourceResult.Failure);
                    return;
                }

                _resourceServerAvailable = false;
                ResourceServerAvailabilityChanged?.Invoke(false);
                var package = ResolveDefaultPackage();
                _startupLog?.RecordEvent(BootStartupEvent.ResourcesCompleted,
                    "ResourceVersion=" + package?.GetPackageVersion());
                _startupLog?.RecordEvent(BootStartupEvent.AssembliesStarted);
                BootOperationResult codeResult = await CodeLoader.LoadAsync(package);
                if (!RequireResult(codeResult, BootFailureStage.GameAssembly, out codeResult))
                {
                    _resourceBoot.RejectHostVersionActivation();
                    return;
                }

                if (!codeResult.Succeeded)
                {
                    _resourceBoot.RejectHostVersionActivation();
                    ShowFailure(codeResult.Failure);
                    return;
                }

                _startupLog?.RecordEvent(BootStartupEvent.AssembliesCompleted);
                _updateView.RenderNormal(BootTexts.BootStatusGameEntering);

                bool sceneLoaded = await GetMainSceneLoader()();
                _startupLog?.RecordEvent(BootStartupEvent.MainSceneResult, "Loaded=" + sceneLoaded);
                if (!sceneLoaded)
                {
                    ShowFailure(BootFailure.Create(
                        BootFailureCode.MainSceneLoadFailed,
                        BootFailureStage.MainScene,
                        BootRetryScope.MainScene,
                        DiagnosticFields(("sceneAddress", "Scenes/Main"))));
                    return;
                }
            }
            catch (OperationCanceledException) when (!this || _destroying)
            {
                // Launcher 销毁会取消地址编辑等待；忽略这次正常取消，避免将销毁误报为启动错误。
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                ShowFailure(BootFailure.Unexpected(e, BootFailureStage.Unexpected));
            }
            finally
            {
                _isStarting = false;
            }
        }

        /// <summary>资源和程序集已就绪时，只重新尝试加载主场景。</summary>
        private async UniTask RetryMainSceneAsync()
        {
            if (_isStarting)
            {
                return;
            }

            _isStarting = true;
            _currentFailure = null;
            _startupLog?.RecordEvent(BootStartupEvent.MainSceneRetry);
            _updateView.RenderBusy(BootTexts.BootStatusGameRestarting);

            try
            {
                bool sceneLoaded = await GetMainSceneLoader()();
                if (!sceneLoaded)
                {
                    ShowFailure(BootFailure.Create(
                        BootFailureCode.MainSceneLoadFailed,
                        BootFailureStage.MainScene,
                        BootRetryScope.MainScene,
                        DiagnosticFields(("sceneAddress", "Scenes/Main"))));
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                ShowFailure(BootFailure.Unexpected(e, BootFailureStage.MainScene));
            }
            finally
            {
                _isStarting = false;
            }
        }

        /// <summary>保存并展示启动失败信息，同时通知失败页更新可用操作。</summary>
        private void ShowFailure(BootFailure failure)
        {
            _currentFailure = failure ?? BootFailure.Create(
                BootFailureCode.UnexpectedException,
                BootFailureStage.Unexpected);
            _startupLog?.RecordFailure(_currentFailure);
            PersistBootFailure(_currentFailure);
            DiagnosticReportSender.RecordBoot(_currentFailure);
            Debug.LogWarning($"[Launcher] 启动失败：{_currentFailure.Code}");
            _updateView.gameObject.SetActive(true);
            _updateView.RenderFailure(_currentFailure);
            ResourceServerAvailabilityChanged?.Invoke(CanEditResourceServer);
        }

        /// <summary>把失败详情写入本机启动错误日志，供后续排查；写入失败不影响失败页显示。</summary>
        private static void PersistBootFailure(BootFailure failure)
        {
#if UNITY_INCLUDE_TESTS
            if (TestBootErrorLogWriter != null)
            {
                TestBootErrorLogWriter(failure);
                return;
            }
#endif

            if (!BootErrorLogStore.TryWrite(failure, out _, out string diagnostic))
            {
                Debug.LogWarning($"[Launcher] Boot 错误日志写入失败：{diagnostic ?? "unknown"}");
            }
        }

        /// <summary>按当前失败阶段重新执行可重试的启动步骤。</summary>
        public void OnRetryClicked()
        {
            if (_isStarting || _resourceServerEditing || _currentFailure == null)
            {
                return;
            }

            switch (_currentFailure.RetryScope)
            {
                case BootRetryScope.ResourceInitialization:
                    RunStartupAsync().Forget();
                    break;
                case BootRetryScope.MainScene:
                    RetryMainSceneAsync().Forget();
                    break;
            }
        }

        /// <summary>开始编辑资源服务器地址，并暂停当前启动流程消费资源结果；当前阶段不允许编辑时返回 false。</summary>
        public bool TryBeginResourceServerEdit()
        {
            if (!CanEditResourceServer || _resourceServerEditing)
                return false;
            _resourceServerEditing = true;
            _resourceServerEditGate = new UniTaskCompletionSource();
            return true;
        }

        /// <summary>结束资源服务器地址编辑；取消时继续当前启动，保存时等当前资源操作结束后重新初始化。</summary>
        public void FinishResourceServerEdit(bool restart)
        {
            if (!_resourceServerEditing)
                return;
            _resourceServerEditing = false;
            if (restart)
            {
                _resourceServerRestartRequested = true;
                _resourceBoot.RequestServerChange();
                _updateView.RenderBusy(BootTexts.BootStatusResourceserverReconnecting);
                ResourceServerAvailabilityChanged?.Invoke(false);
            }
            _resourceServerEditGate.TrySetResult();
            if (restart && !_isStarting)
                RunStartupAsync().Forget();
        }

        /// <summary>把当前失败的诊断详情复制到剪贴板，并提示玩家复制成功。</summary>
        private void OnCopyDetailsClicked()
        {
            if (_currentFailure == null)
            {
                return;
            }

#if UNITY_INCLUDE_TESTS
            if (TestClipboardWriter != null)
            {
                TestClipboardWriter(_currentFailure.CopyDetails);
            }
            else
#endif
            {
                GUIUtility.systemCopyBuffer = _currentFailure.CopyDetails;
            }

            _updateView.ShowCopiedNotice();
        }

        /// <summary>退出游戏。</summary>
        private void OnQuitClicked()
        {
#if UNITY_INCLUDE_TESTS
            if (TestQuitPort != null)
            {
                TestQuitPort();
                return;
            }
#endif

            Application.Quit();
        }

        /// <summary>将失败页的重试、复制和退出按钮连接到 Launcher 处理方法。</summary>
        private void BindViewEvents()
        {
            if (_viewEventsBound)
            {
                return;
            }

            _updateView.OnRetryClicked += OnRetryClicked;
            _updateView.OnCopyDetailsClicked += OnCopyDetailsClicked;
            _updateView.OnQuitClicked += OnQuitClicked;
            _viewEventsBound = true;
        }

        /// <summary>检查启动操作是否返回结果；缺少结果时转换为启动失败并显示失败页。</summary>
        private bool RequireResult(
            BootOperationResult result,
            BootFailureStage nullStage,
            out BootOperationResult safeResult)
        {
            if (result != null)
            {
                safeResult = result;
                return true;
            }

            safeResult = BootOperationResult.Failed(BootFailure.Create(
                BootFailureCode.UnexpectedException,
                nullStage));
            ShowFailure(safeResult.Failure);
            return false;
        }

        private static Func<UniTask<bool>> GetMainSceneLoader()
        {
#if UNITY_INCLUDE_TESTS
            return TestMainSceneLoader ?? (() => ResourceSceneLoader.LoadMainAsync());
#else
            return () => ResourceSceneLoader.LoadMainAsync();
#endif
        }

        /// <summary>取得默认资源包；测试时优先使用注入的资源包。</summary>
        private static ResourcePackage ResolveDefaultPackage()
        {
#if UNITY_INCLUDE_TESTS
            if (TestPackageResolver != null)
            {
                return TestPackageResolver();
            }
#endif

            return YooAssets.TryGetPackage("DefaultPackage");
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

        /// <summary>检查启动页和画布是否已配置，且层级关系符合启动场景要求。</summary>
        private void ValidateRequiredReferences()
        {
            RequireAssigned(_updateView, nameof(_updateView));
            RequireAssigned(_updateCanvas, nameof(_updateCanvas));
            if (_updateCanvas.transform.parent)
            {
                throw MissingReference(nameof(_updateCanvas));
            }

            if (!_updateView.transform.IsChildOf(_updateCanvas.transform))
            {
                throw MissingReference(nameof(_updateView));
            }
        }

        private void RequireAssigned(UnityEngine.Object value, string fieldName)
        {
            if (value)
            {
                return;
            }

            throw MissingReference(fieldName);
        }

        private InvalidOperationException MissingReference(string fieldName)
        {
            return new InvalidOperationException(
                $"Boot 必需引用缺失：{GetHierarchyPath(transform)}，组件字段：{GetType().Name}.{fieldName}");
        }

        private static string GetHierarchyPath(Transform target)
        {
            string path = target.name;
            while (target.parent)
            {
                target = target.parent;
                path = $"{target.name}/{path}";
            }

            return path;
        }

        /// <summary>将主场景上报的阶段写入日志，并显示对应的本地化启动提示。</summary>
        private void SetMainStage(BootMainStartupStage stage)
        {
            _startupLog?.RecordEvent(BootStartupEvent.MainStageChanged, "Stage=" + stage);
            switch (stage)
            {
                case BootMainStartupStage.InitializingGame:
                    _updateView.RenderNormal(BootTexts.BootMainInitializing);
                    break;
                case BootMainStartupStage.LoadingGameConfig:
                    _updateView.RenderNormal(BootTexts.BootConfigLoading);
                    break;
                case BootMainStartupStage.PreparingStartUI:
                    _updateView.RenderNormal(BootTexts.BootHomeLoading);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(stage), stage, null);
            }
        }

        /// <summary>确认主场景仍处于就绪收尾阶段后，在下一帧释放启动画布和 Launcher。</summary>
        private async UniTaskVoid ReleaseAfterNextFrameAsync()
        {
            var owner = this;
            await UniTask.NextFrame();
            if (current != owner || _terminalState != StartupTerminalState.ReadyPendingRelease)
            {
                return;
            }

            _terminalState = StartupTerminalState.Released;
            if (_updateCanvas)
            {
                DestroyOwnedObject(_updateCanvas.gameObject);
            }

            if (this)
            {
                DestroyOwnedObject(gameObject);
            }
        }

        /// <summary>按当前运行模式销毁由 Launcher 持有的对象。</summary>
        private static void DestroyOwnedObject(GameObject target)
        {
            if (!target)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(target);
                return;
            }

            DestroyImmediate(target);
        }
    }
}
