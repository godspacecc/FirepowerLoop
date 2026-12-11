using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>无人机独立持有跟随位置、朝向和攻击冷却。</summary>
    public sealed class SurvivorDroneModel : AbstractModel
    {
        internal Vector2 Position,Facing=Vector2.up;
        internal float FireClock;
        internal readonly List<int> Candidates=new();
        internal readonly List<int> FlameCandidates=new(),FlameTargets=new();
        internal SurvivorUpgradeDefinition FlameUpgrade;
        internal float FlameElapsed,FlameFraction;
        internal bool FlameEmitting;

        internal void Clear(){Position=Vector2.zero;Facing=Vector2.up;FireClock=FlameElapsed=FlameFraction=0;FlameEmitting=false;FlameUpgrade=null;Candidates.Clear();FlameCandidates.Clear();FlameTargets.Clear();}
        protected override void OnInit() { }
    }
}
