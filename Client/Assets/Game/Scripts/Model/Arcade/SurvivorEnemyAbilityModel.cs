using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>特殊敌人独立保存原生盾、攻击预警、敌弹和爆炸表现。</summary>
    public sealed class SurvivorEnemyAbilityModel : AbstractModel
    {
        internal readonly Dictionary<int,EnemyState> Enemies=new();
        internal readonly Dictionary<int,ArcadeProjectileRuntime> Projectiles=new();
        internal readonly List<Blast> Blasts=new();
        internal readonly List<int> Deaths=new(),ExpiredProjectiles=new();
        internal EnemyState For(int id,int shield)
        {
            if(!Enemies.TryGetValue(id,out var state))Enemies.Add(id,state=new EnemyState{ShieldRemaining=shield});
            return state;
        }
        internal void Clear(){Enemies.Clear();Projectiles.Clear();Blasts.Clear();Deaths.Clear();ExpiredProjectiles.Clear();}

        internal sealed class EnemyState
        {
            public Vector2 Facing=Vector2.up,Target;
            public float Remaining,Cooldown;
            public bool Warning;
            public int ShieldRemaining;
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
