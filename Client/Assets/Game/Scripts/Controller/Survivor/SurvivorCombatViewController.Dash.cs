using UnityEngine;

namespace Game
{
    public sealed partial class SurvivorCombatViewController
    {
        /// <summary>当前地图独占的本地幸存者冲刺表现。</summary>
        private SurvivorDashPresentation dashPresentation;
        public void SetPlayerDash(Vector2 position,Vector2 direction,float remaining,bool visible) =>
            dashPresentation?.Set(position,direction,remaining,visible);
        private void BindDashVisual(Transform template)
        {ClearDashVisuals();dashPresentation=new SurvivorDashPresentation(root.transform,template);}
        private void ClearDashVisuals(){dashPresentation?.Dispose();dashPresentation=null;}
    }
}
