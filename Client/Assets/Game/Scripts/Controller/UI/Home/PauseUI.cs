using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>暂停界面，负责承载继续、返回和设置等操作。</summary>
    public class PauseUI : BaseUI
    {
        public Button BtnContinue;
        public Button BtnOnline;
        public Button BtnSetting;
        public Button BtnExit;
        public TextMeshProUGUI OnlineActionText;
        public RectTransform PausePanel;
    }
}
