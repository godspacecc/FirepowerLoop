using TMPro;
using UnityEngine;

namespace Game
{
    /// <summary>持有设置页固定本地化分页标签，并按当前分页更新文字颜色。</summary>
    public sealed class SettingTabLabelColorsView : MonoBehaviour
    {
        /// <summary>通用分页的固定标签。</summary>
        public TextMeshProUGUI GeneralTabLabel;

        /// <summary>音频分页的固定标签。</summary>
        public TextMeshProUGUI AudioTabLabel;

        /// <summary>操作分页的固定标签。</summary>
        public TextMeshProUGUI ControlsTabLabel;

        /// <summary>网络分页的固定标签。</summary>
        public TextMeshProUGUI NetworkTabLabel;

        /// <summary>分页选中时使用的文字颜色。</summary>
        private static readonly Color32 SelectedColor = new Color32(18, 52, 60, 255);

        /// <summary>分页未选中时使用的文字颜色。</summary>
        private static readonly Color32 NormalColor = new Color32(243, 235, 216, 255);

        /// <summary>保留固定标签的本地化组件，仅切换原有选中和未选中颜色。</summary>
        public void ApplySelection(bool general, bool audio, bool controls, bool network)
        {
            GeneralTabLabel.color = general ? SelectedColor : NormalColor;
            AudioTabLabel.color = audio ? SelectedColor : NormalColor;
            ControlsTabLabel.color = controls ? SelectedColor : NormalColor;
            NetworkTabLabel.color = network ? SelectedColor : NormalColor;
        }
    }
}
