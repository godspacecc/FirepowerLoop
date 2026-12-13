using System.Collections.Generic;
using QFramework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game
{
    /// <summary>点击界面背景时执行的操作。</summary>
    public enum BackgroundClickEffect
    {
        /// <summary>忽略点击。</summary>
        None,
        /// <summary>只关闭当前界面。</summary>
        CloseOnly,
        /// <summary>关闭当前界面，并把这次点击交给背景后面的可点击内容。</summary>
        CloseThrough,
        /// <summary>把这次点击交给背景后面的可点击内容，当前界面保持打开。</summary>
        ThroughOnly
    }

    /// <summary>界面背景使用的颜色样式。</summary>
    public enum BackgroundColorType
    {
        /// <summary>背景透明。</summary>
        Transparent,
        /// <summary>灰色背景。</summary>
        Gray,
        /// <summary>深灰色背景。</summary>
        DarkGray,
        /// <summary>黑色背景。</summary>
        Black,
        /// <summary>使用自定义颜色。</summary>
        Custom
    }

    /// <summary>窗口背景设置，负责描述背景颜色、透明度和点击操作。</summary>
    public sealed class BackgroundConfig
    {
        /// <summary>选择背景颜色样式。</summary>
        public BackgroundColorType ColorType = BackgroundColorType.Transparent;
        /// <summary>自定义颜色样式下使用的颜色。</summary>
        public Color CustomColor = Color.clear;
        /// <summary>点击背景时执行的操作。</summary>
        public BackgroundClickEffect ClickEffect = BackgroundClickEffect.CloseOnly;
        /// <summary>背景透明度，0 为透明，1 为不透明。</summary>
        public float Alpha = 0.5f;

        /// <summary>根据设置生成背景颜色。</summary>
        public Color GetBackgroundColor()
        {
            var alpha = Mathf.Clamp01(Alpha);
            switch (ColorType)
            {
                case BackgroundColorType.Transparent:
                    return Color.clear;
                case BackgroundColorType.Gray:
                    return new Color(0.5f, 0.5f, 0.5f, alpha);
                case BackgroundColorType.DarkGray:
                    return new Color(0.3f, 0.3f, 0.3f, alpha);
                case BackgroundColorType.Black:
                    return new Color(0f, 0f, 0f, alpha);
                case BackgroundColorType.Custom:
                    return new Color(CustomColor.r, CustomColor.g, CustomColor.b, alpha);
                default:
                    return Color.clear;
            }
        }
    }

    /// <summary>界面控制器基类，负责加载、显示和关闭界面。</summary>
    public abstract class BaseUICtrl : IController
    {
        /// <summary>当前绑定的界面对象。</summary>
        protected BaseUI BaseUI;
        private bool _initialized;
        private bool _isActive;
        /// <summary>应用关闭过程中设为 true，避免再清理临时背景。</summary>
        private bool _isApplicationQuitting;
        /// <summary>记录退出清理是否已登记，避免重复登记。</summary>
        private bool _isQuitCallbackRegistered;
        private readonly Dictionary<BaseUI, BackgroundRuntime> _backgroundsByUi = new Dictionary<BaseUI, BackgroundRuntime>();

        /// <summary>返回界面的资源路径。</summary>
        protected abstract string Path();
        /// <summary>界面首次加载时调用。</summary>
        protected abstract void OnInit();
        /// <summary>每次显示界面时调用。</summary>
        protected abstract void OnShow();
        /// <summary>界面关闭时调用。</summary>
        protected abstract void OnHide();
        /// <summary>界面销毁时调用。</summary>
        protected virtual void OnUnload() { }
        /// <summary>判断普通关闭操作能否关闭界面；默认允许。</summary>
        protected virtual bool CanHide() { return true; }
        /// <summary>返回背景设置；留空表示不显示背景。</summary>
        protected virtual BackgroundConfig GetBackgroundConfig() { return null; }
        /// <summary>玩家点击界面背景时调用。</summary>
        protected virtual void OnBackgroundClick(PointerEventData eventData)
        {
            var runtime = TryGetCurrentBackground();
            if (runtime == null)
            {
                return;
            }

            switch (runtime.Config.ClickEffect)
            {
                case BackgroundClickEffect.CloseOnly:
                    Hide();
                    break;
                case BackgroundClickEffect.CloseThrough:
                    Hide();
                    PerformClickThrough(eventData);
                    break;
                case BackgroundClickEffect.ThroughOnly:
                    PerformClickThrough(eventData);
                    break;
            }
        }

        /// <summary>把这次点击交给背景后面的可点击内容。</summary>
        protected virtual void PerformClickThrough(PointerEventData eventData)
        {
            var eventSystem = ResolveEventSystem(eventData);
            if (eventData == null || eventSystem == null || BaseUI == null)
            {
                return;
            }

            var runtime = TryGetCurrentBackground();
            var results = new List<RaycastResult>();
            var seenHandlers = new HashSet<GameObject>();
            eventSystem.RaycastAll(eventData, results);
            foreach (var result in results)
            {
                var target = result.gameObject;
                if (target == null || ShouldSkipClickThroughTarget(runtime, target))
                {
                    continue;
                }

                var handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(target);
                if (handler == null || ShouldSkipClickThroughTarget(runtime, handler) || !seenHandlers.Add(handler))
                {
                    continue;
                }

                ExecuteEvents.Execute(handler, eventData, ExecuteEvents.pointerClickHandler);
                break;
            }
        }

        private static EventSystem ResolveEventSystem(PointerEventData eventData)
        {
            if (eventData == null)
            {
                return null;
            }

            var field = typeof(BaseEventData).GetField(
                "m_EventSystem",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            return (field?.GetValue(eventData) as EventSystem) ?? EventSystem.current;
        }

        /// <summary>返回界面所在的显示层。</summary>
        public abstract UILayer Layer();

        /// <summary>界面显示时是否挡住游戏操作。</summary>
        public virtual bool BlocksGame => true;

        /// <summary>临时弹窗遇到阻挡游戏操作的窗口时会关闭，也不能再次打开。</summary>
        public virtual bool IsTransientPopup => true;

        /// <summary>检查界面当前是否正在显示。</summary>
        public bool IsShow()
        {
            return BaseUI != null && _isActive;
        }

        /// <summary>显示界面；当前不允许打开时不执行。</summary>
        public void Show()
        {
            if (Layer() == UILayer.Popup && IsTransientPopup && !UIHelper.CanShowPopup()) return;
            EnsureLoaded(false);

            if (BaseUI == null)
            {
                return;
            }

            if (_isActive)
            {
                MoveToTop();
                return;
            }

            var runtime = TryGetCurrentBackground();
            if (runtime != null)
            {
                runtime.GameObject.SetActive(true);
            }

            BaseUI.gameObject.SetActive(true);
            MovePairToTop();
            _isActive = true;
            UIHelper.NotifyShown(this);
            OnShow();
        }

        /// <summary>提前加载并准备界面，但不显示。</summary>
        internal void Preload() => EnsureLoaded(true);

        /// <summary>显示或提前准备界面时共用加载和初始化步骤；已有界面的显示状态不受影响。</summary>
        private void EnsureLoaded(bool hideOnLoad)
        {
            if (BaseUI == null)
            {
                if (!ReferenceEquals(BaseUI, null))
                {
                    OnBaseUIDestroyed(BaseUI);
                }
                else
                {
                    ResetLoadedState();
                }

                Load();
            }

            if (BaseUI == null)
            {
                return;
            }

            try
            {
                if (!_initialized)
                {
                    OnInit();
                    _initialized = true;
                }
            }
            finally
            {
                // 先启用初始化时添加的清理组件，再立即隐藏界面，确保提前准备的界面也能正确清理。
                if (hideOnLoad && BaseUI != null && !_isActive) BaseUI.gameObject.SetActive(false);
            }
        }

        /// <summary>关闭界面；不允许关闭时保持显示。</summary>
        public void Hide()
        {
            if (BaseUI == null || !_isActive || !CanHide())
            {
                return;
            }

            OnHide();
            var runtime = TryGetCurrentBackground();
            if (runtime != null)
            {
                runtime.GameObject.SetActive(false);
            }

            BaseUI.gameObject.SetActive(false);
            _isActive = false;
            UIHelper.NotifyHidden(this);
        }

        /// <summary>将界面移到同层最上方，不会再次执行显示处理。</summary>
        public void MoveToTop()
        {
            if (Layer() == UILayer.Popup && IsTransientPopup && !UIHelper.CanShowPopup()) return;
            if (BaseUI != null)
            {
                MovePairToTop();
                UIHelper.NotifyShown(this);
            }
        }

        public IArchitecture GetArchitecture()
        {
            return global::Game.Game.Interface;
        }

        private void Load()
        {
            var relativePath = Path();
            if (!ResourceAddress.TryFromRelativePath(ResourceAddressKind.UiPrefab, relativePath, out var address, out var addressError))
            {
                Log.Error($"[BaseUICtrl] UI 相对路径无效：{relativePath ?? "<null>"}；{addressError}");
                return;
            }

            var prefab = LoadPrefab(address);
            if (prefab == null)
            {
                Log.Error($"[BaseUICtrl] UI Prefab 未找到：{address}");
                return;
            }

            var root = UIRoot.EnsureInstance();
            if (root == null)
            {
                return;
            }

            var layerObj = root.GetLayerObj(Layer());
            if (layerObj == null)
            {
                Log.Error($"[BaseUICtrl] UI 层级未找到：{Layer()}");
                return;
            }

            var gameObject = Object.Instantiate(prefab, layerObj, false);
            BaseUI = gameObject.GetComponent<BaseUI>();

            if (BaseUI == null)
            {
                Log.Error($"[BaseUICtrl] UI Prefab 缺少 BaseUI：{address}");
                Object.DestroyImmediate(gameObject);
                return;
            }

            // 可操作内容避开屏幕边缘；背景仍铺满屏幕。
            var safeAreaFitter = gameObject.GetComponent<SafeAreaFitter>() ?? gameObject.AddComponent<SafeAreaFitter>();
            safeAreaFitter.ApplyNow();

            var loadedUI = BaseUI;
            EnsureBackgroundFor(loadedUI, layerObj);
            loadedUI.OnTriggerDestroyEvent.Register(() => OnBaseUIDestroyed(loadedUI));
        }

        /// <summary>默认按资源路径加载界面；特殊情况下可以复用已加载的界面资源。</summary>
        protected virtual GameObject LoadPrefab(string address) => UIHelper.LoadPrefab(address);

        private void OnBaseUIDestroyed(BaseUI destroyedUI)
        {
            CleanupBackgroundFor(destroyedUI);
            if (!ReferenceEquals(BaseUI, destroyedUI))
            {
                return;
            }

            ResetLoadedState();
            UIHelper.NotifyHidden(this);
            try
            {
                OnUnload();
            }
            catch (System.Exception exception)
            {
                Log.Error($"[BaseUICtrl] UI 实例卸载异常：{exception}");
            }
        }

        private void ResetLoadedState()
        {
            BaseUI = null;
            _initialized = false;
            _isActive = false;
        }

        private void EnsureBackgroundFor(BaseUI ui, Transform layerObj)
        {
            if (ui == null || _backgroundsByUi.ContainsKey(ui))
            {
                return;
            }

            var config = GetBackgroundConfig();
            if (config == null)
            {
                return;
            }

            var background = new GameObject($"{ui.name}_Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            background.transform.SetParent(layerObj, false);
            var rect = background.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
            rect.SetSiblingIndex(Mathf.Max(0, ui.transform.GetSiblingIndex()));

            var image = background.GetComponent<Image>();
            image.color = config.GetBackgroundColor();
            image.raycastTarget = true;

            var relay = background.AddComponent<BackgroundClickRelay>();
            relay.Init(this, ui);
            background.SetActive(false);

            _backgroundsByUi[ui] = new BackgroundRuntime(ui, background, relay, config);
            RegisterQuitCallbackIfNeeded();
        }

        private void CleanupBackgroundFor(BaseUI ui)
        {
            if (ReferenceEquals(ui, null) || !_backgroundsByUi.TryGetValue(ui, out var runtime))
            {
                return;
            }

            _backgroundsByUi.Remove(ui);
            if (runtime.Relay != null)
            {
                runtime.Relay.Clear();
            }

            if (_isApplicationQuitting)
            {
                return;
            }

            if (runtime.GameObject != null)
            {
                DestroyBackground(runtime.GameObject);
            }

            UnregisterQuitCallbackIfUnused();
        }

        private static void DestroyBackground(GameObject background)
        {
            if (Application.isPlaying)
            {
                Object.Destroy(background);
            }
            else
            {
                Object.DestroyImmediate(background);
            }
        }

        private void RegisterQuitCallbackIfNeeded()
        {
            if (_isQuitCallbackRegistered)
            {
                return;
            }

            LifeCycle.RegisterQuit(OnApplicationQuit);
            _isQuitCallbackRegistered = true;
        }

        private void OnApplicationQuit()
        {
            _isApplicationQuitting = true;
            _isQuitCallbackRegistered = false;
        }

        private void UnregisterQuitCallbackIfUnused()
        {
            if (!_isQuitCallbackRegistered || _backgroundsByUi.Count > 0)
            {
                return;
            }

            LifeCycle.UnregisterQuit(OnApplicationQuit);
            _isQuitCallbackRegistered = false;
        }

        private BackgroundRuntime TryGetCurrentBackground()
        {
            return BaseUI != null && _backgroundsByUi.TryGetValue(BaseUI, out var runtime) ? runtime : null;
        }

        private void MovePairToTop()
        {
            var runtime = TryGetCurrentBackground();
            if (runtime != null && runtime.Transform != null)
            {
                runtime.Transform.SetAsLastSibling();
            }

            BaseUI.transform.SetAsLastSibling();
            if (runtime != null && runtime.Transform != null)
            {
                runtime.Transform.SetSiblingIndex(Mathf.Max(0, BaseUI.transform.GetSiblingIndex() - 1));
            }
        }

        private bool ShouldSkipClickThroughTarget(BackgroundRuntime runtime, GameObject target)
        {
            if (target == null)
            {
                return true;
            }

            if (runtime != null && runtime.GameObject != null && target.transform.IsChildOf(runtime.Transform))
            {
                return true;
            }

            return BaseUI != null && target.transform.IsChildOf(BaseUI.transform);
        }

        /// <summary>窗口背景运行数据，负责保存背景对象、点击处理组件和显示设置。</summary>
        private sealed class BackgroundRuntime
        {
            /// <summary>记录窗口、背景对象、点击处理组件和设置。</summary>
            public BackgroundRuntime(BaseUI owner, GameObject gameObject, BackgroundClickRelay relay, BackgroundConfig config)
            {
                Owner = owner;
                GameObject = gameObject;
                Relay = relay;
                Config = config;
            }

            /// <summary>背景所属的窗口实例。</summary>
            public BaseUI Owner { get; }
            /// <summary>窗口背景对应的对象。</summary>
            public GameObject GameObject { get; }
            public Transform Transform => GameObject != null ? GameObject.transform : null;
            /// <summary>处理背景点击的组件。</summary>
            public BackgroundClickRelay Relay { get; }
            /// <summary>窗口背景的颜色和点击设置。</summary>
            public BackgroundConfig Config { get; }
        }

        /// <summary>窗口背景点击转发器，负责把背景点击交给所属窗口处理。</summary>
        private sealed class BackgroundClickRelay : MonoBehaviour, IPointerClickHandler
        {
            /// <summary>收到点击后负责处理的界面控制器。</summary>
            private BaseUICtrl owner;
            /// <summary>背景所属的窗口实例。</summary>
            private BaseUI ui;

            /// <summary>指定接收背景点击的界面和窗口。</summary>
            public void Init(BaseUICtrl owner, BaseUI ui)
            {
                this.owner = owner;
                this.ui = ui;
            }

            /// <summary>解除与窗口的关联，避免旧背景继续响应。</summary>
            public void Clear()
            {
                owner = null;
                ui = null;
            }

            /// <summary>窗口仍有效时，把点击交给它处理。</summary>
            public void OnPointerClick(PointerEventData eventData)
            {
                if (owner == null || ui == null || !ReferenceEquals(owner.BaseUI, ui))
                {
                    return;
                }

                owner.OnBackgroundClick(eventData);
            }
        }
    }
}
