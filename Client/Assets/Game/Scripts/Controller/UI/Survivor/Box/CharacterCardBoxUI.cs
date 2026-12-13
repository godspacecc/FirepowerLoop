using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>角色卡片，负责显示角色信息和选择状态。</summary>
    public class CharacterCardBoxUI : BaseBoxUI
    {
        public TextMeshProUGUI ActionText;
        public Button BtnAction;
        public TextMeshProUGUI NameText;
        public Image Portrait;
        public Outline SelectionOutline;
    }
}
