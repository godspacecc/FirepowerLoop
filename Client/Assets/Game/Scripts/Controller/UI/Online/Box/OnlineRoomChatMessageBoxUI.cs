using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>房间聊天消息条目，负责显示一条聊天消息。</summary>
    public class OnlineRoomChatMessageBoxUI : BaseBoxUI
    {
        public Image Background;
        public TextMeshProUGUI ContentText;
        public TextMeshProUGUI SenderText;
        public TextMeshProUGUI TimeText;
    }
}
