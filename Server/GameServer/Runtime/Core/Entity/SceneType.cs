using System;

namespace ET
{
	/// <summary>服务和事件所属的场景标记，可组合多个类型。</summary>
	[Flags]
	public enum SceneType: long
	{
		/// <summary>没有指定场景类型。</summary>
		None = 0,
		/// <summary>进程的主场景；每个进程一个，启动流程从这里开始。</summary>
		Main = 1,
		/// <summary>负责服务器进程之间的消息通信。</summary>
		NetInner = 1 << 2,
		/// <summary>管理服务器注册和登录入口。</summary>
		Realm = 1 << 3,
		/// <summary>处理客户端网关连接。</summary>
		Gate = 1 << 4,
		/// <summary>处理 HTTP 请求。</summary>
		Http = 1 << 5,
		/// <summary>管理跨进程的实体位置查询。</summary>
		Location = 1 << 6,
		/// <summary>运行游戏地图逻辑。</summary>
		Map = 1 << 7,
		/// <summary>负责转发服务之间的网络流量。</summary>
		Router = 1 << 8,
		/// <summary>管理网络路由节点。</summary>
		RouterManager = 1 << 9,
		/// <summary>运行自动化测试机器人。</summary>
		Robot = 1 << 10,
		/// <summary>运行性能测试客户端。</summary>
		BenchmarkClient = 1 << 11,
		/// <summary>运行性能测试服务端。</summary>
		BenchmarkServer = 1 << 12,
		/// <summary>处理玩家匹配。</summary>
		Match = 1 << 14,
		/// <summary>运行一场游戏房间。</summary>
		Room = 1 << 15,
		/// <summary>运行锁步模式客户端逻辑。</summary>
		LockStepClient = 1 << 16,
		/// <summary>运行锁步模式服务端逻辑。</summary>
		LockStepServer = 1 << 17,
		/// <summary>管理锁步房间的根场景。</summary>
		RoomRoot = 1 << 18,
		/// <summary>监控同一物理机上的服务进程。</summary>
		Watcher = 1 << 19,
		/// <summary>为外部玩家连接提供游戏网关。</summary>
		GameGate = 1 << 20,
		/// <summary>处理账号注册和登录。</summary>
		Account = 1 << 21,
		/// <summary>保存在线玩家的服务端状态。</summary>
		Player = 1 << 22,
		/// <summary>运行在线功能测试。</summary>
		OnlineTest = 1 << 23,
		/// <summary>查找当前可加入的在线房间。</summary>
		RoomDirectory = 1 << 24,
		/// <summary>运行街机联机房间。</summary>
		OnlineRoom = 1 << 25,
		/// <summary>处理房间聊天消息。</summary>
		Chat = 1 << 26,

		/// <summary>客户端演示程序使用的场景。</summary>
		Demo = 1 << 30,
		/// <summary>当前客户端场景。</summary>
		Current = 1L << 31,
		/// <summary>客户端锁步玩法场景。</summary>
		LockStep = 1L << 32,
		/// <summary>锁步玩法的客户端显示场景。</summary>
		LockStepView = 1L << 33,
		/// <summary>演示程序的客户端显示场景。</summary>
		DemoView = 1L << 34,
		/// <summary>客户端网络连接场景。</summary>
		NetClient = 1L << 35,

		/// <summary>包含所有场景类型的标记。</summary>
		All = long.MaxValue,
	}

	public static class SceneTypeHelper
	{
		public static bool HasSameFlag(this SceneType a, SceneType b)
		{
			if (((ulong) a & (ulong) b) == 0)
			{
				return false;
			}
			return true;
		}
	}
}
