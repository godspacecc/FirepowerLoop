using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>开始界面，负责承载开始操作、版本信息和更新提示。</summary>
    public class StartUI : BaseUI
    {
        public Button BtnCheckUpdate;
        public Button BtnContinue;
        public Button BtnExit;
        public Button BtnNewGame;
        public Button BtnSetting;
        public RectTransform ButtonGroup;
        public RedPointView UpdateRedPoint;
        public TextMeshProUGUI UpdateStatusText;
        public TextMeshProUGUI VersionText;
        public Button BtnShop;
    }
}
