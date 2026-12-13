using UnityEngine;
using UnityEngine.UI;

namespace Game
{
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
