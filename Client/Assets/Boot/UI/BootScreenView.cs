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

        /// <summary>玩家请求重试、复制诊断详情或退出游戏时触发。</summary>
        public event Action RetryRequested;
        public event Action CopyDetailsRequested;
        public event Action QuitRequested;
        /// <summary>玩家请求编辑资源服务器时由流程判断是否允许开始。</summary>
        public event Func<bool> ResourceServerEditStarting;
        /// <summary>玩家保存或取消资源服务器编辑时通知启动流程。</summary>
        public event Action<bool> ResourceServerEditFinished;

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

        /// <summary>订阅启动资源状态；替换或销毁启动组件时先解除旧订阅。</summary>
        public void BindResourceBoot(ResourceBoot resourceBoot)
        {
            if (_resourceBoot == resourceBoot) return;
            if (_resourceBoot) _resourceBoot.PresentationChanged -= ApplyPresentation;
            _resourceBoot = resourceBoot;
            if (_resourceBoot) _resourceBoot.PresentationChanged += ApplyPresentation;
        }

        /// <summary>显示启动界面。</summary>
        public void Show()
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
        }

        /// <summary>让启动界面在场景切换后继续存在。</summary>
        public void KeepAlive() => DontDestroyOnLoad(gameObject);

        /// <summary>显示启动中的状态文字。</summary>
        public void ShowBusy(string status) => _updateView.RenderBusy(status);

        /// <summary>显示一般启动状态文字。</summary>
        public void ShowNormal(string status) => _updateView.RenderNormal(status);

        /// <summary>显示启动失败信息和可执行操作。</summary>
        public void ShowFailure(BootFailure failure) => _updateView.RenderFailure(failure);

        /// <summary>显示复制诊断详情后的提示。</summary>
        public void ShowCopiedNotice() => _updateView.ShowCopiedNotice();

        /// <summary>更新失败页资源服务器入口的可见状态和可用状态。</summary>
        public void SetResourceServerAvailability(bool available, bool showEntry) =>
            _resourceServerView.SetAvailability(available, showEntry);

        /// <summary>下一帧释放整个启动界面预制体。</summary>
        public void Release() => DestroyOwnedObject(gameObject);

        /// <summary>移除当前重复启动场景创建的界面对象。</summary>
        public void DiscardDuplicate()
        {
            gameObject.SetActive(false);
            DestroyOwnedObject(gameObject);
        }

        /// <summary>把启动流程发布的数据交给状态视图呈现。</summary>
        private void ApplyPresentation(BootPresentationUpdate update) => _updateView.Apply(update);
        private void OnRetryClicked() => RetryRequested?.Invoke();
        private void OnCopyDetailsClicked() => CopyDetailsRequested?.Invoke();
        private void OnQuitClicked() => QuitRequested?.Invoke();

        /// <summary>请求 Launcher 判定当前是否允许打开资源服务器编辑器。</summary>
        private void OnResourceServerEditRequested()
        {
            if (ResourceServerEditStarting?.Invoke() == true)
                _resourceServerView.OpenEditorAsync().Forget();
        }

        /// <summary>把资源服务器编辑结果交回启动流程。</summary>
        private void OnResourceServerEditFinished(bool restart) => ResourceServerEditFinished?.Invoke(restart);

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
            BindResourceBoot(null);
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
