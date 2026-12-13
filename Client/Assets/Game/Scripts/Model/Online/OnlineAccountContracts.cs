using QFramework;

namespace Game
{
    /// <summary>当前账号与服务器的连接状态。</summary>
    public enum OnlineConnectionState
    {
        /// <summary>未连接服务器。</summary>
        Disconnected,
        /// <summary>正在连接服务器。</summary>
        Connecting,
        /// <summary>已连接服务器，但尚未登录账号。</summary>
        AnonymousConnected,
        /// <summary>已登录账号并建立有效会话。</summary>
        Authenticated
    }

    /// <summary>当前正在执行的账号操作。</summary>
    public enum OnlineOperationState
    {
        /// <summary>当前没有账号操作。</summary>
        Idle,
        /// <summary>正在创建账号。</summary>
        Registering,
        /// <summary>正在登录账号。</summary>
        LoggingIn,
        /// <summary>正在退出账号。</summary>
        LoggingOut
    }

    /// <summary>在线账号操作的结果类别。</summary>
    public enum OnlineAccountResultCode
    {
        /// <summary>没有结果或提示。</summary>
        None,
        /// <summary>操作成功。</summary>
        Success,
        /// <summary>账号创建成功。</summary>
        AccountCreated,
        /// <summary>用户名格式无效。</summary>
        InvalidUserName,
        /// <summary>密码格式无效。</summary>
        InvalidPassword,
        /// <summary>服务器地址或端口设置无效。</summary>
        InvalidNetworkConfig,
        /// <summary>连接服务器失败。</summary>
        ConnectFailed,
        /// <summary>连接服务器超时。</summary>
        ConnectTimeout,
        /// <summary>服务器请求超时。</summary>
        RequestTimeout,
        /// <summary>用户名已被使用。</summary>
        UserNameExists,
        /// <summary>账号或密码错误。</summary>
        AccountOrPasswordWrong,
        /// <summary>密码错误。</summary>
        PasswordWrong,
        /// <summary>当前没有登录。</summary>
        NotLoggedIn,
        /// <summary>当前账号会话已被替换。</summary>
        SessionReplaced,
        /// <summary>账号服务暂时不可用。</summary>
        ServiceUnavailable,
        /// <summary>账号会话发生冲突。</summary>
        SessionConflict,
        /// <summary>注册成功，但自动登录失败。</summary>
        RegisterSuccessLoginFailed,
        /// <summary>与服务器的连接已断开。</summary>
        Disconnected,
        /// <summary>保存账号偏好失败。</summary>
        PreferenceSaveFailed,
        /// <summary>另一个账号操作正在进行。</summary>
        OperationInProgress,
        /// <summary>发生未知错误。</summary>
        UnknownFailure,
        /// <summary>请求过于频繁。</summary>
        RateLimited,
        /// <summary>账号已锁定。</summary>
        AccountLocked,
        /// <summary>账号已停用。</summary>
        AccountDisabled,
        /// <summary>账号已封禁。</summary>
        AccountBanned
    }

    public readonly struct OnlineAccountSnapshot
    {
        public OnlineAccountSnapshot(
            OnlineConnectionState connectionState,
            OnlineOperationState operationState,
            OnlineAccountResultCode lastResultCode,
            string userName,
            long accountId,
            long playerId,
            long sessionEpoch,
            bool isPlayerActorReused,
            string lastUserName,
            bool isNewAccount = false)
        {
            ConnectionState = connectionState;
            OperationState = operationState;
            LastResultCode = lastResultCode;
            UserName = userName ?? string.Empty;
            AccountId = accountId;
            PlayerId = playerId;
            SessionEpoch = sessionEpoch;
            IsPlayerActorReused = isPlayerActorReused;
            LastUserName = lastUserName ?? string.Empty;
            IsNewAccount = isNewAccount;
        }

        public OnlineConnectionState ConnectionState { get; }
        public OnlineOperationState OperationState { get; }
        public OnlineAccountResultCode LastResultCode { get; }
        public string UserName { get; }
        public long AccountId { get; }
        public long PlayerId { get; }
        public long SessionEpoch { get; }
        public bool IsPlayerActorReused { get; }
        public string LastUserName { get; }
        public bool IsNewAccount { get; }
        public bool IsAuthenticated => ConnectionState == OnlineConnectionState.Authenticated;

        public static OnlineAccountSnapshot Empty(string lastUserName = "")
        {
            return new OnlineAccountSnapshot(OnlineConnectionState.Disconnected, OnlineOperationState.Idle, OnlineAccountResultCode.None, string.Empty, 0, 0, 0, false, lastUserName);
        }
    }

    public readonly struct OnlineAccountOperationResult
    {
        public OnlineAccountOperationResult(OnlineAccountResultCode code, OnlineAccountSnapshot snapshot)
        {
            Code = code;
            Snapshot = snapshot;
        }

        public OnlineAccountResultCode Code { get; }
        public OnlineAccountSnapshot Snapshot { get; }
        public bool Success => Code == OnlineAccountResultCode.Success || Code == OnlineAccountResultCode.AccountCreated || Code == OnlineAccountResultCode.PreferenceSaveFailed;
    }

    public readonly struct OnlineAccountChangedEvent
    {
        public OnlineAccountChangedEvent(OnlineAccountSnapshot snapshot)
        {
            Snapshot = snapshot;
        }

        public OnlineAccountSnapshot Snapshot { get; }
    }

    /// <summary>需要向玩家显示的在线账号提示。</summary>
    public readonly struct OnlineAccountAttentionEvent
    {
        /// <summary>创建在线账号提示。</summary>
        /// <param name="code">提示对应的账号操作结果。</param>
        public OnlineAccountAttentionEvent(OnlineAccountResultCode code)
        {
            Code = code;
        }

        /// <summary>提示对应的账号操作结果。</summary>
        public OnlineAccountResultCode Code { get; }
    }

    /// <summary>在线账号模型，负责保存当前账号状态并通知界面变化。</summary>
    public sealed class OnlineAccountModel : AbstractModel
    {
        public BindableProperty<OnlineAccountSnapshot> Snapshot { get; } =
            new BindableProperty<OnlineAccountSnapshot>(OnlineAccountSnapshot.Empty());

        protected override void OnInit()
        {
        }

        public void Publish(OnlineAccountSnapshot snapshot)
        {
            Snapshot.Value = snapshot;
            this.SendEvent(new OnlineAccountChangedEvent(snapshot));
        }
    }
}
