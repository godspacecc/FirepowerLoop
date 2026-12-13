using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>资源下载提示组件，负责显示当前下载进度。</summary>
    public class ResourceDownloadHudUI : BaseUI
    {
        public Button BtnDetails;
        public Image ProgressRing;
        public TextMeshProUGUI PercentText;
    }
}
