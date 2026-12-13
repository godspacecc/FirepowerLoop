using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>快捷键条目组件，负责展示一个快捷键设置项。</summary>
    public class HotKeyItemBoxUI : BaseBoxUI
    {
        public TextMeshProUGUI ActionNameText;
        public TextMeshProUGUI BindingText;
        public Button RebindButton;
        public TextMeshProUGUI RebindButtonText;
    }
}
