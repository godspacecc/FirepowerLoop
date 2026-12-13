using System;
using System.Threading;
using System.Threading.Tasks;
using ET;
using QFramework;

namespace Game.Network
{
    public interface INetworkRuntime : IUtility
    {
        bool IsInitialized { get; }
        NetworkConnectionState ConnectionState { get; }
        int ConnectionGeneration { get; }
        void Initialize();
        void Update();
        Task ConnectAsync(NetworkEndpoint endpoint, int timeoutMilliseconds, CancellationToken cancellationToken);
        Task<TResponse> CallAsync<TResponse>(IRequest request, int timeoutMilliseconds, CancellationToken cancellationToken)
            where TResponse : class, IResponse;
        IDisposable RegisterPushHandler<TMessage>(Action<TMessage> handler)
            where TMessage : class, IMessage;
        IDisposable RegisterDisconnectedHandler(Action<NetworkDisconnected> handler);
        void Disconnect(NetworkDisconnectReason reason);
        void Dispose();
    }

    /// <summary>当前网络运行组件与服务器的连接状态。</summary>
    public enum NetworkConnectionState
    {
        /// <summary>网络运行组件尚未初始化。</summary>
        Uninitialized,
        /// <summary>已初始化，但当前未连接服务器。</summary>
        Disconnected,
        /// <summary>正在建立服务器连接。</summary>
        Connecting,
        /// <summary>已连接服务器，可以发送请求。</summary>
        Connected,
        /// <summary>网络运行组件已释放，不能继续使用。</summary>
        Disposed
    }

    /// <summary>说明网络连接断开的原因。</summary>
    public enum NetworkDisconnectReason
    {
        /// <summary>由本地流程主动断开。</summary>
        LocalRequest,
        /// <summary>建立连接失败。</summary>
        ConnectFailed,
        /// <summary>连接服务器时等待超时。</summary>
        ConnectTimeout,
        /// <summary>服务器主动关闭连接。</summary>
        RemoteClosed,
        /// <summary>底层传输发生错误。</summary>
        TransportError,
        /// <summary>收到的网络数据格式或协议不正确。</summary>
        ProtocolError,
        /// <summary>心跳检测超时，服务器已不可达。</summary>
        HeartbeatTimeout,
        /// <summary>网络运行组件已释放。</summary>
        Disposed
    }

    internal interface INetworkResponseObserver
    {
        IDisposable RegisterResponseHandler<TResponse>(Action<TResponse> handler)
            where TResponse : class, IResponse;
    }

    public readonly struct NetworkDisconnected
    {
        public NetworkDisconnected(int generation, NetworkDisconnectReason reason, string diagnostic)
        {
            Generation = generation;
            Reason = reason;
            Diagnostic = diagnostic ?? string.Empty;
        }

        public int Generation { get; }
        public NetworkDisconnectReason Reason { get; }
        public string Diagnostic { get; }
    }
}
