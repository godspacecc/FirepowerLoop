using FirepowerLoop.Arcade;
using ModifierShot=Game.SurvivorWeaponModel.ModifierShot;

namespace Game
{
    public sealed partial class SurvivorWeaponSystem
    {
        /// <summary>命中时提交发射快照中的状态效果；分裂弹仍不继承直接命中效果。</summary>
        private void ApplyElementHit(int targetId,ModifierShot shot)
        {
            if(shot.Child||shot.StatusEffects.Count==0)return;
            foreach(var payload in shot.StatusEffects)EnemyOwner.ApplyEffectPayload(targetId,payload);
        }
    }
}
