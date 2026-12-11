using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>武器计时、弹丸和区域效果集合，由 SurvivorWeaponSystem 独占修改。</summary>
    public sealed class SurvivorWeaponModel : AbstractModel
    {
        internal readonly Dictionary<int,ArcadeProjectileRuntime> bullets=new();
        internal readonly List<int> expiredBullets=new();
        internal readonly List<int> targetCandidates=new(),segmentCandidates=new();
        internal readonly List<(int Id,float Fraction)> segmentHits=new();
        /// <summary>本局独占武器槽集合，由武器系统唯一创建和修改。</summary>
        internal SurvivorLoadout Loadout;
        internal float fireClock;
        internal int fireSequence,rifleFacingTarget;

        /// <summary>退出本局时清除武器实体与计时，保留容器容量供重开复用。</summary>
        public void Stop()
        {
            bullets.Clear();expiredBullets.Clear();targetCandidates.Clear();segmentCandidates.Clear();segmentHits.Clear();fireClock=0;fireSequence=rifleFacingTarget=0;Loadout=null;
        }

        protected override void OnInit() { }
    }
}
