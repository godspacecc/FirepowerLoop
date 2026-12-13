using System.Collections.Generic;

namespace ET.Server
{
    /// <summary>房间成员当前的连接状态。</summary>
    public enum OnlineRoomMemberConnectionState
    {
        /// <summary>成员当前在线。</summary>
        Online = 1,
        /// <summary>成员暂时断线，仍可在宽限期内恢复。</summary>
        DisconnectedGrace = 2,
    }

    /// <summary>房间用途由服务端创建时锁定；普通联机与街机联机不能混用同一房间。</summary>
    public enum OnlineRoomPurpose
    {
        /// <summary>普通联机房间。</summary>
        General = 0,
        /// <summary>街机联机对局房间。</summary>
        Arcade = 1,
    }

    /// <summary>说明其他玩家能否在公开列表中找到房间。</summary>
    public enum OnlineRoomVisibility
    {
        /// <summary>可在公开房间列表中浏览。</summary>
        Public = 0,
        /// <summary>不显示在公开房间列表中。</summary>
        Private = 1,
    }

    [EnableClass]
    public sealed class OnlineRoomMember
    {
        public long PlayerId;
        public string DisplayName;
        public OnlineRoomMemberConnectionState ConnectionState;
        public long SessionEpoch;
        public long JoinSequence;
    }

    [EnableClass]
    public sealed class OnlineRoomCloseRecord
    {
        public long RoomId;
        public long TombstoneUntil;
    }

    [EnableClass]
    public sealed class OnlineRoomRateBucket
    {
        public long WindowStart;
        public int Count;
    }

    [ComponentOf(typeof(Scene))]
    public class OnlineRoomDirectoryComponent: Entity, IAwake
    {
        public readonly Dictionary<string, long> ActiveRooms = new();
        public readonly HashSet<string> ReservedCodes = new();
        public readonly Dictionary<string, OnlineRoomCloseRecord> Tombstones = new();
        /// <summary>按客户端版本和街机配置指纹隔离的单人等待房；房间被领取或关闭后立即移除。</summary>
        public readonly Dictionary<string, long> ArcadeMatchRooms = new();
        /// <summary>等待房反向索引，用于房间关闭时幂等清理匹配入口。</summary>
        public readonly Dictionary<long, string> ArcadeMatchKeysByRoomId = new();
        public readonly Dictionary<long, OnlineRoomRateBucket> PlayerJoinAttempts = new();
        public readonly Dictionary<string, OnlineRoomRateBucket> SourceJoinAttempts = new();
    }

    [ComponentOf(typeof(Scene))]
    public class OnlineRoomManagerComponent: Entity, IAwake
    {
        public readonly Dictionary<long, EntityRef<OnlineRoomActor>> Rooms = new();
        public int FailedCloseCount;
        public int FailedLeaveCount;
        public int FailedConnectionSyncCount;
        public int FailedGetCurrentCount;
    }

    [ChildOf(typeof(OnlineRoomManagerComponent))]
    public class OnlineRoomActor: Entity, IAwake, IDestroy
    {
        public long RoomId;
        public string RoomCode;
        public long OwnerPlayerId;
        public long MembershipRevision;
        public long NextJoinSequence;
        public OnlineRoomPurpose Purpose;
        public OnlineRoomVisibility Visibility;
        public int Capacity;
        public bool MembershipLocked;
        public string ClientVersion;
        public string ArcadeConfigFingerprint;
        public bool Closing;
        public bool CloseRetryPending;
        public long ChatConfirmedRevision;
        public long ChatSyncGeneration;
        public bool ChatSyncRetryPending;
        public readonly Dictionary<long, OnlineRoomMember> Members = new();
    }
}
