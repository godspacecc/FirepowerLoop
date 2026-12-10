namespace Game
{
    public sealed partial class SurvivorSystem
    {
        /// <summary>周期状态在原战斗帧阶段推进，伤害通过唯一死亡事务提交。</summary>
        private void AdvanceStatusEffects(float dt){EnsureStatusEffectConfiguration();StatusEffectOwner.Tick(dt,EnemySystem);}
    }
}
