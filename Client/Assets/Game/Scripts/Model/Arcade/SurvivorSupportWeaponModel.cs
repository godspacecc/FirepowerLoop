using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者支援武器模型，负责保存空袭锁定、落点预警和冷却状态。</summary>
    public sealed class SurvivorSupportWeaponModel : AbstractModel
    {
        internal readonly List<int> Targets=new(),Neighbors=new();
        internal float Retry,Age,CooldownRemaining,CooldownDuration;
        internal int SearchOffset;
        internal Vector2 Impact;
        internal SurvivorWeaponLevelDefinition ArmedMissile;
        internal void Clear(){Targets.Clear();Neighbors.Clear();Retry=Age=CooldownRemaining=CooldownDuration=0;SearchOffset=0;Impact=Vector2.zero;ArmedMissile=null;}
        protected override void OnInit() { }
    }
}
