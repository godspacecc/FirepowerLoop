using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>加载界面组件，负责显示加载提示和进度。</summary>
    public class LoadingUI : BaseUI
    {
        public Button BtnBack;
        public GameObject ErrorRoot;
        public TextMeshProUGUI ErrorText;
        public TextMeshProUGUI MessageText;
        public TextMeshProUGUI PercentText;
        public Slider ProgressSlider;
        public GameObject BaseArtwork;
        public GameObject MapArtwork;
        public GameObject BaseTitle;
        public GameObject MapTitle;
        public GameObject MapRoot;
        public GameObject DownloadRoot;
        public TextMeshProUGUI DownloadPercentText;
        public TextMeshProUGUI DownloadMessageText;
        public Slider DownloadSlider;
        public Button BtnDownloadClose;
        public Button BtnCopyLog;
        public TextMeshProUGUI CopyStatusText;
        public Button BtnRetry;
        public ArcadeLoadingArtwork LoadingArtwork;
    }
}
