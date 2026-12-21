using System;

namespace FirepowerLoop.Arcade
{
    /// <summary>计算击杀掉落概率；客户端和服务端采用同一规则，只看敌人属性和配置，不看关卡编号或外观。</summary>
    public static class ArcadeEnemyDropRules
    {
        /// <summary>先将敌人生命和攻击强度相乘再开平方；用双精度中间值避免大数溢出。</summary>
        public static float Chance(float baseChance, int maximumHealth, int damage,
            float healthUnit, float damageUnit, float maximumChance)
        {
            if (!Finite(baseChance) || baseChance < 0 || baseChance > 1 ||
                !Finite(healthUnit) || healthUnit <= 0 || !Finite(damageUnit) || damageUnit <= 0 ||
                !Finite(maximumChance) || maximumChance < baseChance || maximumChance > 1)
                throw new ArgumentException("敌人强度掉率参数无效");
            if (maximumHealth <= 0 || damage < 0) return 0;
            double strength = Math.Sqrt((double)maximumHealth / healthUnit * Math.Max(1, damage) / damageUnit);
            return (float)Math.Min(maximumChance, baseChance * strength);
        }

        /// <summary>兼容 Unity 与服务端的浮点有限值判断。</summary>
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
