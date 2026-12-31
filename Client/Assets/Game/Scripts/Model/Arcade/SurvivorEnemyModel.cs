using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>普通敌人被击败时发出的奖励结算数据。</summary>
    public readonly struct SurvivorEnemyDefeatedEvent
    {
        public readonly int EnemyId, BirthHealth, Damage;
        public readonly Vector2 Position;

        /// <summary>敌种配置编号，供据点防守查询掉落规则。</summary>
        public readonly string ConfigId;
        /// <summary>敌人死亡时携带的可掉落武器，空手时为空。</summary>
        public readonly string CarriedWeaponId;

        public SurvivorEnemyDefeatedEvent(int enemyId, Vector2 position, int birthHealth, int damage,
            string configId = null, string carriedWeaponId = null)
        {
            EnemyId = enemyId;
            Position = position;
            BirthHealth = birthHealth;
            Damage = damage;
            ConfigId = configId;
            CarriedWeaponId = carriedWeaponId;
        }
    }

    /// <summary>供武器系统查询的敌人战斗状态副本。</summary>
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

    /// <summary>幸存者敌人模型，负责保存敌人和尸潮的本局状态。</summary>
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

        /// <summary>退出本局时清除敌人和尸潮状态，保留已加载配置供下局复用。</summary>
        public void Stop()
        {
            enemies.Clear();sizedNavigation.Clear();navigation=null;pickupNavigation=null;
            presentedEnemies.Clear();enemySpatial.Clear();enemyCandidates.Clear();
            spatialFrameReady=false;spatialPopulationCount=0;maximumEnemyRadius=0;
        }

        protected override void OnInit() { }

    }
}
