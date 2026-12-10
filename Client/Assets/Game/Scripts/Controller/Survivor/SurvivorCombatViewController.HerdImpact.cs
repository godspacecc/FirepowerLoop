using FirepowerLoop.Arcade;
using UnityEngine;
namespace Game
{
    public sealed partial class SurvivorCombatViewController
    {
        public void SetHerdActivityPaused(bool paused)
        { PauseHerdFeedback(paused);enemyPresentation?.SetHerdActivityPaused(paused); }
        /// <summary>只把当前地图的权威碰撞姿态投影到本地玩家，不改变位置或禁用规则。</summary>
        public void SetPlayerHerdImpact(ArcadeHerdImpactState state)
        {
            var direction=new Vector3(state.DirectionX,0,state.DirectionZ);if(mapRoot!=null)direction=mapRoot.TransformDirection(direction);
            playerMotor?.SetHerdImpact(state,direction);
        }
        public void SetEnemyHerdImpact(int id,ArcadeHerdImpactState state)
        {
            ObserveEnemyHerdImpact(id,state);
            var direction=new Vector3(state.DirectionX,0,state.DirectionZ);if(mapRoot!=null)direction=mapRoot.TransformDirection(direction);
            enemyPresentation?.SetHerdImpact(id,state,direction);
        }
    }
}
