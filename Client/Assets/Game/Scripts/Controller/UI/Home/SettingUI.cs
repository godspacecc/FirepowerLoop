using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>设置界面，负责承载分页导航和设置内容。</summary>
    public class SettingUI : BaseUI
    {
        public Button AudioTabButton;
        public Button BtnExit;
        public Button ControlsTabButton;
        public Button GeneralTabButton;
        public Button NetworkTabButton;
        public GameObject SettingAudioRoot;
        public GameObject SettingControlsRoot;
        public GameObject SettingGeneralRoot;
        public GameObject SettingMobileRoot;
        public GameObject SettingNetworkRoot;
        public SettingTabLabelColorsView TabLabelColorsView;
    }
}
