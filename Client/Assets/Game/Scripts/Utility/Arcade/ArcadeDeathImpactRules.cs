namespace FirepowerLoop.Arcade
{
    /// <summary>根据击杀来源选择角色倒地时播放的效果。</summary>
    public static class ArcadeDeathImpactRules
    {
        /// <summary>默认效果，也用于无法识别的死亡记录。</summary>
        public const int Default = 0;
        /// <summary>能量爆炸效果。</summary>
        public const int EnergyBlast = 1;
        /// <summary>近距离霰弹击杀效果。</summary>
        public const int CloseShotgun = 2;
        /// <summary>被牛撞飞后的倒地效果。</summary>
        public const int Herd = 3;
        /// <summary>检查效果类型是否与击杀来源匹配；不匹配时使用默认效果。</summary>
        public static int Normalize(bool explosive, int kind) =>
            explosive && kind == EnergyBlast || !explosive && (kind == CloseShotgun || kind == Herd) ? kind : Default;
    }
}
