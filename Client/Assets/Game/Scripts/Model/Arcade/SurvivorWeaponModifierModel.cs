using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>步枪改装独立保存发射快照、分裂弹队列和爆炸表现状态。</summary>
    public sealed class SurvivorWeaponModifierModel : AbstractModel
    {
        internal readonly Dictionary<int,Shot> Shots=new();
        internal readonly List<ArcadeProjectileRuntime> PendingChildren=new();
        internal readonly List<int> BlastCandidates=new();
        internal readonly List<Blast> Blasts=new();
        internal int SplitShotCount;

        internal void Clear(){Shots.Clear();PendingChildren.Clear();BlastCandidates.Clear();Blasts.Clear();SplitShotCount=0;}

        internal sealed class Shot
        {
            public bool Child,Triggered;
            public int SplitCount,SplitDamage,BlastDamage;
            public float BlastRadius;
            public readonly List<SurvivorStatusEffectPayload> StatusEffects=new();
        }

        internal sealed class Blast
        {
            public int Id;
            public Vector2 Position;
            public float Radius,Age;
        }

        protected override void OnInit() { }
    }
}
