using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    public class StartUI : BaseUI
    {
        public Button BtnCheckUpdate;
        public Button BtnContinue;
        public Button BtnExit;
        public Button BtnNewGame;
        public Button BtnSetting;
        /// <summary>开始页继续按钮展示的模式文案。</summary>
        public TextMeshProUGUI BtnContinueText;
        public RectTransform ButtonGroup;
        public RedPointView UpdateRedPoint;
        public TextMeshProUGUI UpdateStatusText;
        public TextMeshProUGUI VersionText;
        public Button BtnShop;
    }
}
