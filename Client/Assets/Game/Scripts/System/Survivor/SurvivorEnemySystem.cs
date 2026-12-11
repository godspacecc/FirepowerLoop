using System;
using System.Collections.Generic;
using System.Linq;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>附魔投影给界面与表现的完整只读快照。</summary>
    public readonly struct SurvivorEnchantSnapshot
    {
        public readonly int HealthStacks,SpeedStacks,ShieldRemaining,BaseMaxHealth;
        public readonly float BaseSpeed;
        public SurvivorEnchantSnapshot(int health,int speed,int shield,int baseHealth,float baseSpeed)
        {HealthStacks=health;SpeedStacks=speed;ShieldRemaining=shield;BaseMaxHealth=baseHealth;BaseSpeed=baseSpeed;}
    }

    /// <summary>幸存者敌人实体、生命事务、移动和稳定 ID 查询。</summary>
    public sealed class SurvivorEnemySystem : AbstractSystem, ISurvivorStatusEffectDamageSink
    {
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
        private SurvivorEnemyEntrySystem Entry=>this.GetSystem<SurvivorEnemyEntrySystem>();
        private SurvivorStatusEffectSystem StatusEffectOwner=>this.GetSystem<SurvivorStatusEffectSystem>();
        private SurvivorEnemyAbilitySystem Ability=>this.GetSystem<SurvivorEnemyAbilitySystem>();
        internal float HalfWidth=>catalog.EarlyStages.FirstOrDefault(x=>x.ArenaConfigNumber==layout.ArenaConfigNumber)?.HalfWidth??catalog.Rule.ArenaHalfWidth;
        internal float HalfHeight=>catalog.EarlyStages.FirstOrDefault(x=>x.ArenaConfigNumber==layout.ArenaConfigNumber)?.HalfHeight??catalog.Rule.ArenaHalfHeight;

        private Dictionary<int,ArcadeEnemyRuntime> enemies=>State.enemies;
        private SurvivorEnemyRoster enemyRoster {get=>State.enemyRoster;set=>State.enemyRoster=value;}
        private System.Random enemyRandom {get=>State.enemyRandom;set=>State.enemyRandom=value;}
        private Dictionary<string,EnemyConfigDefinition> enemyConfigs=>State.enemyConfigs;
        private Dictionary<float,SurvivorNavigation> sizedNavigation=>State.sizedNavigation;
        private SurvivorNavigation navigation {get=>State.navigation;set=>State.navigation=value;}
        private SurvivorNavigation pickupNavigation {get=>State.pickupNavigation;set=>State.pickupNavigation=value;}
        private HashSet<int> presentedEnemies=>State.presentedEnemies;
        private SurvivorEnemySpatialIndex enemySpatial=>State.enemySpatial;
        private List<int> enemyCandidates=>State.enemyCandidates;
        private float maximumEnemyRadius {get=>State.maximumEnemyRadius;set=>State.maximumEnemyRadius=value;}
        private bool spatialFrameReady {get=>State.spatialFrameReady;set=>State.spatialFrameReady=value;}
        private int spatialPopulationCount {get=>State.spatialPopulationCount;set=>State.spatialPopulationCount=value;}

        private Vector2 player {get=>Model.PlayerPosition;set=>Model.PlayerPosition=value;}
        private float hurtClock {get=>Model.HurtClock;set=>Model.HurtClock=value;}

        protected override void OnInit() { }
        protected override void OnDeinit()=>Stop();

        /// <summary>把不可恢复的表现准备错误交给战斗编排层暂停输入并发布界面状态。</summary>
        private void ReportBattleFailure(string error)
        {
            Model.Paused=true;
            reportBattleFailure?.Invoke(error);
        }

        internal int HordeRosterCount=>enemyRoster?.Entries.Count??0;
        internal string HordeRosterEntryId(int index)=>enemyRoster.Entries[index].EnemyId;
        internal bool TryPrewarmHordeEnemy(string enemyId,int desired,out bool warmed,out string error)
            =>view.TryPrewarmSurvivorEnemy(enemyId,desired,out warmed,out error);
        internal bool TryGetSurvivorViewBounds(out Rect bounds)=>view.TryGetSurvivorViewBounds(out bounds);
        internal bool IsArenaSpawnHidden(Vector2 position,float radius)=>view.IsArenaSpawnHidden(position,radius);
        internal bool IsHordeFloor(float x,float y,bool spawning=true)=>HordeFloor(x,y,spawning);
        internal int NextEnemyRandomInt(int maxExclusive)=>enemyRandom.Next(maxExclusive);
        internal double NextEnemyRandomDouble()=>enemyRandom.NextDouble();
        internal (string EnemyId,float Speed) SelectHordeChoice(int region)
        {
            var choice=enemyRoster.Select(Model.State.ElapsedSeconds,(float)Math.Min(enemyRandom.NextDouble(),.99999994));
            return (choice.EnemyId,enemyConfigs[choice.EnemyId].MoveSpeed*choice.SpeedMultiplier);
        }
        internal bool TryActivateHordeRequest(SurvivorActivationRequest request)
        {
            var position=new Vector2(request.X,request.Y);
            return WakeHordeEnemy(CreateHordeEnemy(request,position));
        }
        internal void ReportHordeFailure(string error)=>ReportBattleFailure(error);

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
            Entry.Configure(config,enemyRoster,enemyConfigs,HalfWidth,HalfHeight,
                catalog.Rule.EnemyContactRadius,obstacles,IsGroundEntryPathValid);
            return true;
        }

        /// <summary>新局建立基础导航与拾取可达场；目标位置由共享幸存者 Model 提供。</summary>
        public void BeginRun(Vector2 start)
        {
            State.Stop();
            Entry.Stop();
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
            if(!Entry.TrySampleSpawn(radius,player,config.MinimumSpawnDistance,out var groundEntry))return true;
            var position=SurvivorGroundEntryRules.Position(groundEntry);
            double minutes=Model.State.ElapsedSeconds/60;
            int health=(int)Math.Min(int.MaxValue,Math.Round(selected.MaxHP*choice.HealthMultiplier*(1+minutes*config.EnemyHealthGrowthPerMinute),MidpointRounding.AwayFromZero));
            var enemy=new ArcadeEnemyRuntime
            {
                Id=Model.NextEntityId(),ConfigId=choice.EnemyId,AttackKind=selected.AttackKind,Position=position,
                Health=health,MaxHealth=health,
                Damage=(int)Math.Min(int.MaxValue,selected.AttackDamage*choice.DamageMultiplier*(1+minutes*config.EnemyDamageGrowthPerMinute)),
                Speed=selected.MoveSpeed*choice.SpeedMultiplier*(float)(1+minutes*config.EnemySpeedGrowthPerMinute)
            };
            enemies.Add(enemy.Id,enemy);
            Entry.Track(enemy.Id,groundEntry);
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
            if(Ability.ApplyShieldDamage(enemy.Id,enemy.ConfigId,damage))damage=0;
            enemy.Health=Math.Max(0,enemy.Health-damage);
            if(damage>0&&enemy.Health>0&&source.HasValue)view.PlaySurvivorEnemyHit(enemy.Id,enemy.Position-source.Value);
            if(enemy.Health>0)return true;
            int birthHealth=EnchantBirthHealth(enemy);
            if(!enemies.Remove(enemy.Id))return false;
            Entry.Remove(enemy.Id);
            this.GetSystem<SurvivorEnemyAuraSystem>().RemoveSource(enemy.Id);
            Ability.RemoveEnemy(enemy.Id);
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

        /// <summary>向特殊敌人功能提供不可变敌种定义，不暴露敌池或 Model。</summary>
        internal bool TryGetEnemyShape(string configId,out SurvivorEnemyDefinition shape)
        {shape=Shape(configId);return shape!=null;}

        internal bool TryAbsorbStatusShield(int targetId,int damage)
            =>enemies.TryGetValue(targetId,out var enemy)&&AbsorbEnchantShield(enemy,damage);

        internal void IncrementAttackSequence(int targetId)
        {if(enemies.TryGetValue(targetId,out var enemy))enemy.AttackSequence++;}

        /// <summary>自毁敌人按无击杀、无奖励路径移除。</summary>
        internal bool DestroyWithoutRewards(int targetId)
        {
            if(!enemies.Remove(targetId))return false;
            Entry.Remove(targetId);
            this.GetSystem<SurvivorEnemyAuraSystem>().RemoveSource(targetId);
            presentedEnemies.Remove(targetId);Ability.RemoveEnemy(targetId);StatusEffectOwner.RemoveTarget(targetId);
            view.RemoveEnemy(targetId,false);return true;
        }

        /// <summary>返回敌人状态的只读副本，武器不能持有或直接修改权威实体对象。</summary>
        internal bool TryGetTarget(int targetId,out SurvivorEnemySnapshot snapshot)
        {
            snapshot=default;
            if(!enemies.TryGetValue(targetId,out var enemy))return false;
            snapshot=new SurvivorEnemySnapshot(enemy.Id,enemy.Health,enemy.MaxHealth,enemy.Damage,enemy.Speed,
                EnemyRadius(enemy),enemy.Position,enemy.ConfigId,Entry.IsActive(enemy.Id),enemy.OutsideEntry.Active);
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
            Entry.AppendActiveIds(targetIds);
        }

        /// <summary>把当前稳定编号复制到调用方复用缓冲，不让领域系统接触实体字典。</summary>
        internal void CopyEnemyIds(List<int> targetIds)
        {
            targetIds.Clear();
            foreach(int id in enemies.Keys)targetIds.Add(id);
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
            =>enemies.TryGetValue(targetId,out var enemy)&&Entry.CanAimBody(enemy.Id,enemy.ConfigId,enemy.Position,origin,height);

        /// <summary>通过稳定编号查询爬出敌人的投射物扫掠结果。</summary>
        internal bool TryGroundBodySweep(int targetId,Vector2 from,Vector2 to,float height,out float fraction)
        {
            fraction=0;
            return enemies.TryGetValue(targetId,out var enemy)&&Entry.TryBodySweep(enemy.Id,enemy.ConfigId,enemy.Position,from,to,height,out fraction);
        }

        /// <summary>光环系统只请求播放已经结算的效果范围表现。</summary>
        internal void PlayEnchantPulse(int sourceId,string displayKind,Vector2 position,float radius)
            =>view?.PlaySurvivorEnchantPulse(sourceId,displayKind,position,radius);

        /// <summary>清理敌人本局状态；配置与随机流保留以支持再次开局。</summary>
        public void Stop(){State.Stop();Entry.Stop();}

        /// <summary>敌人接触与攻击使用同一个玩家受击入口，战斗系统保留生命结算权威。</summary>
        private void DamageSurvivorFrom(int damage,Vector2 source)=>damagePlayer?.Invoke(damage,source);

        private static readonly Unity.Profiling.ProfilerMarker HordeWakeMarker=
            new Unity.Profiling.ProfilerMarker(Unity.Profiling.ProfilerCategory.Scripts,"FirepowerLoop.Horde.Wake");

        /// <summary>仅查询本局只读敌池中的已采用比例。</summary>
        internal SurvivorEnemyDefinition Shape(string configId)
        {
            if(enemyRoster==null)return null;
            for(int i=0;i<enemyRoster.Entries.Count;i++)if(enemyRoster.Entries[i].EnemyId==configId)return enemyRoster.Entries[i];
            return null;
        }

        /// <summary>圆形命中及行走半径保守覆盖水平较宽的一轴。</summary>
        private float EnemyRadius(ArcadeEnemyRuntime enemy)
            =>catalog.Rule.EnemyContactRadius*(Shape(enemy.ConfigId)?.BodyRadiusMultiplier??1);

        /// <summary>接触站稳的活敌人时保留七成实际移速，多名敌人只算一次。</summary>
        internal float ContactMoveMultiplier()
        {
            EnsureHordeSpatial();
            enemySpatial.QueryCircle(player.x,player.y,catalog.Rule.PlayerRadius+maximumEnemyRadius,enemyCandidates);
            foreach(int id in enemyCandidates)
            {
                if(!enemies.TryGetValue(id,out var enemy)||enemy.Health<=0||Entry.IsActive(id)||enemy.OutsideEntry.Active)continue;
                float radius=catalog.Rule.PlayerRadius+EnemyRadius(enemy);
                if((player-enemy.Position).sqrMagnitude<=radius*radius)return .7f;
            }
            return 1f;
        }

        /// <summary>抓挠范围随水平身体比例同步，保持手臂表现与规则相配。</summary>
        private float MeleeReach(ArcadeEnemyRuntime enemy,EnemyConfigDefinition definition)
            =>definition.AttackRange*(Shape(enemy.ConfigId)?.BodyRadiusMultiplier??1);

        /// <summary>入场时预建不同占地的静态通路，避免后期首次混入大体型时卡一帧。</summary>
        internal void PrepareSizedNavigation()
        {
            sizedNavigation.Clear();
            foreach(var shape in enemyRoster.Entries)
            {
                float radius=catalog.Rule.EnemyContactRadius*shape.BodyRadiusMultiplier;
                if(!Mathf.Approximately(radius,catalog.Rule.EnemyContactRadius)&&!sizedNavigation.ContainsKey(radius))
                    sizedNavigation.Add(radius,new SurvivorNavigation(HalfWidth,HalfHeight,radius,obstacles));
            }
        }

        /// <summary>同一占地复用距离场；体型仍按敌池中配置的半径求解。</summary>
        private SurvivorNavigation NavigationFor(ArcadeEnemyRuntime enemy)
            =>NavigationForRadius(EnemyRadius(enemy));

        private SurvivorNavigation NavigationForRadius(float radius)
        {
            if(Mathf.Approximately(radius,catalog.Rule.EnemyContactRadius))return navigation;
            if(!sizedNavigation.TryGetValue(radius,out var field))
            {field=new SurvivorNavigation(HalfWidth,HalfHeight,radius,obstacles);field.SetTarget(player);sizedNavigation.Add(radius,field);}
            return field;
        }

        /// <summary>向爬出领域提供独立的导航可达性查询，不暴露导航场对象。</summary>
        private bool IsGroundEntryPathValid(float radius,Vector2 origin,Vector2 end)
        {
            if(navigation==null)navigation=new SurvivorNavigation(HalfWidth,HalfHeight,catalog.Rule.EnemyContactRadius,obstacles);
            navigation.SetTarget(player);
            if(pickupNavigation==null)pickupNavigation=new SurvivorNavigation(HalfWidth,HalfHeight,catalog.Rule.PlayerRadius,obstacles);
            pickupNavigation.SetTarget(player);
            var field=NavigationForRadius(radius);
            field.SetTarget(player);
            return field.IsReachable(origin)&&field.IsReachable(end)&&field.CanTravel(origin,end)&&
                pickupNavigation.IsReachable(origin)&&pickupNavigation.IsReachable(end);
        }

        private bool PrepareEnemyRoster(out string error)
        {
            var provider=this.GetUtility<IRuntimeConfigProvider>();
            if(!provider.TryGetSurvivorEnemyRoster(out var roster,out error))return false;
            var configs=new Dictionary<string,EnemyConfigDefinition>();
            foreach(var entry in roster.Entries)
            {
                if(!provider.TryGetEnemy(entry.EnemyId,out var definition,out error))return false;
                configs[entry.EnemyId]=definition;
            }
            enemyRoster=roster;enemyConfigs.Clear();sizedNavigation.Clear();
            foreach(var pair in configs)enemyConfigs.Add(pair.Key,pair.Value);
            return true;
        }

        /// <summary>爬出阶段锁定路径；站稳后追到抓挠距离，前摇与收招时停步。</summary>
        internal void TickEnemies(float dt)
        {
            foreach(var field in sizedNavigation.Values)field.SetTarget(player);
            foreach(var enemy in enemies.Values)
            {
                float moveSeconds=ElementMovementSeconds(enemy,dt);
                if(Entry.Advance(enemy.Id,dt,out var entryPosition)){enemy.Position=entryPosition;continue;}
                TryGetTarget(enemy.Id,out var enemySnapshot);
                if(Ability.TickEnemy(enemySnapshot,dt))
                {
                    if(enemy.Health>0&&Ability.ShouldApproach(enemySnapshot))
                        enemy.Position=NavigationFor(enemy).Move(enemy.Position,player,enemy.Speed*moveSeconds);
                    continue;
                }
                bool configured=enemyConfigs.TryGetValue(enemy.ConfigId??string.Empty,out var definition)&&enemy.ConfigId!=config.EnemyId;
                float distance=Vector2.Distance(enemy.Position,player);
                if(!configured)enemy.Position=navigation.Move(enemy.Position,player,enemy.Speed*moveSeconds);
                else if(!enemy.MeleeWindupActive&&enemy.MeleeRecoveryRemaining<=0)
                {
                    float approach=FirepowerLoop.Arcade.ArcadeMeleeRules.ApproachSeconds(distance,MeleeReach(enemy,definition),enemy.Speed*(dt>0?moveSeconds/dt:1),dt,enemy.MeleeRecoveryRemaining);
                    enemy.Position=NavigationFor(enemy).Move(enemy.Position,player,enemy.Speed*(dt>0?moveSeconds/dt:1)*approach);
                }
                if(configured)TickMeleeEnemy(enemy,dt);
                else if(hurtClock<=0&&Vector2.Distance(enemy.Position,player)<=catalog.Rule.PlayerRadius+catalog.Rule.EnemyContactRadius)
                {DamageSurvivorFrom(enemy.Damage,enemy.Position);hurtClock=catalog.Rule.ContactInvulnerabilitySeconds;enemy.AttackSequence++;}
            }
            Ability.FlushDeaths();
        }

        /// <summary>新增近战敌人按共用配置起手，离开范围取消；命中后采用既有收招停步。</summary>
        private void TickMeleeEnemy(ArcadeEnemyRuntime enemy,float dt)
        {
            var definition=enemyConfigs[enemy.ConfigId];
            enemy.AttackCooldown=Math.Max(0,enemy.AttackCooldown-dt);
            enemy.MeleeRecoveryRemaining=Math.Max(0,enemy.MeleeRecoveryRemaining-dt);
            if(enemy.OutsideEntry.Active||Vector2.Distance(enemy.Position,player)>MeleeReach(enemy,definition)+.0001f)
            {enemy.MeleeWindupActive=false;enemy.MeleeWindupRemaining=0;return;}
            if(enemy.MeleeRecoveryRemaining>0||enemy.AttackCooldown>0)return;
            if(!enemy.MeleeWindupActive)
            {enemy.MeleeWindupActive=true;enemy.MeleeWindupSeconds=definition.TelegraphSeconds;enemy.MeleeWindupRemaining=definition.TelegraphSeconds;return;}
            enemy.MeleeWindupRemaining=Math.Max(0,enemy.MeleeWindupRemaining-dt);
            if(enemy.MeleeWindupRemaining>0)return;
            enemy.MeleeWindupActive=false;enemy.MeleeRecoveryRemaining=FirepowerLoop.Arcade.ArcadeMeleeRules.RecoverySeconds;
            enemy.AttackCooldown=Shape(enemy.ConfigId)?.AttackCooldownSeconds??definition.AttackCooldownSeconds;enemy.AttackSequence++;
            if(hurtClock>0)return;
            DamageSurvivorFrom(enemy.Damage,enemy.Position);hurtClock=catalog.Rule.ContactInvulnerabilitySeconds;
        }

        /// <summary>对外仅投影状态系统的只读战斗结果。</summary>
        public bool TryGetEnchantSnapshot(int id,out SurvivorEnchantSnapshot snapshot)
        {
            snapshot=default;
            if(!enemies.ContainsKey(id)||!StatusEffectOwner.TryGetSnapshot(id,out var state))return false;
            snapshot=new SurvivorEnchantSnapshot(state.HealthStacks,state.SpeedStacks,state.ShieldRemaining,state.BaseMaxHealth,state.BaseSpeed);return true;
        }

        /// <summary>读取投影后快照，保持原生盾与状态盾各自独立。</summary>
        private bool AbsorbEnchantShield(ArcadeEnemyRuntime enemy,int damage)
        {
            EnsureStatusEffectConfiguration();
            if(!StatusEffectOwner.TryAbsorbShield(enemy.Id,damage,out _))return false;
            ProjectStatusEffects(enemy);return true;
        }

        /// <summary>金币仍使用出生强度；状态从实体出生时保留此值。</summary>
        internal int EnchantBirthHealth(ArcadeEnemyRuntime enemy)
        {EnsureStatusEffectConfiguration();return StatusEffectOwner.BirthHealth(enemy.Id,enemy.MaxHealth);}

        /// <summary>同步生命上限、移速及现有状态表现；不把增益规则放进表现层。</summary>
        internal void ProjectStatusEffects(ArcadeEnemyRuntime enemy)
        {
            if(!StatusEffectOwner.TryGetSnapshot(enemy.Id,out var state))return;
            if(state.MaxHealth!=enemy.MaxHealth)
            {
                int delta=Math.Max(0,state.MaxHealth-enemy.MaxHealth);enemy.MaxHealth=state.MaxHealth;
                enemy.Health=(int)Math.Min(state.MaxHealth,(long)enemy.Health+delta);
            }
            enemy.Speed=state.Speed;
            view.SetSurvivorEnemyEnchantment(enemy.Id,new SurvivorEnchantSnapshot(state.HealthStacks,state.SpeedStacks,state.ShieldRemaining,state.BaseMaxHealth,state.BaseSpeed));
        }

        /// <summary>兼容恢复入口，重放当前状态但不额外授予效果。</summary>
        /// <summary>验证敌人地面是否位于可达导航区和玩家拾取区内。</summary>
        private bool HordeFloor(float x,float y,bool spawning=true)
        {
            var point=new Vector2(x,y);
            if((spawning&&Vector2.Distance(point,player)<config.MinimumSpawnDistance)||!navigation.IsReachable(point))return false;
            foreach(var field in sizedNavigation.Values)if(!field.IsReachable(point))return false;
            if(pickupNavigation==null)pickupNavigation=new SurvivorNavigation(HalfWidth,HalfHeight,catalog.Rule.PlayerRadius,obstacles);
            pickupNavigation.SetTarget(player);return pickupNavigation.IsReachable(point);
        }

        /// <summary>表现失败不扣人数、不丢失原个体；暂停并给出真实错误。</summary>
        private bool WakeHordeEnemy(ArcadeEnemyRuntime enemy)
        {
            using var sample=HordeWakeMarker.Auto();
            if(!WantsEnemyPresentation(enemy,view.TryGetSurvivorViewBounds(out var bounds),bounds))
            {enemies.Add(enemy.Id,enemy);TrackStatusTarget(enemy);return true;}
            if(!view.TryWakeSurvivorEnemy(enemy.Id,enemy.ConfigId,enemy.Position,enemy.Health,enemy.MaxHealth,enemy.AttackSequence,out var error))
            {ReportBattleFailure(error??"尸潮角色展开失败");return false;}
            enemies.Add(enemy.Id,enemy);TrackStatusTarget(enemy);presentedEnemies.Add(enemy.Id);view.SetEnemyScale(enemy.Id,Shape(enemy.ConfigId)?.VisualScale??Vector3.one);return true;
        }

        /// <summary>相机不可用时保守显示；退出范围增加回收余量，避免边缘反复借还。</summary>
        private bool WantsEnemyPresentation(ArcadeEnemyRuntime enemy,bool hasBounds,Rect bounds)
        {
            if(!view.IsSurvivorPointVisible(enemy.Position))return false;
            if(!hasBounds)return true;
            float margin=(presentedEnemies.Contains(enemy.Id)?6f:3f)+EnemyRadius(enemy)+Mathf.Max(0,enemy.Speed)*.25f;
            return enemy.Position.x>=bounds.xMin-margin&&enemy.Position.x<=bounds.xMax+margin&&
                enemy.Position.y>=bounds.yMin-margin&&enemy.Position.y<=bounds.yMax+margin;
        }

        /// <summary>只同步近场表现；远处保持完整战斗规则，恢复失败保留权威状态并暂停。</summary>
        internal bool SyncEnemyPresentations()
        {
            bool hasBounds=view.TryGetSurvivorViewBounds(out var bounds);
            foreach(var enemy in enemies.Values)
            {
                if(!WantsEnemyPresentation(enemy,hasBounds,bounds))
                {
                    if(presentedEnemies.Remove(enemy.Id))view.SuspendSurvivorEnemy(enemy.Id);
                    continue;
                }
                if(!presentedEnemies.Contains(enemy.Id))
                {
                    if(hasBounds&&!view.TryWakeSurvivorEnemy(enemy.Id,enemy.ConfigId,enemy.Position,enemy.Health,enemy.MaxHealth,enemy.AttackSequence,out var error))
                    {ReportBattleFailure(error??"敌人显示恢复失败");return false;}
                    presentedEnemies.Add(enemy.Id);
                }
                ProjectStatusEffects(enemy);
                view.SetEnemy(enemy.Id,enemy.ConfigId,enemy.Position,enemy.Health,enemy.MaxHealth,false,enemy.AttackSequence);
                view.SetEnemyScale(enemy.Id,Shape(enemy.ConfigId)?.VisualScale??Vector3.one);
                Entry.TryGetState(enemy.Id,out var entryState);
                view.SetEnemyGroundEntry(enemy.Id,entryState);
                bool hasEffects=StatusEffectOwner.TryGetSnapshot(enemy.Id,out var effects);
                view.SetEnemyElementState(enemy.Id,hasEffects&&effects.BurnRemaining>0,hasEffects&&effects.FrostRemaining>0);
                if(!Entry.IsActive(enemy.Id)&&FirepowerLoop.Arcade.ArcadeMeleeRules.IsZombie(enemy.ConfigId))
                {
                    TryGetTarget(enemy.Id,out var snapshot);
                    view.SetEnemyMelee(enemy.Id,enemy.MeleeWindupSeconds,enemy.MeleeWindupRemaining,enemy.MeleeRecoveryRemaining,Ability.Facing(snapshot));
                }
                TryGetTarget(enemy.Id,out var specialSnapshot);Ability.ProjectEnemy(specialSnapshot);
            }
            return true;
        }

        /// <summary>按共用敌人配置创建尸潮实体，不改变 SurvivorEnemySystem 的出生权威。</summary>
        private ArcadeEnemyRuntime CreateHordeEnemy(SurvivorActivationRequest request,Vector2 position)
        {
            var shape=Shape(request.EnemyId);var definition=enemyConfigs[request.EnemyId];double minutes=Model.State.ElapsedSeconds/60;
            int health=(int)Math.Min(int.MaxValue,Math.Round(definition.MaxHP*shape.HealthMultiplier*(1+minutes*config.EnemyHealthGrowthPerMinute),MidpointRounding.AwayFromZero));
            return new ArcadeEnemyRuntime{Id=Model.NextEntityIdChecked(),ConfigId=request.EnemyId,AttackKind=definition.AttackKind,Position=position,Health=health,MaxHealth=health,
                Damage=(int)Math.Min(int.MaxValue,definition.AttackDamage*shape.DamageMultiplier*(1+minutes*config.EnemyDamageGrowthPerMinute)),Speed=request.Speed*(float)(1+minutes*config.EnemySpeedGrowthPerMinute)};
        }

        /// <summary>移动结束后重建近场索引，爬出敌人仍追加到弹丸身体候选。</summary>
        internal void RebuildHordeSpatial()
        {
            enemySpatial.Clear();maximumEnemyRadius=0;
            foreach(var enemy in enemies.Values)
            {
                enemySpatial.Add(enemy.Id,enemy.Position.x,enemy.Position.y);
                maximumEnemyRadius=Mathf.Max(maximumEnemyRadius,EnemyRadius(enemy));
            }
            Entry.RebuildActiveIds();
            spatialFrameReady=true;spatialPopulationCount=enemies.Count;
        }

        /// <summary>同帧复用移动后的快照；独立入口或实体数量变化时补建索引。</summary>
        internal void EnsureHordeSpatial()
        {if(!spatialFrameReady||spatialPopulationCount!=enemies.Count)RebuildHordeSpatial();}
    }
}
