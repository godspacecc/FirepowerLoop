namespace ET
{
    /// <summary>区分在线服务中的玩家、怪物和普通非玩家角色。</summary>
    public enum UnitType: byte
    {
        /// <summary>玩家控制的角色。</summary>
        Player = 1,
        /// <summary>由游戏系统控制的敌对角色。</summary>
        Monster = 2,
        /// <summary>不属于玩家或敌人的其他角色。</summary>
        NPC = 3,
    }
}
