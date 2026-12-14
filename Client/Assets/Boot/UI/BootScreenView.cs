using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Boot.UI
{
    /// <summary>组合启动界面子视图，处理界面生命周期并把玩家操作交给 Launcher。</summary>
    public sealed class BootScreenView : MonoBehaviour, IBootUpdateInteraction
    {
        /// <summary>显示启动状态、下载进度、失败信息及操作按钮的子视图。</summary>
        [SerializeField] private HotUpdateView _updateView;
        /// <summary>编辑资源服务器地址的子视图。</summary>
        [SerializeField] private BootResourceServerView _resourceServerView;

        /// <summary>标记子视图引用已校验且事件已绑定。</summary>
        private bool _initialized;
        /// <summary>当前向界面发布启动状态的资源流程。</summary>
        private ResourceBoot _resourceBoot;
        /// <summary>提供启动决策并接收玩家操作的启动流程。</summary>
        private IBootScreenHost _host;

#if UNITY_INCLUDE_TESTS
        /// <summary>初始化测试构造的界面对象。</summary>
        public void InitializeForTests()
        {
            _updateView.InitializeForTests();
            _resourceServerView.InitializeForTests();
            InitializeOnce();
        }
#endif

        /// <summary>验证子视图引用并连接它们的玩家操作事件。</summary>
        private void Awake() => InitializeOnce();

        /// <summary>只执行一次界面引用校验和事件绑定。</summary>
        private void InitializeOnce()
        {
            if (_initialized) return;
            RequireAssigned(GetComponent<Canvas>(), nameof(Canvas));
            if (transform.parent)
                throw new InvalidOperationException($"BootScreenView 必须位于 Canvas 根对象：{GetHierarchyPath(transform)}");
            RequireAssigned(_updateView, nameof(_updateView));
            RequireAssigned(_resourceServerView, nameof(_resourceServerView));
            if (!_updateView.transform.IsChildOf(transform))
                throw new InvalidOperationException("BootScreenView 的 HotUpdateView 必须位于界面预制体内部。");
            if (!_resourceServerView.transform.IsChildOf(transform))
                throw new InvalidOperationException("BootScreenView 的 BootResourceServerView 必须位于界面预制体内部。");

            _updateView.OnRetryClicked += OnRetryClicked;
            _updateView.OnCopyDetailsClicked += OnCopyDetailsClicked;
            _updateView.OnQuitClicked += OnQuitClicked;
            _resourceServerView.EditRequested += OnResourceServerEditRequested;
            _resourceServerView.EditFinished += OnResourceServerEditFinished;
            _initialized = true;
        }

        /// <summary>连接启动流程和资源流程，并接管界面的状态呈现与事件订阅。</summary>
        public void AttachHost(IBootScreenHost host, ResourceBoot resourceBoot)
        {
            if (_host != host)
            {
                DetachHost();
                _host = host;
                if (_host != null)
                {
                    _host.PresentationChanged += ApplyHostUpdate;
                    _host.Destroying += OnHostDestroying;
                }
            }

            BindResourceBoot(resourceBoot);
            if (_host != null && Application.isPlaying)
                DontDestroyOnLoad(gameObject);
            RefreshResourceServerAvailability();
        }

        /// <summary>连接或解除资源流程的显示更新和资源服务器状态通知。</summary>
        private void BindResourceBoot(ResourceBoot resourceBoot)
        {
            if (_resourceBoot == resourceBoot) return;
            if (_resourceBoot)
            {
                _resourceBoot.PresentationChanged -= ApplyPresentation;
                _resourceBoot.ApkUpdateActivityChanged -= RefreshResourceServerAvailability;
            }

            _resourceBoot = resourceBoot;
            if (_resourceBoot)
            {
                _resourceBoot.PresentationChanged += ApplyPresentation;
                _resourceBoot.ApkUpdateActivityChanged += RefreshResourceServerAvailability;
            }
        }

        /// <summary>下一帧释放整个启动界面预制体。</summary>
        private void Release() => DestroyOwnedObject(gameObject);

        /// <summary>移除当前重复启动场景创建的界面对象。</summary>
        public void DiscardDuplicate()
        {
            gameObject.SetActive(false);
            DestroyOwnedObject(gameObject);
        }

        /// <summary>把启动流程发布的状态映射为界面内容。</summary>
        private void ApplyHostUpdate(BootScreenUpdate update)
        {
            if (update.Mode == BootScreenUpdateMode.Release)
            {
                Release();
                return;
            }

            switch (update.Mode)
            {
                case BootScreenUpdateMode.Busy:
                    Show();
                    _updateView.RenderBusy(GetStatusText(update.Status));
                    break;
                case BootScreenUpdateMode.Normal:
                    Show();
                    _updateView.RenderNormal(GetStatusText(update.Status));
                    break;
                case BootScreenUpdateMode.NormalText:
                    Show();
                    _updateView.RenderNormal(update.Text);
                    break;
                case BootScreenUpdateMode.Failure:
                    Show();
                    _updateView.RenderFailure(update.Failure);
                    break;
                case BootScreenUpdateMode.CopiedNotice:
                    _updateView.ShowCopiedNotice();
                    break;
                case BootScreenUpdateMode.ResourceServerAvailability:
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(update), update.Mode, null);
            }

            RefreshResourceServerAvailability();
        }

        /// <summary>呈现资源流程发布的状态、下载进度和版本信息。</summary>
        private void ApplyPresentation(BootPresentationUpdate update)
        {
            _updateView.Apply(update);
            RefreshResourceServerAvailability();
        }

        /// <summary>把界面按钮操作交给启动流程处理。</summary>
        private void OnRetryClicked() => _host?.RetryStartup();
        /// <summary>把复制诊断信息的操作交给启动流程处理。</summary>
        private void OnCopyDetailsClicked() => _host?.CopyDiagnostics();
        /// <summary>把退出操作交给启动流程处理。</summary>
        private void OnQuitClicked() => _host?.Quit();

        /// <summary>请求 Launcher 判定当前是否允许打开资源服务器编辑器。</summary>
        private void OnResourceServerEditRequested()
        {
            if (_host != null && _host.TryBeginResourceServerEdit())
                _resourceServerView.OpenEditorAsync().Forget();
        }

        /// <summary>把资源服务器编辑结果交回启动流程。</summary>
        private void OnResourceServerEditFinished(bool restart) => _host?.FinishResourceServerEdit(restart);

        /// <summary>按启动流程提供的准入结果更新资源服务器入口。</summary>
        private void RefreshResourceServerAvailability()
        {
            if (_host == null) return;
            _resourceServerView.SetAvailability(_host.CanEditResourceServer, _host.ShouldShowResourceServer);
        }

        /// <summary>显示启动界面。</summary>
        private void Show()
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
        }

        /// <summary>将启动状态映射为当前语言的玩家文案。</summary>
        private static string GetStatusText(BootScreenStatus status)
        {
            switch (status)
            {
                case BootScreenStatus.ResourcesInitializing: return BootTexts.BootStatusResourcesInitializing;
                case BootScreenStatus.InstallerExit: return BootTexts.BootStatusInstallerExit;
                case BootScreenStatus.GameEntering: return BootTexts.BootStatusGameEntering;
                case BootScreenStatus.GameRestarting: return BootTexts.BootStatusGameRestarting;
                case BootScreenStatus.ResourceserverReconnecting: return BootTexts.BootStatusResourceserverReconnecting;
                case BootScreenStatus.MainInitializing: return BootTexts.BootMainInitializing;
                case BootScreenStatus.ConfigLoading: return BootTexts.BootConfigLoading;
                case BootScreenStatus.HomeLoading: return BootTexts.BootHomeLoading;
                default: throw new ArgumentOutOfRangeException(nameof(status), status, null);
            }
        }

        /// <summary>解除启动流程和资源流程的事件订阅。</summary>
        private void DetachHost()
        {
            if (_host != null)
            {
                _host.PresentationChanged -= ApplyHostUpdate;
                _host.Destroying -= OnHostDestroying;
            }

            _host = null;
            BindResourceBoot(null);
        }

        private void OnHostDestroying() => DetachHost();

        public UniTask<BootUpdateAction> RequestActionAsync(
            BootUpdatePrompt prompt,
            CancellationToken cancellationToken,
            Action copyDetails = null) =>
            _updateView.RequestActionAsync(prompt, cancellationToken, copyDetails);

        public void ShowDownload(Action cancel) => _updateView.ShowDownload(cancel);

        public void ShowInstalling(Action defer) => _updateView.ShowInstalling(defer);

        public void ShowInstallerDetailsCopiedNotice() => _updateView.ShowInstallerDetailsCopiedNotice();

        /// <summary>解除资源状态和子视图事件订阅。</summary>
        private void OnDestroy()
        {
            DetachHost();
            if (!_initialized) return;
            _updateView.OnRetryClicked -= OnRetryClicked;
            _updateView.OnCopyDetailsClicked -= OnCopyDetailsClicked;
            _updateView.OnQuitClicked -= OnQuitClicked;
            _resourceServerView.EditRequested -= OnResourceServerEditRequested;
            _resourceServerView.EditFinished -= OnResourceServerEditFinished;
        }

        private void RequireAssigned(UnityEngine.Object value, string field)
        {
            if (!value)
                throw new InvalidOperationException($"BootScreenView 必需引用缺失：{name}.{field}");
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

        private static void DestroyOwnedObject(GameObject target)
        {
            if (!target) return;
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }
    }
}
