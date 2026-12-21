using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace ET
{
    /// <summary>网络服务支持的传输协议。</summary>
    public enum NetworkProtocol
    {
        /// <summary>TCP 传输。</summary>
        TCP,
        /// <summary>KCP 可靠 UDP 传输。</summary>
        KCP,
        /// <summary>WebSocket 传输。</summary>
        Websocket,
        /// <summary>UDP 数据报传输。</summary>
        UDP,
    }

    public class NetServices: Singleton<NetServices>, ISingletonAwake
    {
        private long idGenerator;
        
        public void Awake()
        {
        }

        // 这个因为是NetClientComponent中使用，不会与Accept冲突
        public uint CreateConnectChannelId()
        {
            return RandomGenerator.RandUInt32();
        }

        // 防止与内网进程号的ChannelId冲突，所以设置为一个大的随机数
        private int acceptIdGenerator = int.MinValue;

        public uint CreateAcceptChannelId()
        {
            return (uint)Interlocked.Add(ref this.acceptIdGenerator, 1);
        }
        
    }
}
