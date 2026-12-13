namespace Game
{
    /// <summary>手机设置页控制器，负责打开手机操作布局编辑。</summary>
    public sealed class SettingMobilePageCtrl : BasePageCtrl
    {
        private SettingMobilePageUI UI => BaseUI as SettingMobilePageUI;

        protected override void OnInit()
        {
            UI.OpenLayoutButton.onClick.AddListener(() => UIHelper.ShowUI<MobileControlLayoutUICtrl>());
        }

        protected override void OnShow()
        {
        }

        protected override void OnHide()
        {
        }
    }
}
