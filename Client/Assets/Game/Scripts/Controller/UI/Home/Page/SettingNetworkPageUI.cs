using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>网络设置页面，负责承载服务器地址和发送器设置项。</summary>
    public class SettingNetworkPageUI : BaseUI
    {
        public TMP_InputField GameServerInput;
        public Button GameServerApplyButton;
        public Button GameServerResetButton;
        public TextMeshProUGUI GameServerFeedback;
        public TMP_InputField ResourceServerInput;
        public Button ResourceServerApplyButton;
        public Button ResourceServerResetButton;
        public TextMeshProUGUI ResourceServerFeedback;
        public TextMeshProUGUI DiagnosticNotice;
        public TextMeshProUGUI DiagnosticPending;
        public Button DiagnosticClearButton;
        public Button DiagnosticUploadButton;
        public TextMeshProUGUI DiagnosticStatus;
        public TextMeshProUGUI DiagnosticClearButtonText;
    }
}
