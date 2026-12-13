using System.Collections.Generic;
using QFramework;

namespace Game
{
    /// <summary>房间成员当前的连接状态。</summary>
    public enum OnlineRoomMemberConnectionState
    {
        /// <summary>成员当前在线。</summary>
        Online = 1,
        /// <summary>成员暂时断线，仍处于允许恢复的宽限期内。</summary>
        DisconnectedGrace = 2
    }

    /// <summary>说明联机房间将用于哪种活动。</summary>
    public enum OnlineRoomPurpose
    {
        /// <summary>普通联机房间。</summary>
        General = 0,
        /// <summary>街机联机对局房间。</summary>
        Arcade = 1
    }

    /// <summary>说明其他玩家能否在公开列表中找到房间。</summary>
    public enum OnlineRoomVisibility
    {
        /// <summary>可在公开房间列表中浏览。</summary>
        Public = 0,
        /// <summary>不显示在公开房间列表中。</summary>
        Private = 1
    }

    /// <summary>当前正在执行的房间操作。</summary>
    public enum OnlineRoomOperationState
    {
        /// <summary>当前没有房间操作。</summary>
        Idle,
        /// <summary>正在创建房间。</summary>
        Creating,
        /// <summary>正在匹配可加入的房间。</summary>
        Matching,
        /// <summary>正在加入房间。</summary>
        Joining,
        /// <summary>正在退出房间。</summary>
        Leaving,
        /// <summary>正在恢复断线前的房间状态。</summary>
        Restoring
    }

    /// <summary>房间操作返回的结果类别。</summary>
    public enum OnlineRoomResultCode
    {
        /// <summary>尚未产生操作结果。</summary>
        None,
        /// <summary>操作成功。</summary>
        Success,
        /// <summary>客户端提交的数据无效。</summary>
        ClientInputInvalid,
        /// <summary>房间码格式无效。</summary>
        RoomCodeInvalid,
        /// <summary>找不到指定房间。</summary>
        RoomNotFound,
        /// <summary>房间成员已满。</summary>
        RoomFull,
        /// <summary>玩家已经在一个房间中。</summary>
        AlreadyInRoom,
        /// <summary>玩家当前不在房间中。</summary>
        NotInRoom,
        /// <summary>当前状态不允许执行该操作。</summary>
        OperationInvalid,
        /// <summary>请求过于频繁。</summary>
        RateLimited,
        /// <summary>房间正在关闭，不能加入或继续操作。</summary>
        RoomClosing,
        /// <summary>成员仍处于断线恢复宽限期。</summary>
        MembershipPending,
        /// <summary>房间服务暂时不可用。</summary>
        ServiceUnavailable,
        /// <summary>玩家尚未登录。</summary>
        NotLoggedIn,
        /// <summary>与服务器的连接已断开。</summary>
        Disconnected,
        /// <summary>等待服务器响应超时。</summary>
        Timeout,
        /// <summary>另一个房间操作正在进行。</summary>
        OperationInProgress,
        /// <summary>房间用途与本次请求不一致。</summary>
        PurposeMismatch,
        /// <summary>客户端与房间版本不兼容。</summary>
        VersionMismatch,
        /// <summary>发生未分类的房间操作错误。</summary>
        UnknownFailure
    }

    /// <summary>公开房间列表当前的加载状态。</summary>
    public enum OnlinePublicRoomListState
    {
        /// <summary>没有正在加载列表。</summary>
        Idle,
        /// <summary>正在刷新列表。</summary>
        Refreshing,
        /// <summary>正在加载下一页。</summary>
        LoadingMore
    }

    /// <summary>最近一次公开房间列表请求的类型。</summary>
    public enum OnlinePublicRoomListOperation
    {
        /// <summary>尚未发起列表请求。</summary>
        None,
        /// <summary>从第一页重新获取公开房间。</summary>
        Refresh,
        /// <summary>继续获取下一页公开房间。</summary>
        LoadMore
    }

    public readonly struct OnlinePublicRoomItem
    {
        public OnlinePublicRoomItem(string roomCode, string ownerDisplayName, int memberCount, int capacity)
        {
            RoomCode = roomCode ?? string.Empty;
            OwnerDisplayName = ownerDisplayName ?? string.Empty;
            MemberCount = memberCount;
            Capacity = capacity;
        }

        public string RoomCode { get; }
        public string OwnerDisplayName { get; }
        public int MemberCount { get; }
        public int Capacity { get; }
    }

    /// <summary>公开房间列表快照，负责保存房间列表和加载状态。</summary>
    public sealed class OnlinePublicRoomListSnapshot
    {
        public OnlinePublicRoomListSnapshot(
            IReadOnlyList<OnlinePublicRoomItem> items,
            long nextCursorRoomId,
            bool hasMore,
            OnlinePublicRoomListState state,
            OnlinePublicRoomListOperation lastOperation,
            OnlineRoomResultCode lastResultCode)
        {
            Items = CopyItems(items);
            NextCursorRoomId = nextCursorRoomId;
            HasMore = hasMore;
            State = state;
            LastOperation = lastOperation;
            LastResultCode = lastResultCode;
        }

        public IReadOnlyList<OnlinePublicRoomItem> Items { get; }
        public long NextCursorRoomId { get; }
        public bool HasMore { get; }
        public OnlinePublicRoomListState State { get; }
        public OnlinePublicRoomListOperation LastOperation { get; }
        public OnlineRoomResultCode LastResultCode { get; }

        public static OnlinePublicRoomListSnapshot Empty()
        {
            return new OnlinePublicRoomListSnapshot(
                System.Array.Empty<OnlinePublicRoomItem>(), 0, false,
                OnlinePublicRoomListState.Idle, OnlinePublicRoomListOperation.None, OnlineRoomResultCode.None);
        }

        private static IReadOnlyList<OnlinePublicRoomItem> CopyItems(IReadOnlyList<OnlinePublicRoomItem> items)
        {
            if (items == null || items.Count == 0)
            {
                return System.Array.Empty<OnlinePublicRoomItem>();
            }

            var copy = new OnlinePublicRoomItem[items.Count];
            for (int i = 0; i < items.Count; i++)
            {
                copy[i] = items[i];
            }

            return System.Array.AsReadOnly(copy);
        }
    }

    public readonly struct OnlinePublicRoomListResult
    {
        public OnlinePublicRoomListResult(OnlineRoomResultCode code, OnlinePublicRoomListSnapshot snapshot)
        {
            Code = code;
            Snapshot = snapshot;
        }

        public OnlineRoomResultCode Code { get; }
        public OnlinePublicRoomListSnapshot Snapshot { get; }
        public bool Success => Code == OnlineRoomResultCode.Success;
    }

    public readonly struct OnlinePublicRoomListChangedEvent
    {
        public OnlinePublicRoomListChangedEvent(OnlinePublicRoomListSnapshot snapshot)
        {
            Snapshot = snapshot;
        }

        public OnlinePublicRoomListSnapshot Snapshot { get; }
    }

    public readonly struct OnlineRoomMemberSnapshot
    {
        public OnlineRoomMemberSnapshot(long playerId, string displayName, bool isOwner, OnlineRoomMemberConnectionState connectionState, long joinSequence)
        {
            PlayerId = playerId;
            DisplayName = displayName ?? string.Empty;
            IsOwner = isOwner;
            ConnectionState = connectionState;
            JoinSequence = joinSequence;
        }

        public long PlayerId { get; }
        public string DisplayName { get; }
        public bool IsOwner { get; }
        public OnlineRoomMemberConnectionState ConnectionState { get; }
        public long JoinSequence { get; }
    }

    /// <summary>房间状态快照，负责保存房间信息、成员和操作状态。</summary>
    public sealed class OnlineRoomSnapshot
    {
        public OnlineRoomSnapshot(
            bool hasRoom,
            long roomId,
            string roomCode,
            long ownerPlayerId,
            long membershipRevision,
            IReadOnlyList<OnlineRoomMemberSnapshot> members,
            bool connectionLost,
            OnlineRoomOperationState operationState,
            OnlineRoomResultCode lastResultCode,
            OnlineRoomPurpose purpose = OnlineRoomPurpose.General,
            OnlineRoomVisibility visibility = OnlineRoomVisibility.Public,
            int capacity = 4,
            bool membershipLocked = false,
            string clientVersion = "",
            string arcadeConfigFingerprint = "")
        {
            HasRoom = hasRoom;
            RoomId = roomId;
            RoomCode = roomCode ?? string.Empty;
            OwnerPlayerId = ownerPlayerId;
            MembershipRevision = membershipRevision;
            Members = CopyMembers(members);
            ConnectionLost = connectionLost;
            OperationState = operationState;
            LastResultCode = lastResultCode;
            Purpose = purpose;
            Visibility = visibility;
            Capacity = capacity;
            MembershipLocked = membershipLocked;
            ClientVersion = clientVersion ?? string.Empty;
            ArcadeConfigFingerprint = arcadeConfigFingerprint ?? string.Empty;
        }

        public bool HasRoom { get; }
        public long RoomId { get; }
        public string RoomCode { get; }
        public long OwnerPlayerId { get; }
        public long MembershipRevision { get; }
        public IReadOnlyList<OnlineRoomMemberSnapshot> Members { get; }
        public bool ConnectionLost { get; }
        public OnlineRoomOperationState OperationState { get; }
        public OnlineRoomResultCode LastResultCode { get; }
        public OnlineRoomPurpose Purpose { get; }
        public OnlineRoomVisibility Visibility { get; }
        public int Capacity { get; }
        public bool MembershipLocked { get; }
        public string ClientVersion { get; }
        public string ArcadeConfigFingerprint { get; }

        public static OnlineRoomSnapshot Empty(OnlineRoomResultCode result = OnlineRoomResultCode.None)
        {
            return new OnlineRoomSnapshot(false, 0, string.Empty, 0, 0,
                System.Array.Empty<OnlineRoomMemberSnapshot>(), false, OnlineRoomOperationState.Idle, result,
                capacity: 0);
        }

        public OnlineRoomSnapshot WithOperation(OnlineRoomOperationState operation, OnlineRoomResultCode result)
        {
            return new OnlineRoomSnapshot(HasRoom, RoomId, RoomCode, OwnerPlayerId, MembershipRevision, Members,
                ConnectionLost, operation, result, Purpose, Visibility, Capacity, MembershipLocked, ClientVersion,
                ArcadeConfigFingerprint);
        }

        public OnlineRoomSnapshot WithConnectionLost(bool lost)
        {
            return new OnlineRoomSnapshot(HasRoom, RoomId, RoomCode, OwnerPlayerId, MembershipRevision, Members,
                lost, OperationState, LastResultCode, Purpose, Visibility, Capacity, MembershipLocked, ClientVersion,
                ArcadeConfigFingerprint);
        }

        private static IReadOnlyList<OnlineRoomMemberSnapshot> CopyMembers(
            IReadOnlyList<OnlineRoomMemberSnapshot> members)
        {
            if (members == null || members.Count == 0)
            {
                return System.Array.Empty<OnlineRoomMemberSnapshot>();
            }

            var copy = new OnlineRoomMemberSnapshot[members.Count];
            for (var i = 0; i < members.Count; i++)
            {
                copy[i] = members[i];
            }

            return System.Array.AsReadOnly(copy);
        }
    }

    public readonly struct OnlineRoomOperationResult
    {
        public OnlineRoomOperationResult(OnlineRoomResultCode code, OnlineRoomSnapshot snapshot)
        {
            Code = code;
            Snapshot = snapshot;
        }

        public OnlineRoomResultCode Code { get; }
        public OnlineRoomSnapshot Snapshot { get; }
        public bool Success => Code == OnlineRoomResultCode.Success;
    }

    public readonly struct OnlineRoomChangedEvent
    {
        public OnlineRoomChangedEvent(OnlineRoomSnapshot snapshot)
        {
            Snapshot = snapshot;
        }

        public OnlineRoomSnapshot Snapshot { get; }
    }

    /// <summary>房间模型，负责保存当前房间和公开房间列表状态。</summary>
    public sealed class OnlineRoomModel : AbstractModel
    {
        public BindableProperty<OnlineRoomSnapshot> Snapshot { get; } =
            new BindableProperty<OnlineRoomSnapshot>(OnlineRoomSnapshot.Empty());
        public BindableProperty<OnlinePublicRoomListSnapshot> PublicRooms { get; } =
            new BindableProperty<OnlinePublicRoomListSnapshot>(OnlinePublicRoomListSnapshot.Empty());

        protected override void OnInit()
        {
        }

        public void Publish(OnlineRoomSnapshot snapshot)
        {
            Snapshot.Value = snapshot;
            this.SendEvent(new OnlineRoomChangedEvent(snapshot));
        }

        // 同一不可变快照先进入 Model 再发事件，订阅者在事件处理中读取到的状态始终一致。
        public void PublishPublicRooms(OnlinePublicRoomListSnapshot snapshot)
        {
            PublicRooms.Value = snapshot;
            this.SendEvent(new OnlinePublicRoomListChangedEvent(snapshot));
        }
    }
}
