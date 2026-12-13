using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>设置条目组件，负责展示一个设置项。</summary>
    public class SettingItemBoxUI : BaseBoxUI
    {
        public Button BtnContext;
        public TextMeshProUGUI TextContext;
        public TextMeshProUGUI TextSetting;
        public TMP_Dropdown ValueDropdown;
    }
}
