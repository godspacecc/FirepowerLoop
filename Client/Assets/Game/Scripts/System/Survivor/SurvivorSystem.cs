using System;
using System.Collections.Generic;
using System.Linq;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;
namespace Game
{
    /// <summary>幸存者对局管理，负责准备和结束一局，并协调战斗系统推进对局。</summary>
    public sealed class SurvivorSystem : AbstractSystem
    {
        private static readonly Unity.Profiling.ProfilerMarker SurvivorFrameMarker=new Unity.Profiling.ProfilerMarker(Unity.Profiling.ProfilerCategory.Scripts,"FirepowerLoop.Survivor.Frame");
        // 本局依赖及运行实体只由本系统创建和释放。
        private SurvivorConfiguration config;
        private SurvivorWeatherSystem Weather => this.GetSystem<SurvivorWeatherSystem>();
        private ArcadeConfigCatalogDefinition catalog;
        private ArcadeRoundLayoutParameters layout;
        private EnemyConfigDefinition enemyConfig;
        private readonly List<ArcadeObstacleDefinition> obstacles = new();
        private ISurvivorCombatViewPort view;
        private ISurvivorArenaPresentationPort arenaView;
        private ISurvivorPlayerPresentationPort playerView;
        private ISurvivorEnemyPresentationPort enemyView;
        private ISurvivorProjectilePresentationPort projectileView;
        private ISurvivorThrowablePresentationPort throwableView;
        private ISurvivorSupportWeaponPresentationPort supportView;
        private ISurvivorPickupFeedbackPresentationPort pickupView;
        private PlayerInputCtrl input;
        /// <summary>开局时由模式选定的主武器攻击能力。</summary>
        private ISurvivorPrimaryAttack primaryAttack;
        private SurvivorResultFileStore store;
        /// <summary>玩家移动、生命和受击状态由玩家系统维护。</summary>
        private float spawnClock;
        private long runId;
        private bool ownsView,saved;
        /// <summary>玩家可以进入完整战场后才设为已准备；用于发现开局后的场地故障。</summary>
        private bool battlePrepared;
        /// <summary>测试用刷怪开关；关闭后暂停近处和远处的敌人生成。</summary>
        private bool spawningEnabled = true;
        /// <summary>仅供测试指令偏移昼夜表现时钟，不改幸存计时和玩法规则。</summary>
        private double dayNightTimeOffset;
        // 菜单暂停独立于升级暂停，选择强化不能解除菜单暂停。
        private bool menuPaused;
        public string LastError {get;private set;}
        /// <summary>当前可选强化卡和剩余刷新次数。</summary>
        public SurvivorUpgradeSnapshot UpgradeSnapshot=>DraftSystem.Snapshot;
        /// <summary>HUD 使用的昼夜表现时钟；测试指令偏移这里，不改生存计时。</summary>
        public double DayNightPresentationSeconds
        {
            get
            {
                var seconds = (Model.State?.ElapsedSeconds ?? 0d) + dayNightTimeOffset;
                return double.IsNaN(seconds) || double.IsInfinity(seconds) ? 0d : seconds;
            }
        }
        /// <summary>组合本局和玩家状态，供界面显示和场景流程检查。</summary>
        public SurvivorHudSnapshot Snapshot
        {
            get
            {
                var run = Model;
                var player = Player;
                return new SurvivorHudSnapshot(run.Active, run.Paused, run.State,
                    player.Health, player.MaximumHealth, run.Kills, run.Score);
            }
        }
        private SurvivorModel Model=>this.GetModel<SurvivorModel>();
        private SurvivorPlayerSystem Player=>this.GetSystem<SurvivorPlayerSystem>();
        private SurvivorRecoverySystem Recovery=>this.GetSystem<SurvivorRecoverySystem>();
        private SurvivorEconomySystem Economy=>this.GetSystem<SurvivorEconomySystem>();
        private SurvivorPickupSystem Pickup=>this.GetSystem<SurvivorPickupSystem>();
        private SurvivorStatusEffectSystem StatusEffectOwner=>this.GetSystem<SurvivorStatusEffectSystem>();
        private SurvivorEnemySystem EnemySystem=>this.GetSystem<SurvivorEnemySystem>();
        private SurvivorEnemyAbilitySystem EnemyAbility=>this.GetSystem<SurvivorEnemyAbilitySystem>();
        private SurvivorEnemyAuraSystem EnemyAura=>this.GetSystem<SurvivorEnemyAuraSystem>();
        private SurvivorHordeSystem Horde=>this.GetSystem<SurvivorHordeSystem>();
        private SurvivorMagazineSystem Magazine=>this.GetSystem<SurvivorMagazineSystem>();
        private SurvivorThrowableSystem Throwable=>this.GetSystem<SurvivorThrowableSystem>();
        private SurvivorDroneSystem Drone=>this.GetSystem<SurvivorDroneSystem>();
        private SurvivorSupportWeaponSystem Support=>this.GetSystem<SurvivorSupportWeaponSystem>();
        private SurvivorWeaponModifierSystem Modifier=>this.GetSystem<SurvivorWeaponModifierSystem>();
        private SurvivorWeaponSystem WeaponSystem=>this.GetSystem<SurvivorWeaponSystem>();
        private SurvivorUpgradeSystem UpgradeSystem=>this.GetSystem<SurvivorUpgradeSystem>();
        private SurvivorWeaponUpgradeSystem WeaponUpgradeSystem=>this.GetSystem<SurvivorWeaponUpgradeSystem>();
        private SurvivorDraftSystem DraftSystem=>this.GetSystem<SurvivorDraftSystem>();
        /// <summary>武器系统读取强化等级和本局实体编号。</summary>
        internal int WeaponLevel(string kind)=>WeaponSystem.WeaponLevel(kind);
        internal int NextEntityId()=>Model.NextEntityId();
        internal bool IsRunActive=>Model.Active&&Model.State!=null&&!Model.State.Finished;
        /// <summary>热键和移动端按钮共用的主动换弹可用状态。</summary>
        public bool CanRequestReload => IsRunActive && !Model.Paused &&
            this.GetModel<AppStateModel>().CurrentState.Value == AppState.Playing &&
            !UIHelper.HasUIOpen && WeaponSystem.HasRifleEquipped && WeaponLevel("Rifle") > 0 && Magazine.CanStartReload;
        /// <summary>由输入层提交主动换弹意图，弹匣系统负责裁决并维护状态。</summary>
        public bool TryRequestReload()
        {
            if (!CanRequestReload || !Magazine.TryStartReload()) return false;
            Publish();
            return true;
        }
        /// <summary>恢复卡片只读详情仍通过原有协调层入口提供。</summary>
        public bool TryGetRecoveryUpgradeDetails(int id,out string kind,out float delay,out double current,out double next)
            =>Recovery.TryGetRecoveryUpgradeDetails(id,out kind,out delay,out current,out next);
        public const float MissileWarningSeconds=SurvivorSupportWeaponSystem.MissileWarningSeconds;
        public const float MissileDescentSeconds=SurvivorSupportWeaponSystem.MissileDescentSeconds;
        /// <summary>沿用农场地图尺寸，避免回退到旧的小地图范围。</summary>
        private ArcadeEarlyStageParameters Stage => catalog.EarlyStages.FirstOrDefault(x => x.ArenaConfigNumber == layout.ArenaConfigNumber);
        private DefenseMapGameplayData authoredMap;
        private float HalfWidth => authoredMap?.HalfSize.x ?? Stage?.HalfWidth ?? catalog.Rule.ArenaHalfWidth;
        private float HalfHeight => authoredMap?.HalfSize.y ?? Stage?.HalfHeight ?? catalog.Rule.ArenaHalfHeight;
        /// <summary>保留场景准备调用契约，实际预热由敌人系统执行。</summary>
        public bool TryPrepareHordePresentation(out bool complete,out string error)
            =>Horde.TryPreparePresentation(out complete,out error);
        /// <summary>保留既有 UI 查询入口，结果直接来自状态效果系统。</summary>
        public bool TryGetEnchantSnapshot(int id,out SurvivorEnchantSnapshot snapshot)
            =>EnemySystem.TryGetEnchantSnapshot(id,out snapshot);
        protected override void OnInit()
        {
            input=new PlayerInputCtrl();
            view=this.GetUtility<ISurvivorCombatViewPort>();
            arenaView=this.GetUtility<ISurvivorArenaPresentationPort>();
            playerView=this.GetUtility<ISurvivorPlayerPresentationPort>();
            enemyView=this.GetUtility<ISurvivorEnemyPresentationPort>();
            projectileView=this.GetUtility<ISurvivorProjectilePresentationPort>();
            throwableView=this.GetUtility<ISurvivorThrowablePresentationPort>();
            supportView=this.GetUtility<ISurvivorSupportWeaponPresentationPort>();
            pickupView=this.GetUtility<ISurvivorPickupFeedbackPresentationPort>();
            LifeCycle.RegisterUpdate(Tick);
        }
        protected override void OnDeinit(){LifeCycle.UnregisterUpdate(Tick);Stop();input?.Dispose();}
        /// <summary>检查本局配置和结算存档；有错误时不进入地图。</summary>
        public bool TryPrepare(out SurvivorErrorCode errorCode,out string errorDetail)
            => TryPrepare(out errorCode, out errorDetail, null, out _);

        private bool TryPrepare(out SurvivorErrorCode errorCode, out string errorDetail, DefenseMapGameplayData map,
            out Bounds[] mapBlockers)
        {
            errorCode=SurvivorErrorCode.None;errorDetail=null;
            mapBlockers = null;
            try {
                var provider=this.GetUtility<IRuntimeConfigProvider>();
                if(!provider.TryGetSurvivor(out config,out var detail)||!provider.TryGetArcadeCatalog(out catalog,out detail)||!provider.TryGetEnemy(config.EnemyId,out enemyConfig,out detail))
                {errorCode=SurvivorErrorCode.ResourcePreparationFailed;errorDetail=detail;return false;}
                layout=config.Layout;
                authoredMap = map;
                var primaryWeapon=catalog.Weapons.Single(x=>x.Id==config.WeaponId);
                var support=catalog.SupportVisuals.Single(x=>x.ProductId=="arcade.support.drone");
                var droneVisual=new ArcadePowerupDefinition("survivor.drone",global::ArcadePowerupBehavior.Drone,support.ActiveVisualPrefabAddress,false,new Vector3(0,1.6f,0),0,0,0,0,0,0);
                // 经验模型由幸存者独立配置提供，不再借用金币掉落。
                obstacles.Clear();
                PlayerConfigDefinition? defensePlayer = null;
                if (map != null)
                {
                    var scene = this.GetModel<MapSceneModel>();
                    if (!provider.TryGetMapSpawns(scene.CurrentMapId, out var spawns, out detail) ||
                        !provider.TryGetPlayer(spawns.Single(spawn => spawn.ObjectType == MapSpawnObjectType.Player).ConfigId,
                            out var playerConfig, out detail))
                    {errorCode=SurvivorErrorCode.ResourcePreparationFailed;errorDetail=detail;return false;}
                    defensePlayer = playerConfig;
                    mapBlockers = ReadAuthoredObstacles(scene.CurrentHandle.Context);
                }
                else
                    obstacles.AddRange(layout.Obstacles.Select(o =>
                        new ArcadeObstacleDefinition(o.X,o.Y,o.HalfWidth,o.HalfHeight,o.BlocksProjectiles)));
                StatusEffectOwner.Configure(config);
                UpgradeSystem.Configure(config);
                Player.Configure(config,catalog,layout,obstacles,playerView,map?.HalfSize);
                Recovery.Configure(config);
                WeaponUpgradeSystem.Configure(config);
                DraftSystem.Configure(config);
                Magazine.Configure(config);
                Throwable.Configure(config,obstacles,throwableView,arenaView);
                Drone.Configure(config,catalog,droneVisual,obstacles,supportView,arenaView);
                Support.Configure(config,obstacles,supportView,projectileView,arenaView);
                Modifier.Configure(config,obstacles,projectileView);
                Pickup.Configure(config,catalog);
                WeaponSystem.Configure(config,catalog,primaryWeapon,droneVisual,obstacles,
                    projectileView,playerView,arenaView,defensePlayer);
                EnemyAbility.Configure(config,catalog,obstacles,enemyView);
                Horde.Configure(config);
                if(!EnemySystem.Configure(config,catalog,layout,obstacles,enemyView,arenaView,
                    Throwable.MovementFraction,
                    ReportEnemySystemFailure,out detail,map?.HalfSize,map?.EnemyPoints))
                {errorCode=SurvivorErrorCode.ResourcePreparationFailed;errorDetail=detail;return false;}
                if (map?.EnemyPoints.Length > 0)
                    Player.AddWaveSpawnObstacles(map.EnemyPoints, EnemySystem.MaximumBodyRadius);
                if (map?.GuardPoints.Length > 0 && !EnemySystem.TryValidateGuardPoints(map.GuardPoints, out detail))
                {errorCode=SurvivorErrorCode.ResourcePreparationFailed;errorDetail=detail;return false;}
                EnemyAura.Configure(config);
                // 幸存者从场内爬出不再依赖场外入口；地图障碍位置仍由同一地图数据决定。
                store = new SurvivorResultFileStore(1);
                if (!store.TryRead(out _, out detail))
                {
                    errorCode=SurvivorErrorCode.ResourcePreparationFailed;errorDetail=detail;return false;
                }
                if (!Economy.TryReadGold(out _, out errorCode, out errorDetail))
                    return false;
                return true;
            }catch(Exception ex){errorCode=SurvivorErrorCode.ResourcePreparationFailed;errorDetail=ex.Message;return false;}
        }

        /// <summary>统一读取开局与制作模式更新后的正式场景碰撞。</summary>
        private Bounds[] ReadAuthoredObstacles(MapContext context)
        {
            Physics.SyncTransforms();
            var movementOnly = context.MapContentRoot.transform.Find(MapContext.MovementOnlyRootName);
            var blockers = new List<Bounds>();
            var mapBuild = this.GetSystem<MapBuildSystem>();
            mapBuild?.RefreshHitOnlyShapes();
            foreach (var collider in context.MapContentRoot.GetComponentsInChildren<Collider>())
            {
                if (!collider.enabled || collider.isTrigger || collider.name == "地面" ||
                    collider.name == "地图边界" || collider.transform.IsChildOf(context.DynamicObjectRoot))
                    continue;
                var buildingBounds = collider.bounds;
                if (buildingBounds.extents.x <= 0f || buildingBounds.extents.z <= 0f) continue;
                bool blocksProjectiles = movementOnly == null || !collider.transform.IsChildOf(movementOnly);
                if (blocksProjectiles) blockers.Add(buildingBounds);
                int objectId = mapBuild?.DestructibleObjectId(collider.transform) ?? 0;
                obstacles.Add(new ArcadeObstacleDefinition(buildingBounds.center.x, buildingBounds.center.z,
                    buildingBounds.extents.x, buildingBounds.extents.z, blocksProjectiles, objectId));
            }
            return blockers.ToArray();
        }

        /// <summary>固定建筑落地后同步移动、寻路、弹道和视野使用的同一份碰撞数据。</summary>
        internal void RefreshAuthoredObstacles(MapContext context)
        {
            obstacles.Clear();
            var blockers = ReadAuthoredObstacles(context);
            Player.ReplaceArenaObstacles(obstacles);
            Player.AddWaveSpawnObstacles(authoredMap?.EnemyPoints, EnemySystem.MaximumBodyRadius);
            EnemySystem.RebuildMapNavigation();
            arenaView.RefreshAuthoredMapBlockers(context.MapContentRoot.transform, blockers);
        }
        /// <summary>敌人系统无法恢复表现对象时统一暂停输入并刷新幸存者界面。</summary>
        private void ReportEnemySystemFailure(string error)
        {
            LastError=error;
            Model.Paused=true;
            input.Disable();
            Publish();
        }
        /// <summary>使用当前布局的默认出生坐标开始对局准备。</summary>
        public bool TryStart(out SurvivorErrorCode errorCode,out string errorDetail)
            => TryStart(out errorCode, out errorDetail, null,
                createPrimaryAttack: () => this.GetSystem<SurvivorAutoAttackSystem>());

        /// <summary>据点进场可传入投放坐标、地图与本局备用弹药上限。</summary>
        internal bool TryStart(out SurvivorErrorCode errorCode, out string errorDetail, Vector2? deploymentPosition,
            DefenseMapGameplayData map = null, int rifleReserveCapacity = 0,
            Func<ISurvivorPrimaryAttack> createPrimaryAttack = null)
        {
            errorCode=SurvivorErrorCode.None;errorDetail=null;
            if(Model.Active){errorCode=SurvivorErrorCode.RunAlreadyActive;errorDetail="幸存者局已经开始";return false;}
            if(this.GetModel<MapSceneModel>().Status.Value!=MapLoadStatus.Loaded){errorCode=SurvivorErrorCode.SceneLoadFailed;errorDetail="战场尚未加载完成";return false;}
            if(!TryPrepare(out errorCode,out errorDetail,map,out var mapBlockers)||!Economy.TrySelectCharacter(Model.SelectedCharacter,out errorCode,out errorDetail))return false;
            Stop();StatusEffectOwner.BeginRun();if(!Economy.BeginRun(out errorCode,out errorDetail))return false;Pickup.BeginRun();var m=Model;m.State=new SurvivorRunState(config.InitialExperienceThreshold,config.ExperienceThresholdGrowth);
            runId=DateTime.UtcNow.Ticks;UpgradeSystem.BeginRun();WeaponUpgradeSystem.BeginRun();DraftSystem.BeginRun(config.UpgradeRefreshes,unchecked((int)runId));
            WeaponSystem.BeginRun(config.WeaponSlots);Magazine.BeginRun(rifleReserveCapacity);Throwable.BeginRun();Support.BeginRun();Modifier.BeginRun();
            Recovery.BeginRun();
            m.Kills=0;m.Score=0;m.Result=null;m.Active=true;m.Paused=false;m.RunCharacter=m.SelectedCharacter;
            saved=false;menuPaused=false;Model.ResetEntityIds();spawnClock=0;dayNightTimeOffset=0;LastError=null;
            Player.BeginRun(deploymentPosition ?? new Vector2(layout.SpawnX, layout.SpawnY), config.PlayerMaxHealth);
            var playerPosition=Player.Position;
            EnemyAbility.BeginRun();EnemySystem.BeginRun();Horde.BeginRun();
            Drone.BeginRun(playerPosition,Player.Facing);
            try
            {
                this.SendEvent<SurvivorCharacterApplyEvent>();
                ownsView = true;
                view.Begin(layout.ArenaConfigNumber, HalfWidth, HalfHeight, obstacles);
                playerView.SetSurvivorHitFeedbackActive(true);
                arenaView.BeginSurvivorDayNight();
                Weather?.Begin(config.Weather, layout.ArenaConfigNumber, map != null);
                arenaView.SetWeatherRequired(Weather?.Active == true);
                if (map == null)
                {
                    arenaView.SetSurvivorEnvironment(config.EnvironmentPrefabAddress);
                    arenaView.SetRoundLayout(layout);
                }
                else arenaView.UseAuthoredMap(this.GetModel<MapSceneModel>().CurrentHandle.Context.MapContentRoot.transform, mapBlockers);
                if (map?.GuardPoints.Length > 0) EnemySystem.SpawnGuards(map.GuardPoints);
                WeaponSystem.EquipStartingWeapon();
                primaryAttack = createPrimaryAttack?.Invoke();
                input.Enable();
                Publish();
                return true;
            }
            catch(Exception ex){Stop();errorCode=SurvivorErrorCode.Unexpected;errorDetail=ex.Message;return false;}
        }
        /// <summary>清理本局，不改闯关进度；正常退出前必须先保存结算结果。</summary>
        public void Stop(){primaryAttack?.Stop();primaryAttack=null;Weather?.Stop();spawningEnabled=true;dayNightTimeOffset=0;battlePrepared=false;input?.Disable();Recovery.Stop();Player.Stop();Pickup.Stop();Horde.Stop();EnemySystem.Stop();EnemyAura.Stop();EnemyAbility.Stop();Throwable.Stop();Drone.Stop();Support.Stop();Modifier.Stop();WeaponSystem.Stop();Magazine.Stop();UpgradeSystem.Stop();WeaponUpgradeSystem.Stop();DraftSystem.Stop();StatusEffectOwner.EndRun();if(ownsView)view?.End();ownsView=false;Model.Active=false;Model.Paused=false;Model.RifleAmmo=Model.RifleMagazineSize=0;Model.RifleReloadTimeRemaining=Model.RifleReloadProgress=0;Model.MolotovCooldownRemaining=Model.MolotovCooldownDuration=0;Model.SlimeBottleCooldownRemaining=Model.SlimeBottleCooldownDuration=0;Model.RocketCooldownRemaining=Model.RocketCooldownDuration=0;}

        /// <summary>允许在幸存者生存局暂停期间切换刷怪，离场后恢复默认。</summary>
        internal bool TrySetSpawningForTests(bool enabled, out string message)
        {
            if (!battlePrepared || !Model.Active || Model.State == null || Model.State.Finished)
            {
                message = "请在已进入战场且尚未结算的幸存者生存局使用刷怪指令。";
                return false;
            }

            spawningEnabled = enabled;
            message = enabled ? "本局已恢复刷怪。" : "本局已暂停刷怪，场上的敌人会继续行动。";
            return true;
        }
        /// <summary>测试时只改变昼夜显示时间，不改存活时间、攻击范围或刷怪进度。</summary>
        internal bool TrySetDayNightTimeForTests(int seconds, out string message)
        {
            if (!battlePrepared || !Model.Active || Model.State == null || Model.State.Finished)
            {
                message = "请在已进入战场且尚未结算的幸存者生存局使用昼夜时间指令。";
                return false;
            }

            if (seconds < 0 || seconds > SurvivorDayNightRules.CycleSeconds)
            {
                message = $"昼夜时间必须在 0 到 {SurvivorDayNightRules.CycleSeconds} 秒之间。";
                return false;
            }

            dayNightTimeOffset = seconds - Model.State.ElapsedSeconds;
            if (config != null && view != null)
            {
                Player.SetElapsedSeconds(Model.State.ElapsedSeconds);
                arenaView.SetSurvivorTime(Model.State.ElapsedSeconds + dayNightTimeOffset);
                ProjectVisibility();
                Publish();
            }
            message = $"昼夜画面时间已调整到 {seconds} 秒；生存计时与玩法规则未改变。";
            return true;
        }
        /// <summary>关闭加载界面前再次确认战场可用；确认失败时不让玩家进入。</summary>
        public void ConfirmBattlePrepared()
        {
            if(!Model.Active||view==null||!view.IsActive||!arenaView.IsRoundLayoutReady||!throwableView.IsSurvivorMolotovReady||!throwableView.IsSurvivorSlimeBottleReady||!string.IsNullOrEmpty(arenaView.RoundLayoutLoadError??throwableView.SurvivorMolotovLoadError??throwableView.SurvivorSlimeBottleLoadError))
                throw new InvalidOperationException(arenaView.RoundLayoutLoadError??throwableView.SurvivorMolotovLoadError??throwableView.SurvivorSlimeBottleLoadError??"幸存者战场尚未准备完成");
            playerView.SetPlayer(Player.Position,Player.Facing,true,false);
            Player.SyncPositionFromView();
            EnemySystem.UpdateNavigationTargets();
            ProjectVisibility();
            arenaView.TickSurvivorBuildingVisibility(0f);
            battlePrepared=true;
        }
        /// <summary>退出应用前静默保存当前对局，保存失败时拦截退出。</summary>
        public bool TryFinishForApplicationQuit()
        {
            var defense = this.GetSystem<DefenseRunSystem>();
            if (defense?.Phase == DefenseRunPhase.Playing)
                return !DefenseRunSystem.IsPersistenceEnabled ||
                       defense.TrySave(this.GetSystem<OnlineAccountSystem>().Snapshot.PlayerId, out _);
            return !Model.Active || TryFinish(out _, publish: false);
        }

        /// <summary>提交主据点补弹请求，成功后立即同步弹量和装填表现。</summary>
        internal bool TryRequestBaseAmmoRefill()
        {
            if (!IsRunActive || Model.Paused ||
                this.GetModel<AppStateModel>().CurrentState.Value != AppState.Playing ||
                UIHelper.HasUIOpen || !WeaponSystem.HasRifleEquipped || !this.GetSystem<DefenseRunSystem>().TryRefillPlayerAmmo()) return false;
            Publish();
            return true;
        }

        /// <summary>接受主据点撤离后立即结算，避免等待下一帧战斗推进。</summary>
        internal bool TryEvacuateDefense(out string error)
        {
            error = null;
            if (!Model.Active || Model.Paused || Model.State == null || Model.State.Finished ||
                !this.GetSystem<DefenseRunSystem>().TryEvacuate(out error)) return false;
            FinishNaturally();
            return true;
        }

        /// <summary>失败可以用同一结果重试，不覆盖本局统计。</summary>
        public bool TryFinish(out string error, bool publish = true)
        {
            error=null;var m=Model;if(m.State==null){error="当前没有幸存者局";return false;}
            Weather?.Stop();
            arenaView?.ClearWeather();
            var defense = this.GetSystem<DefenseRunSystem>();
            if (defense?.IsActive == true)
            {
                m.State.Finish();
                m.Paused = true;
                input.Disable();
                m.Result ??= new SurvivorResultData
                {
                    RunId = runId,
                    SurvivalSeconds = m.State.ElapsedSeconds,
                    Kills = m.Kills,
                    Level = m.State.Level,
                    Outcome = defense.Phase == DefenseRunPhase.Evacuated ? "evacuated" : "failed"
                };
                if (!saved) saved = defense.TryClearCompletedSave(out error);
                LastError = error;
                if (publish) Publish();
                return saved;
            }
            if(m.Result==null){m.State.Finish();UpgradeSystem.Finish();WeaponUpgradeSystem.Finish();DraftSystem.Finish();m.Paused=true;input.Disable();m.Result=new SurvivorResultData{RunId=runId,Score=0,Gold=m.RunGold,SurvivalSeconds=m.State.ElapsedSeconds,Kills=m.Kills,Level=m.State.Level,Outcome=Player.Health<=0?"failed":"abandoned"};}
            if(!saved)saved=store.TrySave(m.Result,out error);LastError=error;if(publish)Publish();return saved;
        }

        /// <summary>自然结算首次保存失败时当场记录，主动返回和重开由场景流程记录。</summary>
        private void FinishNaturally()
        {
            if (!TryFinish(out var error))
                Log.Error($"[SurvivorSystem] NaturalFinish/SaveResult: {error}");
        }
        /// <summary>返回当前等级及下一等级的累计加成，只读查询供强化卡片展示。</summary>
        public bool TryGetUpgradeDetails(int id,out int level,out double currentBonus,out double nextBonus,out bool percentage)
        {
            if(config==null||id<1||id>config.Upgrades.Count){level=0;currentBonus=nextBonus=0;percentage=false;return false;}
            var definition=config.Upgrades[id-1];
            if(definition.IsPlayerUpgrade)return UpgradeSystem.TryGetUpgradeDetails(id,out level,out currentBonus,out nextBonus,out percentage);
            if(definition.IsWeaponUpgrade)return WeaponUpgradeSystem.TryGetUpgradeDetails(id,out level,out currentBonus,out nextBonus,out percentage);
            level=0;currentBonus=nextBonus=0;percentage=false;return false;
        }
        /// <summary>拾取强化卡读取实际半径及下一层半径，与战斗拾取判定使用同一基础值和累计加成。</summary>
        public bool TryGetPickupUpgradeDetails(int id,out double currentRadius,out double nextRadius)
        {
            return UpgradeSystem.TryGetPickupUpgradeDetails(id,out currentRadius,out nextRadius);
        }
        /// <summary>根据卡牌类型显示标题，不依赖配置表的行顺序。</summary>
        public bool TryGetUpgradeKind(int id,out string kind)
        {kind=null;if(config==null||id<1||id>config.Upgrades.Count)return false;kind=config.Upgrades[id-1].Kind;return true;}
        /// <summary>读取卡牌所属系统中的当前等级，供界面显示和调试使用。</summary>
        public int CardLevel(int id)
        {
            if(config==null||id<1||id>config.Upgrades.Count)return 0;
            var definition=config.Upgrades[id-1];
            return definition.IsWeapon?WeaponSystem.WeaponLevel(definition.Kind):
                definition.IsPlayerUpgrade?UpgradeSystem.LevelOf(id):WeaponUpgradeSystem.LevelOf(id);
        }
        /// <summary>速度卡读取与实际移动相同的基础速度和加成。</summary>
        public bool TryGetMoveSpeedUpgradeDetails(int id,out double current,out double next)
            =>UpgradeSystem.TryGetMoveSpeedUpgradeDetails(id,out current,out next);

        /// <summary>武器卡片读当前及下一等级，未获取时当前参数为空。</summary>
        public bool TryGetWeaponUpgrade(int id,out string kind,out int level,out SurvivorWeaponLevelDefinition current,out SurvivorWeaponLevelDefinition next)
            =>WeaponSystem.TryGetWeaponUpgrade(id,out kind,out level,out current,out next);
        public bool TryGetRifleUpgradeDetails(int id,out bool magazine,out double current,out double next)
            =>Magazine.TryGetUpgradeDetails(id,out magazine,out current,out next);
        public bool TryGetModifierUpgrade(int id,out SurvivorUpgradeDefinition definition,out int level)
            =>Modifier.TryGetModifierUpgrade(id,out definition,out level);
        public bool TryGetModifierStatusEffect(int id,out SurvivorEffectApplicationDefinition application,out int level)
            =>Modifier.TryGetModifierStatusEffect(id,out application,out level);
        public bool TryGetDroneFlameUpgradeDamage(int id,out float currentDps,out float nextDps)
            =>Drone.TryGetFlameUpgradeDamage(id,out currentDps,out nextDps);
        public bool TryGetSlimeUpgradeStrength(int id,out float current,out float next)
            =>Throwable.TryGetSlimeUpgradeStrength(id,out current,out next);
        /// <summary>菜单暂停不清空升级队列，恢复时仍先完成升级。</summary>
        public void SetPaused(bool paused){if(!Model.Active||Model.State.Finished)return;menuPaused=paused;Model.Paused=paused||Model.State.PendingChoices>0;Publish();}
        public bool Choose(int revision,int upgradeId)
        {
            var m=Model;if(!DraftSystem.TryGetChoice(revision,upgradeId,out var definition))return false;
            if(definition.IsWeapon)
            {
                // 首次获取从当前玩家身边出现；升级不重置正在飞行的无人机。
                if(definition.Kind=="Drone"&&WeaponSystem.WeaponLevel("Drone")==0)Drone.ResetPosition(Player.Position,Player.Facing);
                if(!WeaponSystem.TryUpgradeWeapon(definition.Kind))return false;
            }
            else if(definition.IsPlayerUpgrade)
            {
                if(!UpgradeSystem.TryChoose(definition))return false;
                if(definition.Kind=="GlobalPickup"){EnsurePickupSystemConfigured();Pickup.ActivateGlobalPickup(m.State.ElapsedSeconds,definition.ActivationDelaySeconds);}
                if(definition.IsRecovery&&UpgradeSystem.LevelOf(upgradeId)==1)Recovery.ResetProgress();
            }
            else
            {
                if(!WeaponUpgradeSystem.TryChoose(definition))return false;
                if(definition.Kind=="DroneFlame")Drone.SetFlameUpgrade(definition);
            }
            if(!DraftSystem.CommitChoice(revision,upgradeId))return false;
            Magazine.RefreshCapacity();Player.ApplyHealthUpgrade();Offer();Publish();return true;
        }
        private double Bonus(string kind)=>UpgradeSystem.Bonus(kind);
        /// <summary>已有武器只提供升级；武器栏已满或武器满级时不再提供，并保证第一轮有无人机。</summary>
        private void Offer()
        {
            var m=Model;DraftSystem.Offer();
            m.Paused=menuPaused||m.State.PendingChoices>0;
        }
        /// <summary>检查指定卡能否替换，不会改变当前候选或剩余刷新次数。</summary>
        public bool CanRefreshUpgrade(int revision,int slot)
        {
            if(!Model.Active||Model.State==null||config==null)return false;
            return DraftSystem.CanRefresh(revision,slot);
        }
        /// <summary>只替换指定位置的卡；没有可替换的卡时不扣次数，成功后仍保持暂停等待选择。</summary>
        public bool RefreshUpgrade(int revision,int slot)
        {
            var m=Model;if(!DraftSystem.Refresh(revision,slot))return false;
            Offer();Publish();return true;
        }
        /// <summary>把换弹进度显示到角色进度圈和动作上；暂停时只刷新画面，不减少计时。</summary>
        private void Publish()
        {
            var m=Model;
            var magazine=Magazine.Snapshot;
            m.RifleAmmo=magazine.Rounds;m.RifleMagazineSize=magazine.Capacity;
            m.RifleReloadTimeRemaining=magazine.ReloadRemaining;m.RifleReloadProgress=magazine.ReloadProgress;
            m.MolotovCooldownRemaining=Throwable.MolotovCooldownRemaining;m.MolotovCooldownDuration=Throwable.MolotovCooldownDuration;
            m.SlimeBottleCooldownRemaining=Throwable.SlimeBottleCooldownRemaining;m.SlimeBottleCooldownDuration=Throwable.SlimeBottleCooldownDuration;
            m.RocketCooldownRemaining=Support.CooldownRemaining;m.RocketCooldownDuration=Support.CooldownDuration;
            bool showingCombat = m.Active && m.State != null && !m.State.Finished;
            bool reloading = showingCombat && WeaponSystem.HasRifleEquipped &&
                magazine.ReloadRemaining > 0 && magazine.ReloadDuration > 0;
            float reloadProgress = reloading ? magazine.ReloadProgress : 0f;
            if (showingCombat && WeaponSystem.TryGetCrossbowReloadProgress(out var crossbowProgress))
            {
                reloading = true;
                reloadProgress = crossbowProgress;
            }
            playerView?.SetPlayerReload(reloading, reloadProgress);
            // 余弹改由底部武器图标外圈显示，隐藏重复的头顶数字；换弹动作与进度仍保留。
            playerView?.SetPlayerAmmo(false,magazine.Rounds,magazine.Capacity);
            this.SendEvent<SurvivorChangedEvent>();
        }
        /// <summary>暂停时不推进敌人、子弹、刷怪或升级时钟。</summary>
        private void Tick()
            => TickFrame(Time.deltaTime);

        /// <summary>按本帧实际经过的时间更新对局；暂停时不推进。</summary>
        private void TickFrame(float frameSeconds)
        {
            using var sample=SurvivorFrameMarker.Auto();
            var m=Model;if(!m.Active||m.State.Finished)return;
            if(battlePrepared&&(!view.IsActive||!arenaView.IsRoundLayoutReady||!throwableView.IsSurvivorMolotovReady||!throwableView.IsSurvivorSlimeBottleReady||!string.IsNullOrEmpty(arenaView.RoundLayoutLoadError??throwableView.SurvivorMolotovLoadError??throwableView.SurvivorSlimeBottleLoadError)))
            {
                // 已交接场地失效不能永久静默等待，也不把加载故障保存为一局结算。
                if(string.IsNullOrEmpty(LastError))
                {
                    LastError=arenaView.RoundLayoutLoadError??throwableView.SurvivorMolotovLoadError??throwableView.SurvivorSlimeBottleLoadError??"幸存者战场已失效，请返回主菜单重新进入";
                    m.Paused=true;input.Disable();Publish();
                }
                return;
            }
            if(!string.IsNullOrEmpty(arenaView.RoundLayoutLoadError)){if(LastError!=arenaView.RoundLayoutLoadError){LastError=arenaView.RoundLayoutLoadError;m.Paused=true;Publish();}return;}
            if(!arenaView.IsRoundLayoutReady||!throwableView.IsSurvivorMolotovReady||!throwableView.IsSurvivorSlimeBottleReady||m.Paused||this.GetModel<AppStateModel>().CurrentState.Value!=AppState.Playing||UIHelper.HasUIOpen)
            {
                arenaView.SuspendWeather();
                return;
            }
            if(frameSeconds<=0)return;
            var defense = this.GetSystem<DefenseRunSystem>();
            bool defending = defense?.IsActive == true;
            Recovery.BeginFrame();
            float dt=Mathf.Min(frameSeconds,.05f);
            view.TickPresentationFeedback(dt);
            m.State.Advance(dt,false);
            Player.SetElapsedSeconds(m.State.ElapsedSeconds);
            arenaView.SetSurvivorTime(m.State.ElapsedSeconds+dayNightTimeOffset);WeaponSystem.AdvanceFrameClock(dt);Player.AdvanceHurtClock(dt);
            if (spawningEnabled) spawnClock -= dt;
            Player.Advance(dt,input.MoveInput,EnemySystem.ContactMoveMultiplier());
            ProjectVisibility();
            arenaView.TickSurvivorBuildingVisibility(dt);
            EnemySystem.UpdateNavigationTargets();
            if (spawningEnabled && !defending)
            {
                bool usesHorde = Horde.Tick(dt);
                if (m.Paused) return;
                if (spawnClock <= 0f)
                {
                    if (!usesHorde || ++Horde.NearbySpawnSequence % config.HordeNearEvery == 0) Spawn();
                    if (m.Paused) return;
                    spawnClock = SurvivorCombatRules.SpawnInterval(m.State.ElapsedSeconds, config.SpawnIntervalSeconds,
                        config.MinimumSpawnIntervalSeconds, config.SpawnIntervalReductionPerMinute);
                }
            }
            EnsureStatusEffectConfiguration();StatusEffectOwner.Tick(dt,EnemySystem);EnemyAura.Tick(dt);EnemySystem.TickEnemies(dt);EnemyAbility.AdvanceProjectiles(dt);EnemySystem.RebuildHordeSpatial();
            var weather = Weather;
            if (!defending && weather?.Active == true && Player.Health > 0)
            {
                weather.Advance(m.State.ElapsedSeconds, Player, EnemySystem);
                arenaView.RenderWeather(weather.Presentation, Player.Position, weather.Radius, m.State.ElapsedSeconds, dt);
            }
            // 保持旧武器帧内顺序；每个可选功能由各自 System 推进。
            Modifier.TickEffects(dt);
            if (WeaponSystem.HasRifleEquipped) Magazine.AdvanceReload(dt);
            if (primaryAttack != null) primaryAttack.Tick(input.MoveInput);
            else WeaponSystem.FaceMovementWhenNotFiring(input.MoveInput);
            Drone.Tick(dt);
            Throwable.Tick(dt);
            Support.Tick(dt);
            WeaponSystem.AdvanceProjectileFrame(dt);
            if (defending)
            {
                defense.Tick(dt);
                this.GetSystem<SurvivorSceneFlowSystem>().RefreshDefenseWorld();
                Player.PresentCombatState();
                if (!EnemySystem.SyncEnemyPresentations()) return;
                WeaponSystem.PresentProjectiles();
                if (defense.Phase == DefenseRunPhase.Failed)
                    FinishNaturally();
                else
                    Publish();
                return;
            }
            EnsurePickupSystemConfigured();
            bool collectAll=Pickup.AdvanceGlobalPickup(m.State.ElapsedSeconds,m.CurrentEntityId);
            TickExperienceDrops(collectAll);
            Recovery.Advance(dt,Player.MovedForRecovery);
            TickGold(dt);Offer();Player.PresentCombatState();
            if(!EnemySystem.SyncEnemyPresentations())return;
            WeaponSystem.PresentProjectiles();
            Pickup.PresentExperienceDrops(pickupView,arenaView,config.ExperienceVisualPrefabAddress);
            if (Player.Health <= 0) FinishNaturally();
            else Publish();
        }

        /// <summary>测试入口需要时补充配置；正常开局时只配置一次。</summary>
        private void EnsurePickupSystemConfigured(){if(config!=null&&catalog!=null)Pickup.Configure(config,catalog);}

        /// <summary>直接规则入口与异步开局共用经验证的状态效果配置。</summary>
        private void EnsureStatusEffectConfiguration(){if(config!=null&&!StatusEffectOwner.IsConfigured)StatusEffectOwner.Configure(config);}

        /// <summary>按原战斗帧阶段更新经验掉落，不创建额外系统回调。</summary>
        private void TickExperienceDrops(bool collectAll)
        {
            EnsurePickupSystemConfigured();
            Pickup.TickExperienceDrops(collectAll,Player.Position,config.PickupRadius+Bonus("Pickup"),Model.State,pickupView);
        }

        /// <summary>先处理经验拾取，再结算金币；失败提示由战斗系统统一控制频率。</summary>
        private void TickGold(float dt)
        {
            EnsurePickupSystemConfigured();
            bool collected=Pickup.TickGold(dt,Player.Position,config.PickupRadius+Bonus("Pickup"),
                Economy,pickupView,arenaView,out var error);
            if(error!=null)
            {
                if(LastError!=error)Notify.ShowFloatTips(error);
                LastError=error;
            }
            else if(collected)LastError=null;
        }

        /// <summary>从玩家附近可行走的地面生成敌人，不限制同时存活数量；找不到安全位置时等待下一次生成。</summary>
        private void Spawn()
        {
            if(EnemySystem.TrySpawnEnemy(out var spawnError))return;
            LastError=spawnError;Model.Paused=true;input.Disable();Publish();
        }
        /// <summary>根据玩家当前实际位置移动照明中心。</summary>
        private void ProjectVisibility()
        {
            arenaView?.SetSurvivorVisibility(SurvivorDayNightRules.NightWeight(Model.State.ElapsedSeconds+dayNightTimeOffset),Player.CurrentAimRange,Player.Position);
        }
    }
}
