using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>幸存者结算界面，负责承载对局结果和后续操作。</summary>
    public class SurvivorResultUI : BaseUI
    {
        public Button BtnMenu;
        public Button BtnRestart;
        public TextMeshProUGUI ErrorText;
        public TextMeshProUGUI ScoreText;
        public TextMeshProUGUI TimeText;
    }
}
