using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>普通敌人死亡的不可变结算快照；奖励系统据此独立决定掉落。</summary>
    public readonly struct SurvivorEnemyDefeatedEvent
    {
        public readonly int EnemyId, BirthHealth, Damage;
        public readonly Vector2 Position;

        public SurvivorEnemyDefeatedEvent(int enemyId,Vector2 position,int birthHealth,int damage)
        {EnemyId=enemyId;Position=position;BirthHealth=birthHealth;Damage=damage;}
    }

    /// <summary>武器系统通过稳定编号读取的不可变敌人战斗快照。</summary>
    internal readonly struct SurvivorEnemySnapshot
    {
        public readonly int Id, Health, MaxHealth, Damage;
        public readonly float Speed, BodyRadius;
        public readonly Vector2 Position;
        public readonly string ConfigId;
        public readonly bool GroundEntryActive, OutsideEntryActive;

        public SurvivorEnemySnapshot(int id,int health,int maxHealth,int damage,float speed,float radius,
            Vector2 position,string configId,bool groundEntryActive,bool outsideEntryActive)
        {
            Id=id;Health=health;MaxHealth=maxHealth;Damage=damage;Speed=speed;BodyRadius=radius;
            Position=position;ConfigId=configId;GroundEntryActive=groundEntryActive;OutsideEntryActive=outsideEntryActive;
        }
    }

    /// <summary>敌人与尸潮的本局权威状态，由 SurvivorEnemySystem 独占修改。</summary>
    public sealed class SurvivorEnemyModel : AbstractModel
    {
        internal readonly Dictionary<int,ArcadeEnemyRuntime> enemies=new();
        internal SurvivorEnemyRoster enemyRoster;
        internal System.Random enemyRandom=new System.Random();
        internal readonly Dictionary<string,EnemyConfigDefinition> enemyConfigs=new();
        internal readonly Dictionary<float,SurvivorNavigation> sizedNavigation=new();
        internal SurvivorNavigation navigation;
        internal SurvivorNavigation pickupNavigation;
        internal readonly Dictionary<string,ArcadeHitPoseSequence> groundHitPoses=new();
        internal readonly System.Random groundRandom=new System.Random();
        internal readonly SurvivorHordeState horde=new SurvivorHordeState();
        internal readonly List<SurvivorActivationRequest> activationRequests=new();
        internal readonly HashSet<int> presentedEnemies=new();
        internal bool hordeInitialized;
        internal float hordeWaveClock;
        internal int nearbySpawnSequence,hordeWaveSide,hordeWarmIndex;
        internal readonly SurvivorEnemySpatialIndex enemySpatial=new SurvivorEnemySpatialIndex(4);
        internal readonly List<int> enemyCandidates=new();
        internal readonly List<int> groundEntryCandidates=new();
        internal float maximumEnemyRadius;
        internal bool spatialFrameReady;
        internal int spatialPopulationCount;
        internal readonly Dictionary<int,SpecialEnemyState> specialEnemies=new();
        internal readonly Dictionary<int,ArcadeProjectileRuntime> hostileProjectiles=new();
        internal readonly List<EnemyBlast> specialBlasts=new();
        internal readonly List<int> specialDeaths=new(),expiredHostileProjectiles=new();

        /// <summary>退出本局时清理敌人和尸潮状态，保留配置与缓冲容量供重开复用。</summary>
        public void Stop()
        {
            enemies.Clear();sizedNavigation.Clear();navigation=null;pickupNavigation=null;
            ResetHorde();specialEnemies.Clear();hostileProjectiles.Clear();specialBlasts.Clear();specialDeaths.Clear();expiredHostileProjectiles.Clear();
        }

        /// <summary>重置尸潮请求、已借出的表现及空间查询缓存。</summary>
        public void ResetHorde()
        {
            horde.Clear();presentedEnemies.Clear();activationRequests.Clear();enemySpatial.Clear();enemyCandidates.Clear();groundEntryCandidates.Clear();
            hordeInitialized=spatialFrameReady=false;hordeWaveClock=0;nearbySpawnSequence=hordeWaveSide=hordeWarmIndex=0;
            maximumEnemyRadius=0;spatialPopulationCount=0;
        }

        /// <summary>仅敌人域使用的特殊攻击状态。</summary>
        internal sealed class SpecialEnemyState
        {
            public Vector2 Facing=Vector2.up,Target;
            public float Remaining,Cooldown;
            public bool Warning;
            /// <summary>本局剩余盾耐久，完整投影不得重置；零表示已破盾。</summary>
            public int ShieldRemaining;
        }

        /// <summary>特殊敌人爆炸只记录视觉寿命，伤害在触发帧已完成。</summary>
        internal sealed class EnemyBlast
        {
            public int Id;
            public Vector2 Position;
            public float Radius,Age;
        }

        protected override void OnInit() { }

    }
}
