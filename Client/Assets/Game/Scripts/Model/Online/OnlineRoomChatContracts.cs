using System;
using System.Collections.Generic;
using QFramework;

namespace Game
{
    /// <summary>房间聊天记录的加载状态。</summary>
    public enum OnlineRoomChatHistoryState
    {
        /// <summary>尚未加载聊天记录。</summary>
        None,
        /// <summary>正在读取聊天记录。</summary>
        Loading,
        /// <summary>聊天记录已加载。</summary>
        Ready,
        /// <summary>读取聊天记录失败。</summary>
        Failed
    }

    /// <summary>当前房间聊天消息的发送状态。</summary>
    public enum OnlineRoomChatSendState
    {
        /// <summary>当前没有正在发送的消息。</summary>
        Idle,
        /// <summary>正在向服务器发送消息。</summary>
        Sending
    }

    /// <summary>房间聊天操作返回的结果类别。</summary>
    public enum OnlineRoomChatResultCode
    {
        /// <summary>尚未产生发送结果。</summary>
        None,
        /// <summary>消息已成功发送。</summary>
        Success,
        /// <summary>消息内容或其他客户端输入无效。</summary>
        ClientInputInvalid,
        /// <summary>玩家尚未登录。</summary>
        NotLoggedIn,
        /// <summary>玩家当前不在房间中。</summary>
        NotInRoom,
        /// <summary>成员仍处于断线恢复宽限期。</summary>
        MembershipPending,
        /// <summary>发送请求过于频繁。</summary>
        RateLimited,
        /// <summary>当前聊天操作与另一个操作冲突。</summary>
        OperationConflict,
        /// <summary>聊天服务暂时不可用。</summary>
        ServiceUnavailable,
        /// <summary>与服务器的连接已断开。</summary>
        Disconnected,
        /// <summary>等待服务器响应超时。</summary>
        Timeout,
        /// <summary>另一个聊天请求正在进行。</summary>
        OperationInProgress,
        /// <summary>发生未分类的聊天错误。</summary>
        UnknownFailure
    }

    public readonly struct OnlineRoomChatMessageSnapshot
    {
        public OnlineRoomChatMessageSnapshot(
            string chatMessageId,
            long chatSequence,
            long senderPlayerId,
            string senderDisplayName,
            long serverTime,
            string content)
        {
            ChatMessageId = chatMessageId ?? string.Empty;
            ChatSequence = chatSequence;
            SenderPlayerId = senderPlayerId;
            SenderDisplayName = senderDisplayName ?? string.Empty;
            ServerTime = serverTime;
            Content = content ?? string.Empty;
        }

        public string ChatMessageId { get; }
        public long ChatSequence { get; }
        public long SenderPlayerId { get; }
        public string SenderDisplayName { get; }
        public long ServerTime { get; }
        public string Content { get; }
    }

    /// <summary>房间聊天快照，负责保存聊天记录和消息发送状态。</summary>
    public sealed class OnlineRoomChatSnapshot
    {
        public OnlineRoomChatSnapshot(
            long roomId,
            IReadOnlyList<OnlineRoomChatMessageSnapshot> messages,
            long maxConfirmedSequence,
            OnlineRoomChatHistoryState historyState,
            OnlineRoomChatSendState sendState,
            OnlineRoomChatResultCode lastResultCode,
            bool connectionLost,
            string pendingContent)
        {
            RoomId = roomId;
            Messages = CopyMessages(messages);
            MaxConfirmedSequence = maxConfirmedSequence;
            HistoryState = historyState;
            SendState = sendState;
            LastResultCode = lastResultCode;
            ConnectionLost = connectionLost;
            PendingContent = pendingContent ?? string.Empty;
        }

        public long RoomId { get; }
        public IReadOnlyList<OnlineRoomChatMessageSnapshot> Messages { get; }
        public long MaxConfirmedSequence { get; }
        public OnlineRoomChatHistoryState HistoryState { get; }
        public OnlineRoomChatSendState SendState { get; }
        public OnlineRoomChatResultCode LastResultCode { get; }
        public bool ConnectionLost { get; }
        public string PendingContent { get; }

        public static OnlineRoomChatSnapshot Empty(OnlineRoomChatResultCode result = OnlineRoomChatResultCode.None)
        {
            return new OnlineRoomChatSnapshot(0, Array.Empty<OnlineRoomChatMessageSnapshot>(), 0,
                OnlineRoomChatHistoryState.None, OnlineRoomChatSendState.Idle, result, false, string.Empty);
        }

        private static IReadOnlyList<OnlineRoomChatMessageSnapshot> CopyMessages(
            IReadOnlyList<OnlineRoomChatMessageSnapshot> messages)
        {
            if (messages == null || messages.Count == 0)
            {
                return Array.Empty<OnlineRoomChatMessageSnapshot>();
            }

            var copy = new OnlineRoomChatMessageSnapshot[messages.Count];
            for (var i = 0; i < messages.Count; i++)
            {
                copy[i] = messages[i];
            }

            return Array.AsReadOnly(copy);
        }
    }

    public readonly struct OnlineRoomChatSendResult
    {
        public OnlineRoomChatSendResult(OnlineRoomChatResultCode code, OnlineRoomChatSnapshot snapshot, bool shouldClearInput)
        {
            Code = code;
            Snapshot = snapshot;
            ShouldClearInput = shouldClearInput;
        }

        public OnlineRoomChatResultCode Code { get; }
        public OnlineRoomChatSnapshot Snapshot { get; }
        public bool ShouldClearInput { get; }
        public bool Success => Code == OnlineRoomChatResultCode.Success;
    }

    public readonly struct OnlineRoomChatChangedEvent
    {
        public OnlineRoomChatChangedEvent(OnlineRoomChatSnapshot snapshot)
        {
            Snapshot = snapshot;
        }

        public OnlineRoomChatSnapshot Snapshot { get; }
    }

    /// <summary>房间聊天模型，负责保存聊天状态并通知界面变化。</summary>
    public sealed class OnlineRoomChatModel : AbstractModel
    {
        public BindableProperty<OnlineRoomChatSnapshot> Snapshot { get; } =
            new BindableProperty<OnlineRoomChatSnapshot>(OnlineRoomChatSnapshot.Empty());

        protected override void OnInit()
        {
        }

        public void Publish(OnlineRoomChatSnapshot snapshot)
        {
            Snapshot.Value = snapshot;
            this.SendEvent(new OnlineRoomChatChangedEvent(snapshot));
        }
    }
}
