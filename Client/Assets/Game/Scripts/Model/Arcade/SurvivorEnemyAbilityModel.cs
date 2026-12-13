using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者敌人能力模型，负责保存特殊敌人的护盾、预警、敌弹和爆炸状态。</summary>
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

        /// <summary>敌人能力状态，负责保存敌人的朝向、攻击计时和护盾。</summary>
        internal sealed class EnemyState
        {
            public Vector2 Facing=Vector2.up,Target;
            public float Remaining,Cooldown;
            public bool Warning;
            public int ShieldRemaining;
        }
        /// <summary>敌人爆炸状态，负责保存爆炸位置、范围和经过时间。</summary>
        internal sealed class Blast
        {
            public int Id;
            public Vector2 Position;
            public float Radius,Age;
        }

        protected override void OnInit() { }
    }
}
