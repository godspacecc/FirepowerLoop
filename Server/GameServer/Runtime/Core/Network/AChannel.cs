using System;
using System.IO;
using System.Net;

namespace ET
{
    /// <summary>说明网络通道是主动连接还是接收连接。</summary>
    public enum ChannelType
    {
        /// <summary>本服务主动连接远端。</summary>
        Connect,
        /// <summary>本服务接受远端连接。</summary>
        Accept,
    }

    public struct Packet
    {
        public const int MinPacketSize = 2;
        public const int OpcodeLength = 2;
        public const int ActorIdIndex = 0;
        public const int ActorIdLength = 16;

        public ushort Opcode;
        public long ActorId;
        public MemoryStream MemoryStream;
    }

    public abstract class AChannel: IDisposable
    {
        public long Id;
		
        public ChannelType ChannelType { get; protected set; }

        public int Error { get; set; }
		
        private IPEndPoint remoteAddress;

        public IPEndPoint RemoteAddress
        {
            get
            {
                return this.remoteAddress;
            }
            set
            {
                this.remoteAddress = value;
            }
        }

        public bool IsDisposed
        {
            get
            {
                return this.Id == 0;	
            }
        }

        public abstract void Dispose();
    }
}
