using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者武器改装模型，负责保存本局改装、分裂弹和爆炸状态。</summary>
    public sealed class SurvivorWeaponModifierModel : AbstractModel
    {
        internal readonly Dictionary<int,Shot> Shots=new();
        internal readonly List<ArcadeProjectileRuntime> PendingChildren=new();
        internal readonly List<int> BlastCandidates=new();
        internal readonly List<Blast> Blasts=new();
        internal int SplitShotCount;

        internal void Clear(){Shots.Clear();PendingChildren.Clear();BlastCandidates.Clear();Blasts.Clear();SplitShotCount=0;}

        /// <summary>武器射击状态，负责保存分裂数量、伤害和附加效果。</summary>
        internal sealed class Shot
        {
            public bool Child,Triggered;
            public int SplitCount,SplitDamage,BlastDamage;
            public float BlastRadius;
            public readonly List<SurvivorStatusEffectPayload> StatusEffects=new();
        }

        /// <summary>武器爆炸状态，负责保存爆炸位置、范围和经过时间。</summary>
        internal sealed class Blast
        {
            public int Id;
            public Vector2 Position;
            public float Radius,Age;
        }

        protected override void OnInit() { }
    }
}
