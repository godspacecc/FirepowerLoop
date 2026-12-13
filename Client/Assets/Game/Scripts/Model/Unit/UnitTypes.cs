using System;

namespace Game
{
    /// <summary>
    /// 标识运行时单位的公共分类，供玩家、敌人、NPC、掉落物和撤离点共用。
    /// </summary>
    public enum UnitType
    {
        /// <summary>玩家角色。</summary>
        Player,
        /// <summary>敌对单位。</summary>
        Enemy,
        /// <summary>不主动攻击玩家的角色。</summary>
        Npc,
        /// <summary>场景中的掉落物。</summary>
        Loot,
        /// <summary>玩家可使用的撤离点。</summary>
        ExtractionPoint,
        /// <summary>子弹或其他飞行攻击。</summary>
        Projectile
    }

    /// <summary>
    /// 标识单位的创建来源，避免把地图摆放、运行时生成和存档恢复混在一起。
    /// </summary>
    public enum UnitSource
    {
        /// <summary>由玩家系统创建。</summary>
        Player,
        /// <summary>由地图摆放并随地图加载。</summary>
        MapPlaced,
        /// <summary>由当前玩法在运行中生成。</summary>
        RuntimeSpawned,
        /// <summary>从已保存的对局数据恢复。</summary>
        SaveRestore
    }

    /// <summary>
    /// 说明单位状态由哪一端负责维护；当前只有本地客户端负责维护这一种模式。
    /// </summary>
    public enum UnitAuthorityMode
    {
        /// <summary>由当前客户端负责维护单位状态。</summary>
        Local
    }

    /// <summary>
    /// 标识 UnitSnapshot 的可观察变化范围。
    /// </summary>
    [Flags]
    public enum UnitChangeMask
    {
        /// <summary>没有可观察变化。</summary>
        None = 0,
        /// <summary>位置发生变化。</summary>
        Position = 1 << 0,
        /// <summary>朝向发生变化。</summary>
        Rotation = 1 << 1,
        /// <summary>单位启用状态发生变化。</summary>
        Active = 1 << 2
    }

    /// <summary>
    /// 标识单位移除原因，用于事件消费者区分显式移除和会话释放。
    /// </summary>
    public enum UnitRemovedReason
    {
        /// <summary>业务流程明确移除了单位。</summary>
        Explicit,
        /// <summary>所属地图实例正在释放。</summary>
        MapInstanceReleased,
        /// <summary>单位缺少可用的场景表现对象。</summary>
        InvalidPresentation
    }
}
