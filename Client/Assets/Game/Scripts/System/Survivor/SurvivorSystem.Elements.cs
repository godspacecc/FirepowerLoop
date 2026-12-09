using ModifierShot=Game.SurvivorWeaponRuntime.ModifierShot;
namespace Game
{
    public sealed partial class SurvivorSystem
    {
        /// <summary>直接命中应用发射时冻结的配置效果；分裂子弹仍不继承状态。</summary>
        private void ApplyElementHit(ArcadeEnemyRuntime enemy,ModifierShot shot)
        {
            if(!enemies.ContainsKey(enemy.Id)||shot.Child||shot.StatusEffects.Count==0)return;
            TrackStatusTarget(enemy);
            foreach(var payload in shot.StatusEffects)
                if(StatusEffectOwner.Apply(enemy.Id,payload,enemy.MaxHealth,enemy.Speed))ProjectStatusEffects(enemy);
        }
        /// <summary>周期状态在原战斗帧阶段推进，伤害通过唯一死亡事务提交。</summary>
        private void AdvanceStatusEffects(float dt){EnsureStatusEffectConfiguration();StatusEffectOwner.Tick(dt,this);}
        /// <summary>只缩短本帧行走距离，跨越冰冻到期点时精确分段。</summary>
        private float ElementMovementSeconds(ArcadeEnemyRuntime enemy,float dt)
            {EnsureStatusEffectConfiguration();return StatusEffectOwner.MovementSeconds(enemy.Id,dt,SlimeMovementFraction(enemy));}
        /// <summary>退出或重开清除状态，不能残留到下一局相同编号的敌人。</summary>
        private void ClearElements(){StatusEffectOwner.EndRun();}
    }
}
