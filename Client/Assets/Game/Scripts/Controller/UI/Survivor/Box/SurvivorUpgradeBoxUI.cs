using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>幸存者强化卡片，负责显示一张强化选项。</summary>
    public class SurvivorUpgradeBoxUI : BaseBoxUI
    {
        public SurvivorUpgradeShape Accent;
        public Button BtnRefresh;
        public SurvivorUpgradeCardFeedback BtnSelect;
        public TextMeshProUGUI CategoryText;
        public TextMeshProUGUI DetailText;
        public GameObject FireBadge;
        public GameObject FrostBadge;
        public TextMeshProUGUI LevelText;
        public GameObject PierceBadge;
        public TextMeshProUGUI RefreshCountText;
        public TextMeshProUGUI TitleText;
        public Image UpgradeIcon;
    }
}
