using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>房间成员条目，负责显示成员名称和连接状态。</summary>
    public class OnlineRoomMemberBoxUI : BaseBoxUI
    {
        public TextMeshProUGUI ConnectionText;
        public TextMeshProUGUI DisplayNameText;
        public TextMeshProUGUI OwnerText;
        public TextMeshProUGUI PlayerIdText;
        public RawImage CharacterImage;
    }
}
