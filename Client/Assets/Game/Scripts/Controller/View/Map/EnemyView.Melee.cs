using FirepowerLoop.Arcade;
using UnityEngine;
namespace Game
{
    public sealed partial class EnemyView
    {
        /// <summary>缓存本实例骨架及上一帧叠加，回池显式复位。</summary>
        private readonly ArcadeZombieGrabVisual meleeVisual=new ArcadeZombieGrabVisual();
        /// <summary>攻击动作按当前战斗阶段显示；取消时只在画面上平滑收手。</summary>
        private float meleeDuration,meleeRemaining,meleeRecovery,meleeCancelRemaining,meleeCancelPose;
        /// <summary>已接管的空手抓挠禁止命中后旧Attack触发器重新起手。</summary>
        private bool meleeAuthorityEnabled;
        private const float MeleeCancelSeconds=.2f;

        /// <summary>按当前攻击进度显示动作；首次显示或重新连接时不会补播旧攻击。</summary>
        public void SetMeleeAttack(float duration,float remaining,float recovery,Vector3 facing)
        {
            if(animationDead||herdImpact.Active){ResetMeleeAttack();return;}
            if(!meleeVisual.Bind(transform,animator))return;
            remaining=Mathf.Max(0,remaining);recovery=Mathf.Max(0,recovery);
            if(meleeRemaining>0 && remaining<=0 && recovery<=0)
            {meleeCancelPose=Mathf.Max(0,meleeDuration-meleeRemaining);meleeCancelRemaining=MeleeCancelSeconds;}
            if(remaining>0||recovery>0)
            {
                meleeAuthorityEnabled=true;meleeCancelRemaining=0;
                facing.y=0;if(facing.sqrMagnitude>.0001f)transform.rotation=Quaternion.LookRotation(facing.normalized,transform.up);
                if(animator!=null)animator.ResetTrigger(AttackAnimatorParameter);
            }
            meleeDuration=Mathf.Max(0,duration);meleeRemaining=remaining;meleeRecovery=recovery;
        }
        private void TickMeleeAttack(float seconds)
        {meleeVisual.Restore();meleeCancelRemaining=Mathf.Max(0,meleeCancelRemaining-Mathf.Max(0,seconds));}
        private void ApplyMeleeAttack()
        {
            if(animationDead||herdImpact.Active){meleeVisual.Restore();return;}
            if(meleeRemaining>0)meleeVisual.Apply(Mathf.Max(0,meleeDuration-meleeRemaining));
            else if(meleeRecovery>0)meleeVisual.Apply(meleeDuration+ArcadeMeleeRules.RecoverySeconds-meleeRecovery);
            else if(meleeCancelRemaining>0)meleeVisual.Apply(meleeCancelPose,1-meleeCancelRemaining/MeleeCancelSeconds);
            else meleeVisual.Restore();
        }
        private void ResetMeleeAttack()
        {
            meleeVisual.Clear();meleeDuration=meleeRemaining=meleeRecovery=meleeCancelRemaining=meleeCancelPose=0;
            meleeAuthorityEnabled=false;
        }
    }
}
