using System;
using FirepowerLoop.Arcade;
namespace Game
{
    /// <summary>完整只读附魔快照；原生盾另由原盾端口投影，不得混用。</summary>
    public readonly struct SurvivorEnchantSnapshot
    {
        public readonly int HealthStacks,SpeedStacks,ShieldRemaining,BaseMaxHealth;
        public readonly float BaseSpeed;
        public SurvivorEnchantSnapshot(int health,int speed,int shield,int baseHealth,float baseSpeed)
        {HealthStacks=health;SpeedStacks=speed;ShieldRemaining=shield;BaseMaxHealth=baseHealth;BaseSpeed=baseSpeed;}
    }
    public sealed partial class SurvivorSystem
    {
        /// <summary>对外仅投影状态系统的只读战斗结果。</summary>
        public bool TryGetEnchantSnapshot(int id,out SurvivorEnchantSnapshot snapshot)
        {
            snapshot=default;
            if(!enemies.ContainsKey(id)||!StatusEffectOwner.TryGetSnapshot(id,out var state))return false;
            snapshot=new SurvivorEnchantSnapshot(state.HealthStacks,state.SpeedStacks,state.ShieldRemaining,state.BaseMaxHealth,state.BaseSpeed);return true;
        }

        /// <summary>由独立状态应用表识别光环源，并沿用敌池的范围与脉冲频率。</summary>
        private void AdvanceEnchantments(float dt)
        {
            if(missionMode||dt<=0||float.IsNaN(dt)||float.IsInfinity(dt))return;
            foreach(var source in enemies.Values)
            {
                var shape=Shape(source.ConfigId);
                if(source.Health<=0||source.GroundEntry.Active||shape==null||shape.SpecialKind!="StatusAura")continue;
                var application=config.FindEffectApplication("EnemyAura",shape.Id,"AuraPulse");if(application==null)continue;
                TrackStatusTarget(source);
                int pulses=StatusEffectOwner.AdvanceAuraPulse(source.Id,dt,shape.EnchantIntervalSeconds);if(pulses<=0)continue;
                int pulseCap=application.Effect.StackPolicy=="CappedPool"
                    ?(int)Math.Min(int.MaxValue,Math.Ceiling(application.Effect.ValueCap/application.MagnitudeAtLevel(1)))
                    :application.Effect.MaxStacks;
                int grants=(int)Math.Min(pulseCap,pulses);
                foreach(var target in enemies.Values)
                {
                    if(target.Id==source.Id||target.Health<=0||target.GroundEntry.Active||
                        (target.Position-source.Position).sqrMagnitude>(double)shape.EnchantRadius*shape.EnchantRadius)continue;
                    GrantEnchantment(target,application,grants);
                }
                view.PlaySurvivorEnchantPulse(source.Id,application.DisplayKind,source.Position,shape.EnchantRadius);
            }
        }

        /// <summary>状态系统计算可复用增益；战斗系统只把结果写回敌人战斗字段。</summary>
        private void GrantEnchantment(ArcadeEnemyRuntime enemy,SurvivorEffectApplicationDefinition application,int grants)
        {
            if(grants<=0)return;
            TrackStatusTarget(enemy);
            var payload=new SurvivorStatusEffectPayload(application.Effect.Id,application.DurationAtLevel(1),application.MagnitudeAtLevel(1),grants);
            if(StatusEffectOwner.Apply(enemy.Id,payload,enemy.MaxHealth,enemy.Speed))ProjectStatusEffects(enemy);
        }

        /// <summary>读取投影后快照，保持原生盾与状态盾各自独立。</summary>
        private bool AbsorbEnchantShield(ArcadeEnemyRuntime enemy,int damage)
        {
            EnsureStatusEffectConfiguration();
            if(!StatusEffectOwner.TryAbsorbShield(enemy.Id,damage,out _))return false;
            ProjectStatusEffects(enemy);return true;
        }

        /// <summary>金币仍使用出生强度；状态从实体出生时保留此值。</summary>
        private int EnchantBirthHealth(ArcadeEnemyRuntime enemy)
        {EnsureStatusEffectConfiguration();return StatusEffectOwner.BirthHealth(enemy.Id,enemy.MaxHealth);}

        /// <summary>同步生命上限、移速及现有状态表现；不把增益规则放进表现层。</summary>
        private void ProjectStatusEffects(ArcadeEnemyRuntime enemy)
        {
            if(!StatusEffectOwner.TryGetSnapshot(enemy.Id,out var state))return;
            if(state.MaxHealth!=enemy.MaxHealth)
            {
                int delta=Math.Max(0,state.MaxHealth-enemy.MaxHealth);enemy.MaxHealth=state.MaxHealth;
                enemy.Health=(int)Math.Min(state.MaxHealth,(long)enemy.Health+delta);
            }
            enemy.Speed=state.Speed;
            view.SetSurvivorEnemyEnchantment(enemy.Id,new SurvivorEnchantSnapshot(state.HealthStacks,state.SpeedStacks,state.ShieldRemaining,state.BaseMaxHealth,state.BaseSpeed));
        }

        /// <summary>兼容既有敌人恢复入口，重放当前状态但不额外授予效果。</summary>
        private void ProjectEnchantment(ArcadeEnemyRuntime enemy)=>ProjectStatusEffects(enemy);
    }
}
