using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>玩家实际失去生命后的通知，不覆盖零伤害与无敌拦截。</summary>
    public readonly struct SurvivorPlayerHurtEvent { }

    /// <summary>幸存者玩家模型，负责保存本局生命、位置、朝向和受击保护时间。</summary>
    public sealed class SurvivorPlayerModel : AbstractModel
    {
        /// <summary>玩家当前生命，由 SurvivorPlayerSystem 提交。</summary>
        public int Health { get; internal set; }
        /// <summary>玩家最大生命，由配置和生命强化共同决定。</summary>
        public int MaximumHealth { get; internal set; }
        /// <summary>玩家在本局战场中的权威位置。</summary>
        public Vector2 Position { get; internal set; }
        /// <summary>玩家当前朝向，供角色与武器表现共用。</summary>
        public Vector2 Facing { get; internal set; } = Vector2.up;
        /// <summary>接触或敌方能力命中后剩余的无敌保护时间。</summary>
        public float HurtClock { get; internal set; }

        /// <summary>开始新局时同时重置玩家战斗状态。</summary>
        internal void BeginRun(Vector2 position, int maximumHealth)
        {
            MaximumHealth = Mathf.Max(0, maximumHealth);
            Health = MaximumHealth;
            Position = position;
            Facing = Vector2.up;
            HurtClock = 0;
        }

        /// <summary>只由玩家系统提交位置变化。</summary>
        internal void SetPosition(Vector2 position) => Position = position;

        /// <summary>只由玩家系统提交武器选择后的角色朝向。</summary>
        internal void SetFacing(Vector2 facing) => Facing = facing;

        /// <summary>应用实际伤害并保持生命值下限为零。</summary>
        internal void ApplyDamage(int damage) => Health = Mathf.Max(0, Health - damage);

        /// <summary>应用治疗，并返回本次实际恢复的生命值。</summary>
        internal int ApplyHealing(int amount)
        {
            if (amount <= 0 || Health <= 0 || MaximumHealth <= Health) return 0;
            int restored = Mathf.Min(amount, MaximumHealth - Health);
            Health += restored;
            return restored;
        }

        /// <summary>生命强化按最大生命差额同步增加当前生命。</summary>
        internal void ApplyMaximumHealth(int maximumHealth)
        {
            maximumHealth = Mathf.Max(0, maximumHealth);
            Health = Mathf.Max(0, Health + maximumHealth - MaximumHealth);
            MaximumHealth = maximumHealth;
        }

        /// <summary>玩家无敌时钟只由所属系统推进和设置。</summary>
        internal void AdvanceHurtClock(float deltaTime) => HurtClock -= deltaTime;
        internal void SetHurtClock(float seconds) => HurtClock = seconds;

        protected override void OnInit() { }
    }
}
