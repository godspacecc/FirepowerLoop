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
        internal readonly HashSet<int> presentedEnemies=new();
        internal readonly SurvivorEnemySpatialIndex enemySpatial=new SurvivorEnemySpatialIndex(4);
        internal readonly List<int> enemyCandidates=new();
        internal float maximumEnemyRadius;
        internal bool spatialFrameReady;
        internal int spatialPopulationCount;

        /// <summary>退出本局时清理敌人和尸潮状态，保留配置与缓冲容量供重开复用。</summary>
        public void Stop()
        {
            enemies.Clear();sizedNavigation.Clear();navigation=null;pickupNavigation=null;
            presentedEnemies.Clear();enemySpatial.Clear();enemyCandidates.Clear();
            spatialFrameReady=false;spatialPopulationCount=0;maximumEnemyRadius=0;
        }

        protected override void OnInit() { }

    }
}
