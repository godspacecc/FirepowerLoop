namespace Game
{
    /// <summary>集中保存幸存者玩法和战斗资源使用的固定编号。</summary>
    internal static class CombatConfigIds
    {
        /// <summary>战斗支援装备对应的配置编号。</summary>
        internal const string SupportSlotId = "support";
        /// <summary>没有单独弹体外观的枪械使用的基础子弹外观编号。</summary>
        internal const string ProjectileConfigId = "projectile.bullet.basic";
        /// <summary>显示地面物资时使用的通用拾取物编号。</summary>
        internal const string DropPresentationLootConfigId = "loot.arcade.drop";
    }
}
