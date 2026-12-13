using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>公开房间条目，负责显示房间名称和人数。</summary>
    public class OnlineRoomListItemBoxUI : BaseBoxUI
    {
        public Button JoinButton;
        public TextMeshProUGUI MemberCountText;
        public TextMeshProUGUI OwnerText;
        public TextMeshProUGUI RoomCodeText;
    }
}
