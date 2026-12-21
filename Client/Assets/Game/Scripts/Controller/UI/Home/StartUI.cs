using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>开始界面，负责承载开始操作、版本信息和更新提示。</summary>
    public class StartUI : BaseUI
    {
        /// <summary>手动检查更新的按钮。</summary>
        public Button BtnCheckUpdate;
        /// <summary>继续上次游戏的按钮。</summary>
        public Button BtnContinue;
        /// <summary>退出游戏的按钮。</summary>
        public Button BtnExit;
        /// <summary>开始新游戏的按钮。</summary>
        public Button BtnNewGame;
        /// <summary>打开设置界面的按钮。</summary>
        public Button BtnSetting;
        /// <summary>开始界面菜单按钮的容器。</summary>
        public RectTransform ButtonGroup;
        /// <summary>更新状态对应的红点。</summary>
        public RedPointView UpdateRedPoint;
        /// <summary>显示资源更新状态的文本。</summary>
        public TextMeshProUGUI UpdateStatusText;
        /// <summary>显示当前资源版本的文本。</summary>
        public TextMeshProUGUI VersionText;
        /// <summary>打开角色商店的按钮。</summary>
        public Button BtnShop;
    }
}
