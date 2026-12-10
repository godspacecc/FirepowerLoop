using System;
using System.Collections.Generic;
using System.Linq;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者敌人、尸潮、导航与敌方攻击的唯一规则所有者。</summary>
    public sealed partial class SurvivorEnemySystem : AbstractSystem, ISurvivorStatusEffectDamageSink
    {
        private const float ModifierBlastSeconds=.4f;
        private SurvivorConfiguration config;
        private ArcadeConfigCatalogDefinition catalog;
        private ArcadeRoundLayoutParameters layout;
        private ArcadeObstacleDefinition[] obstacles;
        private ISurvivorCombatViewPort view;
        private Action<int, Vector2> damagePlayer;
        private Action<string> reportBattleFailure;
        private Func<int,Vector2,float> queryAreaSlowFraction;

        private SurvivorModel Model=>this.GetModel<SurvivorModel>();
        private SurvivorEnemyModel State=>this.GetModel<SurvivorEnemyModel>();
        private SurvivorStatusEffectSystem StatusEffectOwner=>this.GetSystem<SurvivorStatusEffectSystem>();
        private float HalfWidth=>catalog.EarlyStages.FirstOrDefault(x=>x.ArenaConfigNumber==layout.ArenaConfigNumber)?.HalfWidth??catalog.Rule.ArenaHalfWidth;
        private float HalfHeight=>catalog.EarlyStages.FirstOrDefault(x=>x.ArenaConfigNumber==layout.ArenaConfigNumber)?.HalfHeight??catalog.Rule.ArenaHalfHeight;

        private Dictionary<int,ArcadeEnemyRuntime> enemies=>State.enemies;
        private SurvivorEnemyRoster enemyRoster {get=>State.enemyRoster;set=>State.enemyRoster=value;}
        private System.Random enemyRandom {get=>State.enemyRandom;set=>State.enemyRandom=value;}
        private Dictionary<string,EnemyConfigDefinition> enemyConfigs=>State.enemyConfigs;
        private Dictionary<float,SurvivorNavigation> sizedNavigation=>State.sizedNavigation;
        private SurvivorNavigation navigation {get=>State.navigation;set=>State.navigation=value;}
        private SurvivorNavigation pickupNavigation {get=>State.pickupNavigation;set=>State.pickupNavigation=value;}
        private Dictionary<string,ArcadeHitPoseSequence> groundHitPoses=>State.groundHitPoses;
        private System.Random groundRandom=>State.groundRandom;
        private SurvivorHordeState horde=>State.horde;
        private List<SurvivorActivationRequest> activationRequests=>State.activationRequests;
        private HashSet<int> presentedEnemies=>State.presentedEnemies;
        private bool hordeInitialized {get=>State.hordeInitialized;set=>State.hordeInitialized=value;}
        private float hordeWaveClock {get=>State.hordeWaveClock;set=>State.hordeWaveClock=value;}
        private int nearbySpawnSequence {get=>State.nearbySpawnSequence;set=>State.nearbySpawnSequence=value;}
        private int hordeWaveSide {get=>State.hordeWaveSide;set=>State.hordeWaveSide=value;}
        private int hordeWarmIndex {get=>State.hordeWarmIndex;set=>State.hordeWarmIndex=value;}
        private SurvivorEnemySpatialIndex enemySpatial=>State.enemySpatial;
        private List<int> enemyCandidates=>State.enemyCandidates;
        private List<int> groundEntryCandidates=>State.groundEntryCandidates;
        private float maximumEnemyRadius {get=>State.maximumEnemyRadius;set=>State.maximumEnemyRadius=value;}
        private bool spatialFrameReady {get=>State.spatialFrameReady;set=>State.spatialFrameReady=value;}
        private int spatialPopulationCount {get=>State.spatialPopulationCount;set=>State.spatialPopulationCount=value;}
        private Dictionary<int,SurvivorEnemyModel.SpecialEnemyState> specialEnemies=>State.specialEnemies;
        private Dictionary<int,ArcadeProjectileRuntime> hostileProjectiles=>State.hostileProjectiles;
        private List<SurvivorEnemyModel.EnemyBlast> specialBlasts=>State.specialBlasts;
        private List<int> specialDeaths=>State.specialDeaths;
        private List<int> expiredHostileProjectiles=>State.expiredHostileProjectiles;

        private Vector2 player {get=>Model.PlayerPosition;set=>Model.PlayerPosition=value;}
        private Vector2 facing {get=>Model.PlayerFacing;set=>Model.PlayerFacing=value;}
        private float hurtClock {get=>Model.HurtClock;set=>Model.HurtClock=value;}
        internal int NearbySpawnSequence {get=>nearbySpawnSequence;set=>nearbySpawnSequence=value;}

        protected override void OnInit() { }
        protected override void OnDeinit()=>Stop();

        /// <summary>把不可恢复的表现准备错误交给战斗编排层暂停输入并发布界面状态。</summary>
        private void ReportBattleFailure(string error)
        {
            Model.Paused=true;
            reportBattleFailure?.Invoke(error);
        }

        /// <summary>兼容独立测试入口；正式开局会在编排层先完成同一配置。</summary>
        private void EnsureStatusEffectConfiguration()
        {
            if(config!=null&&!StatusEffectOwner.IsConfigured)StatusEffectOwner.Configure(config);
        }

        /// <summary>弹丸结算后使敌人空间索引在下一次查询前重建。</summary>
        internal void InvalidateSpatialFrame()=>spatialFrameReady=false;

        /// <summary>绑定开局校验通过的配置与表现端口；敌人池在地图进入前完整校验。</summary>
        public bool Configure(SurvivorConfiguration survivor,ArcadeConfigCatalogDefinition arcade,
            ArcadeRoundLayoutParameters round,ArcadeObstacleDefinition[] arenaObstacles,
            ISurvivorCombatViewPort combatView,Action<int,Vector2> playerDamageSink,
            Func<int,Vector2,float> areaSlowFractionQuery,Action<string> battleFailureSink,out string error)
        {
            config=survivor??throw new ArgumentNullException(nameof(survivor));
            catalog=arcade??throw new ArgumentNullException(nameof(arcade));
            layout=round??throw new ArgumentNullException(nameof(round));
            obstacles=arenaObstacles??Array.Empty<ArcadeObstacleDefinition>();
            view=combatView??throw new ArgumentNullException(nameof(combatView));
            damagePlayer=playerDamageSink??throw new ArgumentNullException(nameof(playerDamageSink));
            queryAreaSlowFraction=areaSlowFractionQuery??throw new ArgumentNullException(nameof(areaSlowFractionQuery));
            reportBattleFailure=battleFailureSink??throw new ArgumentNullException(nameof(battleFailureSink));
            if(!PrepareEnemyRoster(out error))return false;
            PrepareSizedNavigation();
            return true;
        }

        /// <summary>新局建立基础导航与拾取可达场；目标位置由共享幸存者 Model 提供。</summary>
        public void BeginRun(Vector2 start)
        {
            State.Stop();
            player=start;
            navigation=new SurvivorNavigation(HalfWidth,HalfHeight,catalog.Rule.EnemyContactRadius,obstacles);
            navigation.SetTarget(start);
            PrepareSizedNavigation();
            pickupNavigation=new SurvivorNavigation(HalfWidth,HalfHeight,catalog.Rule.PlayerRadius,obstacles);
            pickupNavigation.SetTarget(start);
        }

        /// <summary>在敌人阶段统一更新导航目标，保持不同体型只重算一次。</summary>
        public void UpdateNavigationTargets()
        {
            navigation?.SetTarget(player);
            pickupNavigation?.SetTarget(player);
            foreach(var field in sizedNavigation.Values)field.SetTarget(player);
        }

        /// <summary>选择并创建普通敌人；安全地面尚不可用时保留当前无生成结果。</summary>
        public bool TrySpawnEnemy(out string error)
        {
            error=null;
            if(enemyRoster==null&&!PrepareEnemyRoster(out error))return false;
            var choice=enemyRoster.Select(Model.State.ElapsedSeconds,(float)Math.Min(enemyRandom.NextDouble(),.99999994));
            var selected=enemyConfigs[choice.EnemyId];
            float radius=catalog.Rule.EnemyContactRadius*choice.BodyRadiusMultiplier;
            if(!TryGroundSpawn(radius,out var groundEntry))return true;
            var position=SurvivorGroundEntryRules.Position(groundEntry);
            double minutes=Model.State.ElapsedSeconds/60;
            int health=(int)Math.Min(int.MaxValue,Math.Round(selected.MaxHP*choice.HealthMultiplier*(1+minutes*config.EnemyHealthGrowthPerMinute),MidpointRounding.AwayFromZero));
            var enemy=new ArcadeEnemyRuntime
            {
                Id=Model.NextEntityId(),ConfigId=choice.EnemyId,AttackKind=selected.AttackKind,Position=position,
                GroundEntry=groundEntry,Health=health,MaxHealth=health,
                Damage=(int)Math.Min(int.MaxValue,selected.AttackDamage*choice.DamageMultiplier*(1+minutes*config.EnemyDamageGrowthPerMinute)),
                Speed=selected.MoveSpeed*choice.SpeedMultiplier*(float)(1+minutes*config.EnemySpeedGrowthPerMinute)
            };
            enemies.Add(enemy.Id,enemy);
            TrackStatusTarget(enemy);
            return true;
        }

        /// <summary>状态系统保留出生值；敌人系统负责登记新实体。</summary>
        internal void TrackStatusTarget(ArcadeEnemyRuntime enemy)
        {
            if(!StatusEffectOwner.IsConfigured&&config!=null)StatusEffectOwner.Configure(config);
            StatusEffectOwner.TrackTarget(enemy.Id,enemy.MaxHealth,enemy.Speed);
        }

        /// <summary>状态减速与武器区域减速按原强者覆盖规则合并。</summary>
        private float ElementMovementSeconds(ArcadeEnemyRuntime enemy,float dt)
        {
            if(!StatusEffectOwner.IsConfigured&&config!=null)StatusEffectOwner.Configure(config);
            float areaSlow=queryAreaSlowFraction?.Invoke(enemy.Id,enemy.Position)??0;
            return StatusEffectOwner.MovementSeconds(enemy.Id,dt,areaSlow);
        }

        /// <summary>集中所有武器与周期效果的伤害、护盾吸收和死亡奖励事务。</summary>
        internal bool ApplyDamage(int targetId,int damage,Vector2? source=null)
        {
            if(damage<=0||!enemies.TryGetValue(targetId,out var enemy))return false;
            damage=ShieldDamage(enemy,damage,source);
            enemy.Health=Math.Max(0,enemy.Health-damage);
            if(damage>0&&enemy.Health>0&&source.HasValue)view.PlaySurvivorEnemyHit(enemy.Id,enemy.Position-source.Value);
            if(enemy.Health>0)return true;
            int birthHealth=EnchantBirthHealth(enemy);
            if(!enemies.Remove(enemy.Id))return false;
            specialEnemies.Remove(enemy.Id);
            presentedEnemies.Remove(enemy.Id);
            view.RemoveEnemy(enemy.Id,true);
            Model.Kills++;
            StatusEffectOwner.RemoveTarget(enemy.Id);
            this.SendEvent(new SurvivorEnemyDefeatedEvent(enemy.Id,enemy.Position,birthHealth,enemy.Damage));
            return false;
        }

        /// <summary>状态效果周期伤害回到敌人系统完成一次性死亡结算。</summary>
        void ISurvivorStatusEffectDamageSink.ApplyStatusEffectDamage(int targetId,int damage)
            =>ApplyDamage(targetId,damage);

        /// <summary>回答武器系统对稳定敌人编号的存活查询。</summary>
        internal bool ContainsEnemy(int targetId)=>enemies.ContainsKey(targetId);

        /// <summary>返回敌人状态的只读副本，武器不能持有或直接修改权威实体对象。</summary>
        internal bool TryGetTarget(int targetId,out SurvivorEnemySnapshot snapshot)
        {
            snapshot=default;
            if(!enemies.TryGetValue(targetId,out var enemy))return false;
            snapshot=new SurvivorEnemySnapshot(enemy.Id,enemy.Health,enemy.MaxHealth,enemy.Damage,enemy.Speed,
                EnemyRadius(enemy),enemy.Position,enemy.ConfigId,enemy.GroundEntry.Active,enemy.OutsideEntry.Active);
            return true;
        }

        /// <summary>将空间索引查询限制在敌人系统内部，结果只写入调用方复用的 ID 缓冲。</summary>
        internal void QueryTargets(Vector2 center,float radius,List<int> targetIds)
        {
            EnsureHordeSpatial();
            targetIds.Clear();
            enemySpatial.QueryCircle(center.x,center.y,radius,targetIds);
        }

        /// <summary>线段查询补入仍在地面爬出的敌人，保持旧弹丸扫掠语义。</summary>
        internal void QueryTargets(Vector2 from,Vector2 to,float radius,List<int> targetIds)
        {
            EnsureHordeSpatial();
            targetIds.Clear();
            enemySpatial.QuerySegment(from.x,from.y,to.x,to.y,radius,targetIds);
            foreach(int id in groundEntryCandidates)if(!targetIds.Contains(id))targetIds.Add(id);
        }

        /// <summary>武器命中可读取的最大身体半径，用于保守扩展局部候选范围。</summary>
        internal float MaximumEnemyRadius=>maximumEnemyRadius;

        /// <summary>验证目标仍存在后按状态系统规则应用冻结效果载荷。</summary>
        internal bool ApplyEffectPayload(int targetId,SurvivorStatusEffectPayload payload)
        {
            if(!enemies.TryGetValue(targetId,out var enemy))return false;
            TrackStatusTarget(enemy);
            if(!StatusEffectOwner.Apply(enemy.Id,payload,enemy.MaxHealth,enemy.Speed))return false;
            ProjectStatusEffects(enemy);
            return true;
        }

        /// <summary>通过稳定编号查询爬出敌人的身体遮挡关系。</summary>
        internal bool CanAimGroundBody(int targetId,Vector2 origin,float height)
            =>enemies.TryGetValue(targetId,out var enemy)&&CanAimGroundBody(enemy,origin,height);

        /// <summary>通过稳定编号查询爬出敌人的投射物扫掠结果。</summary>
        internal bool TryGroundBodySweep(int targetId,Vector2 from,Vector2 to,float height,out float fraction)
        {
            fraction=0;
            return enemies.TryGetValue(targetId,out var enemy)&&TryGroundBodySweep(enemy,from,to,height,out fraction);
        }

        /// <summary>清理敌人本局状态；配置与随机流保留以支持再次开局。</summary>
        public void Stop(){ClearSpecialEnemies();State.Stop();}

        /// <summary>敌人接触与攻击使用同一个玩家受击入口，战斗系统保留生命结算权威。</summary>
        private void DamageSurvivorFrom(int damage,Vector2 source)=>damagePlayer?.Invoke(damage,source);
    }
}
