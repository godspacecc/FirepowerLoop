using FirepowerLoop.Arcade;
using UnityEngine;
namespace Game
{
    public sealed partial class EnemyView
    {
        private readonly ArcadeHerdImpactVisual herdVisual=new ArcadeHerdImpactVisual();
        private ArcadeHerdImpactState herdImpact;private Vector3 herdDirection;
        /// <summary>更新存活敌人的牛撞姿势；死亡后的姿势由尸体效果处理。</summary>
        public void SetHerdImpact(ArcadeHerdImpactState state,Vector3 direction)
        {herdImpact=state;herdDirection=direction;herdVisual.SetAnimation(animator,state.Active&&!animationDead);if(!state.Active)herdVisual.Restore();}
        private void ApplyHerdImpact(){if(!animationDead)herdVisual.Apply(animator!=null?animator.transform:null,herdImpact,herdDirection);}
        private void ResetHerdImpact(){herdVisual.SetAnimation(null,false);herdVisual.Restore();herdImpact=default;}
    }
}
