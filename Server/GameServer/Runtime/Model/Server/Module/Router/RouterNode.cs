using System.Net;

namespace ET.Server
{
    /// <summary>说明路由节点当前传输的是同步数据还是普通消息。</summary>
    public enum RouterStatus
    {
        /// <summary>正在同步节点状态或路由数据。</summary>
        Sync,
        /// <summary>正在转发服务消息。</summary>
        Msg,
    }

    [ChildOf(typeof(RouterComponent))]
    public class RouterNode: Entity, IDestroy, IAwake
    {
        public string InnerAddress;
        public IPEndPoint InnerIpEndPoint;
        public IPEndPoint OuterIpEndPoint;
        public IPEndPoint SyncIpEndPoint;
        public IKcpTransport KcpTransport;

        public uint OuterConn
        {
            get
            {
                return (uint)this.Id;
            }
        }
        public uint InnerConn;
        public uint ConnectId;
        public long LastRecvOuterTime;
        public long LastRecvInnerTime;

        public int RouterSyncCount;
        public int SyncCount;

#region 限制外网消息数量，一秒最多50个包

        public long LastCheckTime;
        public int LimitCountPerSecond;

#endregion

        public RouterStatus Status;
    }
}
