using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>按武器类型隔离投掷物冷却、飞行与区域状态。</summary>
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

        internal sealed class WeaponState
        {
            public readonly List<Flight> Flights=new();
            public readonly List<Zone> Zones=new();
            public readonly List<int> Candidates=new();
            public float CooldownRemaining,CooldownDuration;
            public void Clear(){Flights.Clear();Zones.Clear();Candidates.Clear();CooldownRemaining=CooldownDuration=0;}
        }

        internal sealed class Flight
        {
            public int Id;
            public Vector2 Origin,Target;
            public float Age;
            public SurvivorWeaponLevelDefinition Level;
        }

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
