using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>资源更新提示组件，负责显示更新公告和确认操作。</summary>
    public class ResourceUpdateMessageUI : BaseUI
    {
        public TextMeshProUGUI TitleText;
        public TextMeshProUGUI ContentText;
        public Button BtnRestart;
        public Button BtnLater;
    }
}
