using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    public class DefenseBackpackSlotBoxUI : BaseBoxUI
    {
        public Button BtnSelect;
        public Image Background;
        public TextMeshProUGUI WeaponText;
        /// <summary>此格武器的耐久数字和进度填充。</summary>
        public TextMeshProUGUI DurabilityText;
        public Image DurabilityFill;
    }
}
