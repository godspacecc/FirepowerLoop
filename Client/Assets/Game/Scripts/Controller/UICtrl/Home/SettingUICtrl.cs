using UnityEngine.UI;
using QFramework;

namespace Game
{
    /// <summary>
    /// 设置窗口只负责左侧分页导航与关闭，不持有各设置项的业务状态。
    /// </summary>
    public sealed class SettingUICtrl : BaseUICtrl
    {
        /// <summary>设置窗口当前显示的页面。</summary>
        private enum Page
        {
            /// <summary>语言、画面和手机布局设置。</summary>
            General,
            /// <summary>音量设置。</summary>
            Audio,
            /// <summary>键盘和操作方式设置。</summary>
            Controls,
            /// <summary>网络连接设置。</summary>
            Network
        }

        private static Page lastPage;
        private readonly SettingGeneralPageCtrl general = new SettingGeneralPageCtrl();
        private readonly SettingAudioPageCtrl audio = new SettingAudioPageCtrl();
        private readonly SettingControlsPageCtrl controls = new SettingControlsPageCtrl();
        private readonly SettingNetworkPageCtrl network = new SettingNetworkPageCtrl();
        private BasePageCtrl current;

        private SettingUI UI => BaseUI as SettingUI;
        public override UILayer Layer() => UILayer.Dialog;
        protected override string Path() => "Home/Setting";

        protected override void OnInit()
        {
            UI.BtnExit.onClick.AddListener(Hide);
            UI.GeneralTabButton.onClick.AddListener(() => ShowPage(Page.General));
            UI.AudioTabButton.onClick.AddListener(() => ShowPage(Page.Audio));
            UI.ControlsTabButton.onClick.AddListener(() => ShowPage(Page.Controls));
            UI.NetworkTabButton.onClick.AddListener(() => ShowPage(Page.Network));

            general.SetUI(UI.SettingGeneralRoot.GetComponent<SettingGeneralPageUI>());
            audio.SetUI(UI.SettingAudioRoot.GetComponent<SettingAudioPageUI>());
            controls.SetUI(UI.SettingControlsRoot.GetComponent<SettingControlsPageUI>());
            network.SetUI(UI.SettingNetworkRoot.GetComponent<SettingNetworkPageUI>());
            this.RegisterEvent<MobileInputModeChangedEvent>(OnMobileInputModeChanged)
                .UnRegisterWhenGameObjectDestroyed(BaseUI);
        }

        protected override void OnShow() => RefreshNavigation();

        /// <summary>输入模式变化时刷新分页；界面隐藏时不处理。</summary>
        private void OnMobileInputModeChanged(MobileInputModeChangedEvent _)
        {
            RefreshNavigation();
        }

        /// <summary>界面显示时刷新分页，并按手机输入模式调整布局入口。</summary>
        private void RefreshNavigation()
        {
            if (!IsShow()) return;

            var mobile = this.GetSystem<MobileInputSystem>().IsMobileInputMode;
            UI.ControlsTabButton.gameObject.SetActive(!mobile);
            current?.Hide();
            current = null;
            ShowPage(lastPage == Page.Controls && mobile
                ? Page.General : lastPage);
        }

        protected override void OnHide()
        {
            current?.Hide();
            current = null;
        }

        protected override void OnUnload()
        {
            current = null;
        }

        private void ShowPage(Page page)
        {
            // 重复选择当前页不重新进入，保留未完成的按键录入或地址编辑。
            if (current != null && lastPage == page) return;
            current?.Hide();
            lastPage = page;
            current = page switch
            {
                Page.Audio => audio,
                Page.Controls => controls,
                Page.Network => network,
                _ => general
            };
            current.Show();
            SetTabState(UI.GeneralTabButton, page == Page.General);
            SetTabState(UI.AudioTabButton, page == Page.Audio);
            SetTabState(UI.ControlsTabButton, page == Page.Controls);
            SetTabState(UI.NetworkTabButton, page == Page.Network);
            UI.TabLabelColorsView.ApplySelection(
                page == Page.General,
                page == Page.Audio,
                page == Page.Controls,
                page == Page.Network);
        }

        /// <summary>选中分页保持可操作，以Prefab配置的强调色显示，避免把当前页表现成禁用项。</summary>
        private static void SetTabState(Button button, bool selected)
        {
            button.interactable = true;
            button.image.color = selected ? button.colors.selectedColor : button.colors.normalColor;
        }

        internal static bool ShouldShowDesktopDisplaySettings(UnityEngine.RuntimePlatform platform)
        {
            return SettingGeneralPageCtrl.ShouldShowDesktopDisplaySettings(platform);
        }
    }
}
