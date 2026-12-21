using System;
namespace FirepowerLoop.Arcade
{
    /// <summary>计算空手丧尸的攻击距离和攻击后等待时间。</summary>
    public static class ArcadeMeleeRules
    {
        /// <summary>丧尸抓挠攻击后需要等待的时间，单位为秒。</summary>
        public const float RecoverySeconds = .55f;
        /// <summary>判断敌人编号是否属于街机空手丧尸。</summary>
        public static bool IsZombie(string id) => id != null && id.StartsWith("enemy.arcade.zombie.", StringComparison.Ordinal);
        /// <summary>丧尸使用配置的攻击距离；其他敌人使用碰撞距离。</summary>
        public static float Reach(string id, float configured, float collisionReach) =>
            IsZombie(id) && configured > 0 && !float.IsNaN(configured) && !float.IsInfinity(configured) ? configured : collisionReach;
        /// <summary>计算本帧可用于接近玩家的时间；攻击后的等待阶段不会继续追击。</summary>
        public static float ApproachSeconds(float distance, float reach, float speed, float seconds, float recovery)
            => recovery > 0 || speed <= 0 ? 0 : Math.Max(0, Math.Min(seconds, (distance - reach) / speed));
    }
}
