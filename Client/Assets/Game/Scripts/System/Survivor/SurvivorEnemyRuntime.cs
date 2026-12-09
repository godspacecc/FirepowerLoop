using System;
using System.Collections.Generic;
using FirepowerLoop.Arcade;
using UnityEngine;

namespace Game
{
    /// <summary>敌人与尸潮的本局状态所有者；由唯一战斗系统在原阶段推进。</summary>
    internal sealed class SurvivorEnemyRuntime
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
        internal readonly Dictionary<int,ElementStatus> elementStatuses=new();
        internal readonly List<int> elementStatusIds=new();
        internal readonly Dictionary<int,EnchantState> enchantments=new();

        private Action<float> tickEnemies;

        /// <summary>敌人推进算法仍由战斗编排器提供，绑定一次后每帧无委托分配。</summary>
        public void BindTick(Action<float> tick)=>tickEnemies=tick;

        /// <summary>在战斗帧既有的敌人阶段调用一次。</summary>
        public void Tick(float deltaTime)=>tickEnemies?.Invoke(deltaTime);

        /// <summary>清理可变战斗状态，保留已准备的敌池配置以支持开局事务。</summary>
        public void Stop()
        {
            enemies.Clear();sizedNavigation.Clear();navigation=null;pickupNavigation=null;
            ResetHorde();specialEnemies.Clear();hostileProjectiles.Clear();specialBlasts.Clear();specialDeaths.Clear();expiredHostileProjectiles.Clear();
            elementStatuses.Clear();elementStatusIds.Clear();enchantments.Clear();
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

        /// <summary>敌人身上的元素持续状态。</summary>
        internal sealed class ElementStatus
        {
            /// <summary>燃烧剩余秒数、每秒伤害及尚未满一点的小数伤害。</summary>
            public double BurnRemaining,BurnDamagePerSecond,BurnFraction;
            /// <summary>冰霜剩余秒数与减速比例，不覆盖敌人基础速度。</summary>
            public float FrostRemaining,SlowFraction;
        }

        /// <summary>每个出生实体的基础值与专用附魔，仅本局有效。</summary>
        internal sealed class EnchantState
        {
            public int BaseHealth,HealthStacks,SpeedStacks,Shield;
            public float BaseSpeed;
            public double PulseElapsed;
        }
    }
}
