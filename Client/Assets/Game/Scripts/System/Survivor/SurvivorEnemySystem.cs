using System;
using System.Collections.Generic;
using System.Linq;
using FirepowerLoop.MapData;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>供界面和画面读取的敌人附魔状态。</summary>
    public readonly struct SurvivorEnchantSnapshot
    {
        public readonly int HealthStacks,SpeedStacks,ShieldRemaining,BaseMaxHealth;
        public readonly float BaseSpeed;
        public SurvivorEnchantSnapshot(int health,int speed,int shield,int baseHealth,float baseSpeed)
        {HealthStacks=health;SpeedStacks=speed;ShieldRemaining=shield;BaseMaxHealth=baseHealth;BaseSpeed=baseSpeed;}
    }

    /// <summary>敌人管理，负责创建、更新、查询和移除敌人，并维护敌人位置索引。</summary>
    public sealed class SurvivorEnemySystem : AbstractSystem, ISurvivorStatusEffectDamageSink
    {
        private SurvivorConfiguration config;
        private ArcadeConfigCatalogDefinition catalog;
        private ArcadeRoundLayoutParameters layout;
        private IReadOnlyList<ArcadeObstacleDefinition> obstacles;
        private ISurvivorEnemyPresentationPort enemyView;
        private ISurvivorArenaPresentationPort arenaView;
        private Action<string> reportBattleFailure;
        private Func<int,Vector2,float> queryAreaSlowFraction;

        private SurvivorModel Model=>this.GetModel<SurvivorModel>();
        private SurvivorEnemyModel State=>this.GetModel<SurvivorEnemyModel>();
        private DefenseRunModel DefenseRun=>this.GetModel<DefenseRunModel>();
        private DefenseEnemyTargetSystem DefenseTargets=>this.GetSystem<DefenseEnemyTargetSystem>();
        private DefenseFacilitySystem DefenseFacilities=>this.GetSystem<DefenseFacilitySystem>();
        private DefenseRunSystem DefenseRunSystem=>this.GetSystem<DefenseRunSystem>();
        private SurvivorPlayerSystem Player=>this.GetSystem<SurvivorPlayerSystem>();
        private SurvivorEnemyEntrySystem Entry=>this.GetSystem<SurvivorEnemyEntrySystem>();
        private SurvivorStatusEffectSystem StatusEffectOwner=>this.GetSystem<SurvivorStatusEffectSystem>();
        private SurvivorEnemyAbilitySystem Ability=>this.GetSystem<SurvivorEnemyAbilitySystem>();
        private Vector2? authoredHalfSize;
        private IReadOnlyList<Vector2> authoredSpawnPoints;
        internal float HalfWidth=>authoredHalfSize?.x??catalog.EarlyStages.FirstOrDefault(x=>x.ArenaConfigNumber==layout.ArenaConfigNumber)?.HalfWidth??catalog.Rule.ArenaHalfWidth;
        internal float HalfHeight=>authoredHalfSize?.y??catalog.EarlyStages.FirstOrDefault(x=>x.ArenaConfigNumber==layout.ArenaConfigNumber)?.HalfHeight??catalog.Rule.ArenaHalfHeight;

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

        private Vector2 player=>Player.Position;

        protected override void OnInit() { }
        protected override void OnDeinit()=>Stop();

        /// <summary>把不可恢复的表现准备错误交给战斗编排层暂停输入并发布界面状态。</summary>
        private void ReportBattleFailure(string error)
        {
            Model.Paused=true;
            reportBattleFailure?.Invoke(error);
        }

        internal int HordeRosterCount=>enemyRoster?.Entries.Count??0;
        /// <summary>波次敌人使用的最大身体半径，用于给地图刷新点预留空间。</summary>
        internal float MaximumBodyRadius => catalog.Rule.EnemyContactRadius *
            enemyRoster.Entries.Max(entry => entry.BodyRadiusMultiplier);
        internal string HordeRosterEntryId(int index)=>enemyRoster.Entries[index].EnemyId;
        internal bool TryPrewarmHordeEnemy(string enemyId,int desired,out bool warmed,out string error)
            =>enemyView.TryPrewarmSurvivorEnemy(enemyId,desired,out warmed,out error);
        internal bool TryGetSurvivorViewBounds(out Rect bounds)=>arenaView.TryGetSurvivorViewBounds(out bounds);
        internal bool IsArenaSpawnHidden(Vector2 position,float radius)=>arenaView.IsArenaSpawnHidden(position,radius);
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

        /// <summary>供单独测试使用；正常开局前会由场景流程完成同样的配置。</summary>
        private void EnsureStatusEffectConfiguration()
        {
            if(config!=null&&!StatusEffectOwner.IsConfigured)StatusEffectOwner.Configure(config);
        }

        /// <summary>弹丸结算后使敌人空间索引在下一次查询前重建。</summary>
        internal void InvalidateSpatialFrame()=>spatialFrameReady=false;

        /// <summary>接收已检查的对局配置和敌人显示接口，并在进入地图前确认敌人资源可用。</summary>
        public bool Configure(SurvivorConfiguration survivor,ArcadeConfigCatalogDefinition arcade,
            ArcadeRoundLayoutParameters round,IReadOnlyList<ArcadeObstacleDefinition> arenaObstacles,
            ISurvivorEnemyPresentationPort enemyPresentation,ISurvivorArenaPresentationPort arenaPresentation,
            Func<int,Vector2,float> areaSlowFractionQuery,
            Action<string> battleFailureSink,out string error, Vector2? mapHalfSize = null,
            IReadOnlyList<Vector2> mapSpawnPoints = null)
        {
            config=survivor??throw new ArgumentNullException(nameof(survivor));
            catalog=arcade??throw new ArgumentNullException(nameof(arcade));
            layout=round??throw new ArgumentNullException(nameof(round));
            authoredHalfSize = mapHalfSize;
            authoredSpawnPoints = mapSpawnPoints;
            obstacles=arenaObstacles??Array.Empty<ArcadeObstacleDefinition>();
            enemyView=enemyPresentation??throw new ArgumentNullException(nameof(enemyPresentation));
            arenaView=arenaPresentation??throw new ArgumentNullException(nameof(arenaPresentation));
            queryAreaSlowFraction=areaSlowFractionQuery??throw new ArgumentNullException(nameof(areaSlowFractionQuery));
            reportBattleFailure=battleFailureSink??throw new ArgumentNullException(nameof(battleFailureSink));
            if(!PrepareEnemyRoster(out error))return false;
            PrepareSizedNavigation();
            Entry.Configure(config,enemyRoster,enemyConfigs,HalfWidth,HalfHeight,
                catalog.Rule.EnemyContactRadius,obstacles,IsGroundEntryPathValid);
            return true;
        }

        /// <summary>新局开始时准备敌人移动和掉落物可达范围；以玩家位置为目标。</summary>
        public void BeginRun()
        {
            State.Stop();
            Entry.Stop();
            RebuildMapNavigation();
        }

        /// <summary>地图固定障碍变化时更新寻路缓存，保留现有敌人和待入场状态。</summary>
        internal void RebuildMapNavigation()
        {
            navigation=new SurvivorNavigation(HalfWidth,HalfHeight,catalog.Rule.EnemyContactRadius,obstacles);
            PrepareSizedNavigation();
            pickupNavigation=new SurvivorNavigation(HalfWidth,HalfHeight,catalog.Rule.PlayerRadius,obstacles);
            UpdateNavigationTargets();
        }

        /// <summary>移除当波敌人，不触发击杀、掉落或任务奖励。</summary>
        internal void ClearWaveEnemies()
        {
            foreach (var enemy in enemies.Values.Where(enemy => enemy.GuardPhase == DefenseGuardPhase.None).ToArray())
                DestroyWithoutRewards(enemy.Id);
            InvalidateSpatialFrame();
        }

        /// <summary>在敌人阶段统一更新导航目标，保持不同体型只重算一次。</summary>
        public void UpdateNavigationTargets()
        {
            navigation?.SetTarget(player);
            pickupNavigation?.SetTarget(player);
            foreach(var field in sizedNavigation.Values)field.SetTarget(player);
        }

        internal int ActiveEnemyCount => enemies.Count;
        /// <summary>波次清场只统计波次生成的敌人。</summary>
        internal int ActiveWaveEnemyCount => enemies.Values.Count(enemy => enemy.GuardPhase == DefenseGuardPhase.None);

        /// <summary>创建普通敌人；找不到可用地面时本次不生成。</summary>
        public bool TrySpawnEnemy(out string error) => TrySpawnEnemyForMode(null, out error);

        /// <summary>据点防守可指定敌种，并优先从主据点指定一侧生成。</summary>
        internal bool TrySpawnEnemyForMode(string enemyId, out string error,
            Vector2 preferredDirection = default, Vector2 directionOrigin = default)
        {
            error=null;
            if(enemyRoster==null&&!PrepareEnemyRoster(out error))return false;
            var choice = string.IsNullOrEmpty(enemyId)
                ? enemyRoster.Select(Model.State.ElapsedSeconds,(float)Math.Min(enemyRandom.NextDouble(),.99999994))
                : enemyRoster.Entries.FirstOrDefault(entry => entry.EnemyId == enemyId ||
                    entry.EnemyId.EndsWith("." + enemyId, StringComparison.Ordinal));
            if (choice == null)
            {
                error = $"波次配置引用了不存在的敌人 {enemyId}";
                return false;
            }
            float radius=catalog.Rule.EnemyContactRadius*choice.BodyRadiusMultiplier;
            Func<Vector2, bool> prefersPosition = preferredDirection == Vector2.zero ? null : point =>
            {
                Vector2 offset = point - directionOrigin;
                float forward = Vector2.Dot(offset, preferredDirection);
                float sideways = offset.x * preferredDirection.y - offset.y * preferredDirection.x;
                return forward > 0f && forward >= Mathf.Abs(sideways);
            };
            SurvivorGroundEntryState groundEntry = default;
            if (!TryPickAuthoredSpawn(radius, prefersPosition, out var position))
            {
                if (authoredSpawnPoints?.Count > 0 && prefersPosition == null) return true;
                if (!Entry.TrySampleSpawn(radius, player, config.MinimumSpawnDistance, out groundEntry, prefersPosition))
                    return true;
                position=SurvivorGroundEntryRules.Position(groundEntry);
            }
            var enemy = CreateModeEnemy(choice, position);
            if (!string.IsNullOrEmpty(enemyId))
                EquipDefenseWeapon(enemy, this.GetSystem<DefenseGroundWeaponSystem>()
                    ?.SelectCarriedWeapon(enemy.ConfigId, UnityEngine.Random.value));
            Entry.Track(enemy.Id,groundEntry);
            return true;
        }

        /// <summary>从随机起点查找有效刷怪点，目标方向不可用时回退到首个有效点。</summary>
        private bool TryPickAuthoredSpawn(float radius, Func<Vector2, bool> prefersPosition, out Vector2 position)
        {
            position = default;
            if (authoredSpawnPoints == null || authoredSpawnPoints.Count == 0) return false;
            int start = enemyRandom.Next(authoredSpawnPoints.Count);
            bool found = false;
            for (int offset = 0; offset < authoredSpawnPoints.Count; offset++)
            {
                var candidate = authoredSpawnPoints[(start + offset) % authoredSpawnPoints.Count];
                if (!IsValidAuthoredSpawn(candidate, radius)) continue;
                if (prefersPosition == null || prefersPosition(candidate))
                {
                    position = candidate;
                    return true;
                }
                if (found) continue;
                position = candidate;
                found = true;
            }
            return found;
        }

        /// <summary>校验驻守点有合法敌种，且敌人的身体能放在地图地面上。</summary>
        internal bool TryValidateGuardPoints(IReadOnlyList<MapGuardSpawnPoint> points, out string error)
        {
            error = null;
            foreach (var point in points)
            {
                var shape = Shape(point.EnemyId);
                if (shape == null || !CanFitAuthoredSpawn(point.Position, catalog.Rule.EnemyContactRadius * shape.BodyRadiusMultiplier))
                {
                    error = $"驻守刷怪点 {point.Position} 的敌人 {point.EnemyId} 不可用或与地图障碍重叠";
                    return false;
                }
            }
            return true;
        }

        /// <summary>开局一次性生成地图预设的驻守敌人，直接使用地面位置。</summary>
        internal void SpawnGuards(IReadOnlyList<MapGuardSpawnPoint> points)
        {
            foreach (var point in points)
            {
                var enemy = CreateModeEnemy(Shape(point.EnemyId), point.Position);
                enemy.GuardHome = point.Position;
                enemy.GuardPhase = DefenseGuardPhase.Waiting;
            }
        }

        /// <summary>据点武器配置就绪后，为开局先生成的驻守敌人分配武器。</summary>
        internal void EquipDefenseGuards(DefenseGroundWeaponSystem groundWeapons)
        {
            foreach (var enemy in enemies.Values)
            {
                if (enemy.GuardPhase == DefenseGuardPhase.None) continue;
                EquipDefenseWeapon(enemy, groundWeapons.SelectCarriedWeapon(enemy.ConfigId, UnityEngine.Random.value));
            }
        }

        /// <summary>持械敌人与玩家共用武器的基础伤害和距离，出招节奏仍由敌种决定。</summary>
        private void EquipDefenseWeapon(ArcadeEnemyRuntime enemy, string weaponId)
        {
            if (string.IsNullOrEmpty(weaponId)) return;
            enemy.DefenseCarriedWeaponId = weaponId;
            foreach (var weapon in catalog.Weapons)
            {
                if (weapon.Id != weaponId || weapon.Behavior != global::ArcadeWeaponBehavior.Melee) continue;
                enemy.Damage = weapon.Damage;
                enemy.AttackRange = weapon.MeleeRange;
                break;
            }
        }

        /// <summary>创建共享配置和死亡结算的波次或驻守敌人。</summary>
        private ArcadeEnemyRuntime CreateModeEnemy(SurvivorEnemyDefinition choice, Vector2 position)
        {
            var selected = enemyConfigs[choice.EnemyId];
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
            TrackStatusTarget(enemy);
            return enemy;
        }

        /// <summary>地图点位避开边界、建筑及紧邻玩家的位置。</summary>
        private bool IsValidAuthoredSpawn(Vector2 point, float radius)
            => (point - player).sqrMagnitude >= config.MinimumSpawnDistance * config.MinimumSpawnDistance &&
               CanFitAuthoredSpawn(point, radius);

        /// <summary>检查敌人整个身体是否在场内且避开静态地图障碍。</summary>
        private bool CanFitAuthoredSpawn(Vector2 point, float radius)
            => Mathf.Abs(point.x) + radius < HalfWidth && Mathf.Abs(point.y) + radius < HalfHeight &&
               !obstacles.Any(obstacle => Mathf.Abs(obstacle.Center.x - point.x) < obstacle.HalfExtents.x + radius &&
                                          Mathf.Abs(obstacle.Center.y - point.y) < obstacle.HalfExtents.y + radius);

        /// <summary>敌人创建后，将出生属性交给状态效果系统记录。</summary>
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

        /// <summary>处理武器和持续效果造成的伤害、护盾抵挡和死亡奖励。</summary>
        internal bool ApplyDamage(int targetId,int damage,Vector2? source=null)
        {
            if(damage<=0||!enemies.TryGetValue(targetId,out var enemy))return false;
            if (enemy.GuardPhase == DefenseGuardPhase.Recovering)
                enemy.GuardPhase = DefenseGuardPhase.Chasing;
            if(Ability.ApplyShieldDamage(enemy.Id,enemy.ConfigId,damage))damage=0;
            enemy.Health=Math.Max(0,enemy.Health-damage);
            if(damage>0&&enemy.Health>0&&source.HasValue)enemyView.PlaySurvivorEnemyHit(enemy.Id,enemy.Position-source.Value);
            if(enemy.Health>0)return true;
            int birthHealth=EnchantBirthHealth(enemy);
            if(!enemies.Remove(enemy.Id))return false;
            Entry.Remove(enemy.Id);
            this.GetSystem<SurvivorEnemyAuraSystem>().RemoveSource(enemy.Id);
            Ability.RemoveEnemy(enemy.Id);
            presentedEnemies.Remove(enemy.Id);
            enemyView.RemoveEnemy(enemy.Id,true);
            Model.Kills++;
            StatusEffectOwner.RemoveTarget(enemy.Id);
            this.SendEvent(new SurvivorEnemyDefeatedEvent(enemy.Id, enemy.Position, birthHealth, enemy.Damage,
                enemy.ConfigId, enemy.DefenseCarriedWeaponId));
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
            enemyView.RemoveEnemy(targetId,false);return true;
        }

        /// <summary>返回敌人当前状态的副本，调用方不能直接修改敌人数据。</summary>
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

        /// <summary>复制当前敌人编号到调用方的列表，避免直接访问敌人数据。</summary>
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
            =>enemyView?.PlaySurvivorEnchantPulse(sourceId,displayKind,position,radius);

        /// <summary>清除本局敌人；保留配置和随机序列，方便重新开始。</summary>
        public void Stop(){State.Stop();Entry.Stop();}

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

        /// <summary>按移动阻挡使用的身体半径检查敌人是否占住即将完工的建筑。</summary>
        internal bool HasEnemyOverlappingBuilding(Vector2 center, Vector2 halfExtents)
        {
            foreach (var enemy in enemies.Values)
            {
                if (enemy.Health <= 0) continue;
                float radius = EnemyRadius(enemy);
                var offset = enemy.Position - center;
                if (Mathf.Abs(offset.x) < halfExtents.x + radius && Mathf.Abs(offset.y) < halfExtents.y + radius)
                    return true;
            }
            return false;
        }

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
            => HasDefenseWeaponReach(enemy)
                ? enemy.AttackRange
                : definition.AttackRange * (Shape(enemy.ConfigId)?.BodyRadiusMultiplier ?? 1);

        /// <summary>仅使用成功解析的据点近战武器距离，普通敌人继续读取敌种配置。</summary>
        private static bool HasDefenseWeaponReach(ArcadeEnemyRuntime enemy)
            => !string.IsNullOrEmpty(enemy.DefenseCarriedWeaponId) && enemy.AttackRange > 0f;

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

        /// <summary>相同体型的敌人共用移动路径，但仍按各自半径避开障碍。</summary>
        private SurvivorNavigation NavigationFor(ArcadeEnemyRuntime enemy)
            =>NavigationForRadius(EnemyRadius(enemy));

        private SurvivorNavigation NavigationForRadius(float radius)
        {
            if(Mathf.Approximately(radius,catalog.Rule.EnemyContactRadius))return navigation;
            if(!sizedNavigation.TryGetValue(radius,out var field))
            {field=new SurvivorNavigation(HalfWidth,HalfHeight,radius,obstacles);field.SetTarget(player);sizedNavigation.Add(radius,field);}
            return field;
        }

        /// <summary>检查敌人爬出路线是否可通行，不暴露内部寻路数据。</summary>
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

        /// <summary>敌人沿入场路线移动，站稳后接近当前目标并在攻击前后停下。</summary>
        internal void TickEnemies(float dt)
        {
            bool defending = DefenseRun?.Active == true;
            if (defending) DefenseTargets.SetPlayerPosition(Player.Position);
            foreach(var field in sizedNavigation.Values)field.SetTarget(player);
            foreach(var enemy in enemies.Values)
            {
                enemy.DefenseAttackPoint = null;
                float moveSeconds=ElementMovementSeconds(enemy,dt);
                bool isGuard = enemy.GuardPhase != DefenseGuardPhase.None;
                if (isGuard && !CanGuardChase(enemy, dt, moveSeconds, defending)) continue;
                if(Entry.Advance(enemy.Id,dt,out var entryPosition))
                {
                    if (defending && DefenseFacilities.TryBlockMovement(enemy.Position, entryPosition, EnemyRadius(enemy),
                            out var stopped, out _))
                    {
                        enemy.Position = stopped;
                        Entry.Remove(enemy.Id);
                    }
                    else enemy.Position=entryPosition;
                    continue;
                }
                TryGetTarget(enemy.Id,out var enemySnapshot);
                var defenseTarget = default(DefenseTargetState);
                bool usesDefenseTarget = defending && !isGuard && DefenseTargets.TryGetNearestTarget(enemy.Position, out defenseTarget);
                Vector2 movementTarget = usesDefenseTarget ? DefenseFacilities.GetAttackPoint(defenseTarget, enemy.Position) : player;
                if(Ability.TickEnemy(enemySnapshot,dt))
                {
                    if(enemy.Health>0&&Ability.ShouldApproach(enemySnapshot))
                    {
                        var destination = NavigationFor(enemy).Move(enemy.Position,movementTarget,enemy.Speed*moveSeconds);
                        enemy.Position = defending && DefenseFacilities.TryBlockMovement(enemy.Position, destination,
                            EnemyRadius(enemy), out var stopped, out _) ? stopped : destination;
                    }
                    continue;
                }
                bool configured=enemyConfigs.TryGetValue(enemy.ConfigId??string.Empty,out var definition)&&enemy.ConfigId!=config.EnemyId;
                float distance=Vector2.Distance(enemy.Position,movementTarget);
                var origin = enemy.Position;
                if(!configured)enemy.Position=navigation.Move(enemy.Position,movementTarget,enemy.Speed*moveSeconds);
                else if(!enemy.MeleeWindupActive&&enemy.MeleeRecoveryRemaining<=0)
                {
                    float reach = MeleeReach(enemy, definition);
                    // 持剑敌人遇到地形遮挡时继续绕行，不会停在隔墙的攻击距离上。
                    if (HasDefenseWeaponReach(enemy) && distance <= reach &&
                        SurvivorCombatGeometryUtility.IsSegmentBlocked(origin, movementTarget, obstacles))
                        reach = 0f;
                    float approach=FirepowerLoop.Arcade.ArcadeMeleeRules.ApproachSeconds(distance,reach,enemy.Speed*(dt>0?moveSeconds/dt:1),dt,enemy.MeleeRecoveryRemaining);
                    var field = NavigationFor(enemy);
                    if (usesDefenseTarget) field.SetTarget(movementTarget);
                    enemy.Position=field.Move(enemy.Position,movementTarget,enemy.Speed*(dt>0?moveSeconds/dt:1)*approach);
                    if (usesDefenseTarget) field.SetTarget(player);
                }
                Vector2 blockedPosition = enemy.Position;
                DefenseTargetState building = default;
                bool touchingBuilding = defending && DefenseFacilities.TryBlockMovement(origin, enemy.Position,
                    EnemyRadius(enemy), out blockedPosition, out building);
                if (touchingBuilding) enemy.Position = blockedPosition;
                else if (defending && configured && enemy.MeleeWindupActive)
                {
                    // 前摇时没有位移，沿目标方向复核敌人是否仍贴着建筑。
                    touchingBuilding = DefenseFacilities.TryBlockMovement(origin, movementTarget, EnemyRadius(enemy),
                        out blockedPosition, out building) && (blockedPosition - origin).sqrMagnitude <= .000001f;
                }
                if (touchingBuilding)
                {
                    usesDefenseTarget = true;
                    defenseTarget = building;
                }
                else if (defending && HasDefenseWeaponReach(enemy) &&
                    DefenseFacilities.TryBlockMovement(enemy.Position, movementTarget, 0f, out _, out building))
                {
                    // 剑够得到的第一道建筑承受攻击，后面的目标不会穿过建筑扣血。
                    usesDefenseTarget = true;
                    defenseTarget = building;
                }
                var attackPoint = usesDefenseTarget ? DefenseFacilities.GetAttackPoint(defenseTarget, enemy.Position) : player;
                if (usesDefenseTarget) enemy.DefenseAttackPoint = attackPoint;
                if(configured)
                {
                    if (usesDefenseTarget) TickMeleeTarget(enemy, dt, defenseTarget, attackPoint, touchingBuilding);
                    else TickMeleeEnemy(enemy, dt);
                }
                else if (usesDefenseTarget)
                {
                    float contactRadius = catalog.Rule.EnemyContactRadius;
                    if (defenseTarget.Kind == DefenseTargetKind.Player) contactRadius += catalog.Rule.PlayerRadius;
                    if ((touchingBuilding || Vector2.Distance(enemy.Position, attackPoint) <= contactRadius) &&
                        ApplyDefenseTargetDamage(defenseTarget, enemy.Damage, enemy.Position)) enemy.AttackSequence++;
                }
                else if(!Player.IsInvulnerable&&Vector2.Distance(enemy.Position,player)<=catalog.Rule.PlayerRadius+catalog.Rule.EnemyContactRadius)
                {if(Player.TryApplyDamage(enemy.Damage,enemy.Position))enemy.AttackSequence++;}
            }
            Ability.FlushDeaths();
        }

        /// <summary>推进驻守行为，追击阶段复用普通敌人的移动和攻击。</summary>
        private bool CanGuardChase(ArcadeEnemyRuntime enemy, float dt, float moveSeconds, bool defending)
        {
            const float detectionDistance = 8f;
            const float leashDistance = 14f;
            const float recoverySeconds = 5f;
            if (enemy.GuardPhase == DefenseGuardPhase.Chasing)
            {
                if ((enemy.Position - enemy.GuardHome).sqrMagnitude <= leashDistance * leashDistance) return true;
                enemy.GuardPhase = DefenseGuardPhase.Returning;
                enemy.MeleeWindupActive = false;
                enemy.MeleeWindupRemaining = 0f;
                Ability.CancelWindup(enemy.Id);
            }
            if (enemy.GuardPhase == DefenseGuardPhase.Returning)
            {
                var field = NavigationFor(enemy);
                field.SetTarget(enemy.GuardHome);
                var destination = field.Move(enemy.Position, enemy.GuardHome, enemy.Speed * moveSeconds);
                field.SetTarget(player);
                if (defending && DefenseFacilities.TryBlockMovement(enemy.Position, destination, EnemyRadius(enemy),
                    out var stopped, out var building))
                {
                    enemy.Position = stopped;
                    var contact = DefenseFacilities.GetAttackPoint(building, stopped);
                    enemy.DefenseAttackPoint = contact;
                    TickMeleeTarget(enemy, dt, building, contact, true);
                    return false;
                }
                enemy.Position = destination;
                enemy.DefenseAttackPoint = enemy.GuardHome;
                if ((enemy.Position - enemy.GuardHome).sqrMagnitude > .0001f) return false;
                enemy.Position = enemy.GuardHome;
                enemy.MeleeWindupActive = false;
                enemy.MeleeWindupRemaining = 0f;
                enemy.GuardPhase = enemy.Health < enemy.MaxHealth ? DefenseGuardPhase.Recovering : DefenseGuardPhase.Waiting;
                enemy.GuardRecoveryElapsed = 0f;
                enemy.GuardRecoveryStartHealth = enemy.Health;
                return false;
            }
            if (Player.Health > 0 && (player - enemy.Position).sqrMagnitude <= detectionDistance * detectionDistance &&
                !SurvivorCombatGeometryUtility.IsSegmentBlocked(enemy.Position, player, obstacles) &&
                (!defending || !DefenseFacilities.BlocksGuardSight(enemy.Position, player)))
            {
                enemy.GuardPhase = DefenseGuardPhase.Chasing;
                return true;
            }
            if (enemy.GuardPhase == DefenseGuardPhase.Recovering)
            {
                enemy.GuardRecoveryElapsed = Mathf.Min(recoverySeconds, enemy.GuardRecoveryElapsed + dt);
                float fraction = enemy.GuardRecoveryElapsed / recoverySeconds;
                enemy.Health = Mathf.Max(enemy.Health, enemy.GuardRecoveryStartHealth +
                    Mathf.FloorToInt((enemy.MaxHealth - enemy.GuardRecoveryStartHealth) * fraction));
                if (enemy.GuardRecoveryElapsed >= recoverySeconds)
                {
                    enemy.Health = enemy.MaxHealth;
                    enemy.GuardPhase = DefenseGuardPhase.Waiting;
                }
            }
            return false;
        }

        private bool ApplyDefenseTargetDamage(DefenseTargetState target, int damage, Vector2 source)
        {
            if (target.Kind == DefenseTargetKind.Facility) return DefenseFacilities.TryApplyDamage(target.Id, damage);
            if (target.Kind == DefenseTargetKind.Base) return DefenseRunSystem.TryApplyBaseDamage(damage);
            return !Player.IsInvulnerable && Player.TryApplyDamage(damage, source);
        }

        /// <summary>近战敌人按配置准备攻击；玩家离开范围会取消，命中后进入收招。</summary>
        private void TickMeleeEnemy(ArcadeEnemyRuntime enemy,float dt) => TickMeleeTarget(enemy, dt, null, player);

        /// <summary>复用近战前摇和冷却，对当前目标结算伤害。</summary>
        private void TickMeleeTarget(ArcadeEnemyRuntime enemy,float dt,DefenseTargetState? defenseTarget,Vector2 contact,
            bool touchingBuilding = false)
        {
            var definition=enemyConfigs[enemy.ConfigId];
            enemy.AttackCooldown=Math.Max(0,enemy.AttackCooldown-dt);
            enemy.MeleeRecoveryRemaining=Math.Max(0,enemy.MeleeRecoveryRemaining-dt);
            if (enemy.OutsideEntry.Active ||
                (!touchingBuilding && Vector2.Distance(enemy.Position, contact) > MeleeReach(enemy, definition) + .0001f) ||
                (HasDefenseWeaponReach(enemy) && SurvivorCombatGeometryUtility.IsSegmentBlocked(enemy.Position, contact, obstacles)))
            {enemy.MeleeWindupActive=false;enemy.MeleeWindupRemaining=0;return;}
            if(enemy.MeleeRecoveryRemaining>0||enemy.AttackCooldown>0)return;
            if(!enemy.MeleeWindupActive)
            {enemy.MeleeWindupActive=true;enemy.MeleeWindupSeconds=definition.TelegraphSeconds;enemy.MeleeWindupRemaining=definition.TelegraphSeconds;return;}
            enemy.MeleeWindupRemaining=Math.Max(0,enemy.MeleeWindupRemaining-dt);
            if(enemy.MeleeWindupRemaining>0)return;
            enemy.MeleeWindupActive=false;enemy.MeleeRecoveryRemaining=FirepowerLoop.Arcade.ArcadeMeleeRules.RecoverySeconds;
            enemy.AttackCooldown=Shape(enemy.ConfigId)?.AttackCooldownSeconds??definition.AttackCooldownSeconds;enemy.AttackSequence++;
            if (defenseTarget.HasValue)
            {
                ApplyDefenseTargetDamage(defenseTarget.Value, enemy.Damage, enemy.Position);
                return;
            }
            if(Player.IsInvulnerable)return;
            Player.TryApplyDamage(enemy.Damage,enemy.Position);
        }

        /// <summary>返回状态效果对敌人造成的只读战斗结果。</summary>
        public bool TryGetEnchantSnapshot(int id,out SurvivorEnchantSnapshot snapshot)
        {
            snapshot=default;
            if(!enemies.ContainsKey(id)||!StatusEffectOwner.TryGetSnapshot(id,out var state))return false;
            snapshot=new SurvivorEnchantSnapshot(state.HealthStacks,state.SpeedStacks,state.ShieldRemaining,state.BaseMaxHealth,state.BaseSpeed);return true;
        }

        /// <summary>读取计算后的敌人护盾状态，分别保留普通护盾和状态护盾。</summary>
        private bool AbsorbEnchantShield(ArcadeEnemyRuntime enemy,int damage)
        {
            EnsureStatusEffectConfiguration();
            if(!StatusEffectOwner.TryAbsorbShield(enemy.Id,damage,out _))return false;
            ProjectStatusEffects(enemy);return true;
        }

        /// <summary>金币奖励按敌人出生时的强度计算。</summary>
        internal int EnchantBirthHealth(ArcadeEnemyRuntime enemy)
        {EnsureStatusEffectConfiguration();return StatusEffectOwner.BirthHealth(enemy.Id,enemy.MaxHealth);}

        /// <summary>更新敌人的生命、速度和状态显示；增益规则仍由系统处理。</summary>
        internal void ProjectStatusEffects(ArcadeEnemyRuntime enemy)
        {
            if(!StatusEffectOwner.TryGetSnapshot(enemy.Id,out var state))return;
            if(state.MaxHealth!=enemy.MaxHealth)
            {
                int delta=Math.Max(0,state.MaxHealth-enemy.MaxHealth);enemy.MaxHealth=state.MaxHealth;
                enemy.Health=(int)Math.Min(state.MaxHealth,(long)enemy.Health+delta);
            }
            enemy.Speed=state.Speed;
            enemyView.SetSurvivorEnemyEnchantment(enemy.Id,new SurvivorEnchantSnapshot(state.HealthStacks,state.SpeedStacks,state.ShieldRemaining,state.BaseMaxHealth,state.BaseSpeed));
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

        /// <summary>显示敌人失败时保留该敌人，暂停流程并报告错误。</summary>
        private bool WakeHordeEnemy(ArcadeEnemyRuntime enemy)
        {
            using var sample=HordeWakeMarker.Auto();
            if(!WantsEnemyPresentation(enemy,arenaView.TryGetSurvivorViewBounds(out var bounds),bounds))
            {enemies.Add(enemy.Id,enemy);TrackStatusTarget(enemy);return true;}
            if(!enemyView.TryWakeSurvivorEnemy(enemy.Id,enemy.ConfigId,enemy.Position,enemy.Health,enemy.MaxHealth,enemy.AttackSequence,out var error))
            {ReportBattleFailure(error??"尸潮角色展开失败");return false;}
            enemies.Add(enemy.Id,enemy);TrackStatusTarget(enemy);presentedEnemies.Add(enemy.Id);enemyView.SetEnemyScale(enemy.Id,Shape(enemy.ConfigId)?.VisualScale??Vector3.one);return true;
        }

        /// <summary>相机不可用时继续显示敌人；离开更远范围后才收回，避免边缘反复显示。</summary>
        private bool WantsEnemyPresentation(ArcadeEnemyRuntime enemy,bool hasBounds,Rect bounds)
        {
            if(!arenaView.IsSurvivorPointVisible(enemy.Position))return false;
            if(!hasBounds)return true;
            float margin=(presentedEnemies.Contains(enemy.Id)?6f:3f)+EnemyRadius(enemy)+Mathf.Max(0,enemy.Speed)*.25f;
            return enemy.Position.x>=bounds.xMin-margin&&enemy.Position.x<=bounds.xMax+margin&&
                enemy.Position.y>=bounds.yMin-margin&&enemy.Position.y<=bounds.yMax+margin;
        }

        /// <summary>只更新附近敌人的画面；远处敌人仍按规则运行，恢复显示失败时暂停流程。</summary>
        internal bool SyncEnemyPresentations()
        {
            bool hasBounds=arenaView.TryGetSurvivorViewBounds(out var bounds);
            foreach(var enemy in enemies.Values)
            {
                if(!WantsEnemyPresentation(enemy,hasBounds,bounds))
                {
                    if(presentedEnemies.Remove(enemy.Id))enemyView.SuspendSurvivorEnemy(enemy.Id);
                    continue;
                }
                bool enteringView = !presentedEnemies.Contains(enemy.Id);
                if(enteringView)
                {
                    if(hasBounds&&!enemyView.TryWakeSurvivorEnemy(enemy.Id,enemy.ConfigId,enemy.Position,enemy.Health,enemy.MaxHealth,enemy.AttackSequence,out var error))
                    {ReportBattleFailure(error??"敌人显示恢复失败");return false;}
                }
                ProjectStatusEffects(enemy);
                Vector2? defenseFacing = enemy.DefenseAttackPoint - enemy.Position;
                enemyView.SetEnemy(enemy.Id,enemy.ConfigId,enemy.Position,enemy.Health,enemy.MaxHealth,false,enemy.AttackSequence,
                    facing: defenseFacing);
                if (enteringView)
                {
                    if (!string.IsNullOrEmpty(enemy.DefenseCarriedWeaponId) &&
                        !enemyView.TryShowDefenseCarriedWeapon(enemy.Id, enemy.DefenseCarriedWeaponId))
                    {
                        enemyView.SuspendSurvivorEnemy(enemy.Id);
                        ReportBattleFailure($"据点敌人武器表现不可用：{enemy.ConfigId}/{enemy.DefenseCarriedWeaponId}");
                        return false;
                    }
                    presentedEnemies.Add(enemy.Id);
                }
                enemyView.SetEnemyScale(enemy.Id,Shape(enemy.ConfigId)?.VisualScale??Vector3.one);
                Entry.TryGetState(enemy.Id,out var entryState);
                enemyView.SetEnemyGroundEntry(enemy.Id,entryState);
                bool hasEffects=StatusEffectOwner.TryGetSnapshot(enemy.Id,out var effects);
                enemyView.SetEnemyElementState(enemy.Id,hasEffects&&effects.BurnRemaining>0,hasEffects&&effects.FrostRemaining>0);
                if(!Entry.IsActive(enemy.Id)&&FirepowerLoop.Arcade.ArcadeMeleeRules.IsZombie(enemy.ConfigId))
                {
                    TryGetTarget(enemy.Id,out var snapshot);
                    enemyView.SetEnemyMelee(enemy.Id,enemy.MeleeWindupSeconds,enemy.MeleeWindupRemaining,enemy.MeleeRecoveryRemaining,
                        defenseFacing ?? Ability.Facing(snapshot));
                }
                TryGetTarget(enemy.Id,out var specialSnapshot);Ability.ProjectEnemy(specialSnapshot);
            }
            return true;
        }

        /// <summary>按共用敌人配置创建尸潮敌人，不改变普通敌人的生成规则。</summary>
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

        /// <summary>优先复用本帧更新后的敌人位置；单独调用或敌人数变化时重新整理数据。</summary>
        internal void EnsureHordeSpatial()
        {if(!spatialFrameReady||spatialPopulationCount!=enemies.Count)RebuildHordeSpatial();}
    }
}
