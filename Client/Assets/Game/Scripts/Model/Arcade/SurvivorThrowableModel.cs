using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者投掷物模型，负责保存投掷物冷却、飞行和区域状态。</summary>
    public sealed class SurvivorThrowableModel : AbstractModel
    {
        internal readonly Dictionary<string,WeaponState> Weapons=new();
        internal WeaponState For(string kind)
        {
            if(!Weapons.TryGetValue(kind,out var state))Weapons.Add(kind,state=new WeaponState());
            return state;
        }
        internal float CooldownRemaining(string kind)=>Weapons.TryGetValue(kind,out var state)?state.CooldownRemaining:0;
        internal float CooldownDuration(string kind)=>Weapons.TryGetValue(kind,out var state)?state.CooldownDuration:0;
        internal void Clear(){foreach(var state in Weapons.Values)state.Clear();Weapons.Clear();}

        /// <summary>投掷武器状态，负责保存冷却、飞行物和区域效果。</summary>
        internal sealed class WeaponState
        {
            public readonly List<Flight> Flights=new();
            public readonly List<Zone> Zones=new();
            public readonly List<int> Candidates=new();
            public float CooldownRemaining,CooldownDuration;
            public void Clear(){Flights.Clear();Zones.Clear();Candidates.Clear();CooldownRemaining=CooldownDuration=0;}
        }

        /// <summary>投掷物飞行状态，负责保存起点、目标位置和飞行进度。</summary>
        internal sealed class Flight
        {
            public int Id;
            public Vector2 Origin,Target;
            public float Age;
            public SurvivorWeaponLevelDefinition Level;
        }

        /// <summary>投掷物区域状态，负责保存区域位置、持续时间和效果数据。</summary>
        internal sealed class Zone
        {
            public int Id;
            public Vector2 Position;
            public float Age,SlowFraction,Settled;
            public SurvivorWeaponLevelDefinition Level;
            public readonly Dictionary<int,float> DamageFractions=new();
        }

        protected override void OnInit() { }
    }
}
