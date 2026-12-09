using System;
using System.Collections.Generic;
using System.Linq;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;
namespace Game
{
    /// <summary>独立幸存者战斗权威；不进入闯关节点和存档事务。</summary>
    public sealed partial class SurvivorSystem : AbstractSystem,ISurvivorStatusEffectDamageSink
    {
        // 本局依赖及运行实体只由本系统创建和释放。
        private SurvivorConfiguration config;
        private ArcadeConfigCatalogDefinition catalog;
        private ArcadeRoundLayoutParameters layout;
        private EnemyConfigDefinition enemyConfig;
        private ArcadeWeaponDefinition weapon;
        /// <summary>无人机只复用既有表现配置，计时和伤害由幸存者独立规则拥有。</summary>
        private ArcadePowerupDefinition droneVisual;
        private ArcadeObstacleDefinition[] obstacles;
        private ISurvivorCombatViewPort view;
        private PlayerInputCtrl input;
        private SurvivorResultFileStore store;
        /// <summary>战斗系统在原拾取阶段推进模块；模块本身不注册逐帧回调。</summary>
        private readonly SurvivorPickupRuntime pickupRuntime=new SurvivorPickupRuntime();
        /// <summary>敌人域状态由本模块持有；帧时钟仍只由SurvivorSystem注册。</summary>
        private readonly SurvivorEnemyRuntime enemyRuntime=new SurvivorEnemyRuntime();
        /// <summary>武器状态由本模块持有；武器阶段仍由战斗帧统一编排。</summary>
        private readonly SurvivorWeaponRuntime weaponRuntime=new SurvivorWeaponRuntime();
        private Dictionary<int,ArcadeEnemyRuntime> enemies=>enemyRuntime.enemies;
        private SurvivorEnemyRoster enemyRoster {get=>enemyRuntime.enemyRoster;set=>enemyRuntime.enemyRoster=value;}
        private System.Random enemyRandom {get=>enemyRuntime.enemyRandom;set=>enemyRuntime.enemyRandom=value;}
        private Dictionary<string,EnemyConfigDefinition> enemyConfigs=>enemyRuntime.enemyConfigs;
        private Dictionary<float,SurvivorNavigation> sizedNavigation=>enemyRuntime.sizedNavigation;
        private SurvivorNavigation navigation {get=>enemyRuntime.navigation;set=>enemyRuntime.navigation=value;}
        private SurvivorNavigation pickupNavigation {get=>enemyRuntime.pickupNavigation;set=>enemyRuntime.pickupNavigation=value;}
        private Dictionary<string,ArcadeHitPoseSequence> groundHitPoses=>enemyRuntime.groundHitPoses;
        private System.Random groundRandom=>enemyRuntime.groundRandom;
        private SurvivorHordeState horde=>enemyRuntime.horde;
        private List<SurvivorActivationRequest> activationRequests=>enemyRuntime.activationRequests;
        private HashSet<int> presentedEnemies=>enemyRuntime.presentedEnemies;
        private bool hordeInitialized {get=>enemyRuntime.hordeInitialized;set=>enemyRuntime.hordeInitialized=value;}
        private float hordeWaveClock {get=>enemyRuntime.hordeWaveClock;set=>enemyRuntime.hordeWaveClock=value;}
        private int nearbySpawnSequence {get=>enemyRuntime.nearbySpawnSequence;set=>enemyRuntime.nearbySpawnSequence=value;}
        private int hordeWaveSide {get=>enemyRuntime.hordeWaveSide;set=>enemyRuntime.hordeWaveSide=value;}
        private int hordeWarmIndex {get=>enemyRuntime.hordeWarmIndex;set=>enemyRuntime.hordeWarmIndex=value;}
        private SurvivorEnemySpatialIndex enemySpatial=>enemyRuntime.enemySpatial;
        private List<int> enemyCandidates=>enemyRuntime.enemyCandidates;
        private List<int> groundEntryCandidates=>enemyRuntime.groundEntryCandidates;
        private float maximumEnemyRadius {get=>enemyRuntime.maximumEnemyRadius;set=>enemyRuntime.maximumEnemyRadius=value;}
        private bool spatialFrameReady {get=>enemyRuntime.spatialFrameReady;set=>enemyRuntime.spatialFrameReady=value;}
        private int spatialPopulationCount {get=>enemyRuntime.spatialPopulationCount;set=>enemyRuntime.spatialPopulationCount=value;}
        private Dictionary<int,SurvivorEnemyRuntime.SpecialEnemyState> specialEnemies=>enemyRuntime.specialEnemies;
        private Dictionary<int,ArcadeProjectileRuntime> hostileProjectiles=>enemyRuntime.hostileProjectiles;
        private List<SurvivorEnemyRuntime.EnemyBlast> specialBlasts=>enemyRuntime.specialBlasts;
        private List<int> specialDeaths=>enemyRuntime.specialDeaths;
        private List<int> expiredHostileProjectiles=>enemyRuntime.expiredHostileProjectiles;
        private Dictionary<int,ArcadeProjectileRuntime> bullets=>weaponRuntime.bullets;
        private List<int> expiredBullets=>weaponRuntime.expiredBullets;
        private float fireClock {get=>weaponRuntime.fireClock;set=>weaponRuntime.fireClock=value;}
        private int fireSequence {get=>weaponRuntime.fireSequence;set=>weaponRuntime.fireSequence=value;}
        private int rifleFacingTarget {get=>weaponRuntime.rifleFacingTarget;set=>weaponRuntime.rifleFacingTarget=value;}
        private Vector2 dronePosition {get=>weaponRuntime.dronePosition;set=>weaponRuntime.dronePosition=value;}
        private Vector2 droneFacing {get=>weaponRuntime.droneFacing;set=>weaponRuntime.droneFacing=value;}
        private float droneFireClock {get=>weaponRuntime.droneFireClock;set=>weaponRuntime.droneFireClock=value;}
        private Dictionary<int,SurvivorWeaponRuntime.ModifierShot> modifierShots=>weaponRuntime.modifierShots;
        private List<ArcadeProjectileRuntime> pendingSplitShots=>weaponRuntime.pendingSplitShots;
        private List<(int Id,float Fraction)> modifierHits=>weaponRuntime.modifierHits;
        private List<int> blastCandidates=>weaponRuntime.blastCandidates;
        private List<SurvivorWeaponRuntime.ModifierBlast> modifierBlasts=>weaponRuntime.modifierBlasts;
        private int splitShotCount {get=>weaponRuntime.splitShotCount;set=>weaponRuntime.splitShotCount=value;}
        private float droneFlameElapsed {get=>weaponRuntime.droneFlameElapsed;set=>weaponRuntime.droneFlameElapsed=value;}
        private float droneFlameFraction {get=>weaponRuntime.droneFlameFraction;set=>weaponRuntime.droneFlameFraction=value;}
        private bool droneFlameEmitting {get=>weaponRuntime.droneFlameEmitting;set=>weaponRuntime.droneFlameEmitting=value;}
        private List<int> droneFlameCandidates=>weaponRuntime.droneFlameCandidates;
        private List<ArcadeEnemyRuntime> droneFlameTargets=>weaponRuntime.droneFlameTargets;
        private List<SurvivorWeaponRuntime.MolotovFlight> molotovFlights=>weaponRuntime.molotovFlights;
        private List<SurvivorWeaponRuntime.MolotovZone> molotovZones=>weaponRuntime.molotovZones;
        private List<int> molotovCandidates=>weaponRuntime.molotovCandidates;
        private float molotovClock {get=>weaponRuntime.molotovClock;set=>weaponRuntime.molotovClock=value;}
        private List<SurvivorWeaponRuntime.SlimeBottleFlight> slimeBottleFlights=>weaponRuntime.slimeBottleFlights;
        private List<SurvivorWeaponRuntime.SlimeBottleZone> slimeBottleZones=>weaponRuntime.slimeBottleZones;
        private List<int> slimeBottleCandidates=>weaponRuntime.slimeBottleCandidates;
        private float slimeBottleClock {get=>weaponRuntime.slimeBottleClock;set=>weaponRuntime.slimeBottleClock=value;}
        private List<int> missileTargets=>weaponRuntime.missileTargets;
        private List<int> missileNeighbors=>weaponRuntime.missileNeighbors;
        private float missileRetry {get=>weaponRuntime.missileRetry;set=>weaponRuntime.missileRetry=value;}
        private float missileAge {get=>weaponRuntime.missileAge;set=>weaponRuntime.missileAge=value;}
        private int missileSearchOffset {get=>weaponRuntime.missileSearchOffset;set=>weaponRuntime.missileSearchOffset=value;}
        private Vector2 missileImpact {get=>weaponRuntime.missileImpact;set=>weaponRuntime.missileImpact=value;}
        private SurvivorWeaponLevelDefinition armedMissile {get=>weaponRuntime.armedMissile;set=>weaponRuntime.armedMissile=value;}
        private Vector2 player, facing=Vector2.up;
        private float spawnClock,hurtClock;
        private int identity;
        private long runId;
        private bool ownsView,saved;
        /// <summary>入口确认完整战场后才提交；用于区分正常等待和开局后的场地丢失。</summary>
        private bool battlePrepared;
        /// <summary>本局测试刷怪开关；关闭时冻结近场与远场出生调度。</summary>
        private bool spawningEnabled = true;
        /// <summary>仅供测试指令偏移昼夜表现时钟，不改幸存计时和玩法规则。</summary>
        private double dayNightTimeOffset;
        // 菜单暂停独立于升级暂停，选择强化不能解除菜单暂停。
        private bool menuPaused;
        public SurvivorSystem(){enemyRuntime.BindTick(TickEnemies);weaponRuntime.BindTick(TickWeapons);}
        public string LastError {get;private set;}
        private SurvivorModel Model=>this.GetModel<SurvivorModel>();
        private SurvivorEconomySystem Economy=>this.GetSystem<SurvivorEconomySystem>();
        private SurvivorStatusEffectSystem StatusEffectOwner=>this.GetSystem<SurvivorStatusEffectSystem>();
        /// <summary>复用农场权威尺寸，不能退回旧竞技场的小边界。</summary>
        private ArcadeEarlyStageParameters Stage => catalog.EarlyStages.FirstOrDefault(x => x.ArenaConfigNumber == layout.ArenaConfigNumber);
        private float HalfWidth => Stage?.HalfWidth ?? catalog.Rule.ArenaHalfWidth;
        private float HalfHeight => Stage?.HalfHeight ?? catalog.Rule.ArenaHalfHeight;
        protected override void OnInit(){input=new PlayerInputCtrl();view=this.GetUtility<ISurvivorCombatViewPort>();LifeCycle.RegisterUpdate(Tick);}
        protected override void OnDeinit(){LifeCycle.UnregisterUpdate(Tick);Stop();input?.Dispose();}
        /// <summary>准备配置和独立结果文件；错误发生时拒绝进入地图。</summary>
        public bool TryPrepare(out string error)
        {
            error=null;
            try {
                var provider=this.GetUtility<IRuntimeConfigProvider>();
                if(!provider.TryGetSurvivor(out config,out error)||!provider.TryGetArcadeCatalog(out catalog,out error)||!provider.TryGetEnemy(config.EnemyId,out enemyConfig,out error))return false;
                StatusEffectOwner.Configure(config);
                pickupRuntime.Configure(config,catalog);
                if(!PrepareEnemyRoster(out error))return false;
                layout=config.Layout;
                weapon=catalog.Weapons.Single(x=>x.Id==config.WeaponId);
                var support=catalog.SupportVisuals.Single(x=>x.ProductId=="arcade.support.drone");
                droneVisual=new ArcadePowerupDefinition("survivor.drone",global::ArcadePowerupBehavior.Drone,support.ActiveVisualPrefabAddress,false,new Vector3(0,1.6f,0),0,0,0,0,0,0);
                // 经验模型由幸存者独立配置提供，不再借用金币掉落。
                obstacles=layout.Obstacles.Select(o=>new ArcadeObstacleDefinition(o.X,o.Y,o.HalfWidth,o.HalfHeight,o.BlocksProjectiles)).ToArray();
                // 幸存者场内爬出不再依赖场外入口；地图障碍仍以同一权威布局为准。
                store = new SurvivorResultFileStore(1, missionMode ? System.IO.Path.Combine(Application.persistentDataPath,"Mission") : null);
                if (!store.TryRead(out _, out error)) return false;
                if (!missionMode && !Economy.TryReadGold(out _, out error))
                {
                    // 默认角色同样校验钱包；表现层只接收稳定错误码，不暴露存档解析细节。
                    Log.Error($"[SurvivorSystem] 开局金币读取失败：{error}");
                    error = "wallet.read_failed";
                    return false;
                }
                return true;
            }catch(Exception ex){error=ex.Message;return false;}
        }
        /// <summary>地图已加载后创建本局；资源准备完成之前不推进时间。</summary>
        public bool TryStart(out string error)
        {
            if(Model.Active){error="幸存者局已经开始";return false;}
            if(this.GetModel<MapSceneModel>().Status.Value!=MapLoadStatus.Loaded){error="战场尚未加载完成";return false;}
            if(!TryPrepare(out error)||(!missionMode&&!Economy.TrySelectCharacter(Model.SelectedCharacter,out error)))return false;
            bool startingMission=missionMode;Stop();missionMode=startingMission;StatusEffectOwner.BeginRun();if(!missionMode&&!Economy.BeginRun(out error))return false;if(!missionMode)pickupRuntime.BeginRun();var m=Model;m.State=new SurvivorRunState(config.InitialExperienceThreshold,config.ExperienceThresholdGrowth,config.UpgradeRefreshes);
            m.Loadout=new SurvivorLoadout(config.WeaponSlots,"Rifle");EnsureRifleMagazine();
            m.Health=m.MaximumHealth=config.PlayerMaxHealth;m.Kills=0;m.Score=0;m.Result=null;m.Active=true;m.Paused=false;m.RunCharacter=missionMode?0:m.SelectedCharacter;if(missionMode)m.RunGold=0;
            runId=DateTime.UtcNow.Ticks;saved=false;menuPaused=false;identity=fireSequence=0;spawnClock=fireClock=hurtClock=0;dayNightTimeOffset=0;LastError=null;
            navigation=new SurvivorNavigation(HalfWidth,HalfHeight,catalog.Rule.EnemyContactRadius,obstacles);PrepareSizedNavigation();
            // 拾取可达场也属于入口准备，不能等首批尸潮生成时在活动帧冷建整张网格。
            pickupNavigation=new SurvivorNavigation(HalfWidth,HalfHeight,catalog.Rule.PlayerRadius,obstacles);
            player=Resolve(new Vector2(layout.SpawnX,layout.SpawnY),catalog.Rule.PlayerRadius);
            facing=Vector2.up;
            if(missionMode)BeginMission();
            dronePosition=player+new Vector2(catalog.Rule.Drone.OffsetX,catalog.Rule.Drone.OffsetZ);droneFacing=Vector2.up;droneFireClock=0;
            try{this.SendEvent<SurvivorCharacterApplyEvent>();ownsView=true;view.Begin(layout.ArenaConfigNumber,HalfWidth,HalfHeight,obstacles);view.BeginSurvivorDayNight();view.SetSurvivorEnvironment(config.EnvironmentPrefabAddress);view.SetRoundLayout(layout);view.SetPlayerWeapon(weapon);input.Enable();Publish();return true;}
            catch(Exception ex){Stop();error=ex.Message;return false;}
        }
        /// <summary>释放现场，不修改闯关进度；正常退出必须先结算。</summary>
        public void Stop(){spawningEnabled=true;dayNightTimeOffset=0;missionMode=false;mission=null;missionSupplies=null;ClearSpecialEnemies();ClearMolotov();ClearSlimeBottle();ClearSupport();ClearDroneFlame();ResetRecovery();battlePrepared=false;input?.Disable();if(ownsView)view?.End();ownsView=false;ClearModifiers();pickupRuntime.Stop();enemyRuntime.Stop();weaponRuntime.Stop();Model.Active=false;Model.Paused=false;Model.Loadout=null;Model.RifleRounds=Model.RifleCapacity=0;Model.RifleReloadRemaining=Model.RifleReloadDuration=0;Model.Choices=Array.Empty<int>();}

        /// <summary>允许在幸存者生存局暂停期间切换刷怪，离场后恢复默认。</summary>
        internal bool TrySetSpawningForTests(bool enabled, out string message)
        {
            if (missionMode || !battlePrepared || !Model.Active || Model.State == null || Model.State.Finished)
            {
                message = "请在已进入战场且尚未结算的幸存者生存局使用刷怪指令。";
                return false;
            }

            spawningEnabled = enabled;
            message = enabled ? "本局已恢复刷怪。" : "本局已暂停刷怪，场上的敌人会继续行动。";
            return true;
        }
        /// <summary>仅偏移昼夜画面时钟；幸存计时、攻击范围与刷怪进度仍使用权威局内时间。</summary>
        internal bool TrySetDayNightTimeForTests(int seconds, out string message)
        {
            if (missionMode || !battlePrepared || !Model.Active || Model.State == null || Model.State.Finished)
            {
                message = "请在已进入战场且尚未结算的幸存者生存局使用昼夜时间指令。";
                return false;
            }

            if (seconds < 0 || seconds > SurvivorDayNightRules.CycleSeconds)
            {
                message = "昼夜时间必须在 0 到 360 秒之间。";
                return false;
            }

            dayNightTimeOffset = seconds - Model.State.ElapsedSeconds;
            if (config != null && view != null)
            {
                view.SetSurvivorTime(Model.State.ElapsedSeconds + dayNightTimeOffset);
                ProjectVisibility();
            }
            message = $"昼夜画面时间已调整到 {seconds} 秒；生存计时与玩法规则未改变。";
            return true;
        }
        /// <summary>加载页释放之前复核完整战场；未准备好的现场不得交给玩家。</summary>
        public void ConfirmBattlePrepared()
        {
            if(!Model.Active||view==null||!view.IsActive||!view.IsRoundLayoutReady||!view.IsSurvivorMolotovReady||!string.IsNullOrEmpty(view.RoundLayoutLoadError??view.SurvivorMolotovLoadError))
                throw new InvalidOperationException(view?.RoundLayoutLoadError??view?.SurvivorMolotovLoadError??"幸存者战场尚未准备完成");
            view.SetPlayer(player,facing,true,false);
            if(view.TryGetPlayerPosition(out var initialPlayer))player=Resolve(initialPlayer,catalog.Rule.PlayerRadius);
            ProjectVisibility();
            view.TickSurvivorBuildingVisibility(0f);
            battlePrepared=true;
        }
        /// <summary>失败可以用同一结果重试，不覆盖本局统计。</summary>
        public bool TryFinish(out string error)
        {
            error=null;var m=Model;if(m.State==null){error="当前没有幸存者局";return false;}
            if(m.Result==null){m.State.Finish();m.Paused=true;input.Disable();m.Choices=Array.Empty<int>();m.Result=new SurvivorResultData{RunId=runId,Score=missionMode?m.Kills:0,Gold=m.RunGold,SurvivalSeconds=m.State.ElapsedSeconds,Kills=m.Kills,Level=m.State.Level,Outcome=m.Health<=0?"failed":missionMode&&mission!=null&&mission.Completed?"completed":"abandoned"};}
            if(!saved)saved=store.TrySave(m.Result,out error);LastError=error;Publish();return saved;
        }
        /// <summary>返回当前等级及下一等级的累计加成，只读查询供强化卡片展示。</summary>
        public bool TryGetUpgradeDetails(int id,out int level,out double currentBonus,out double nextBonus,out bool percentage)
        {
            level=0;currentBonus=nextBonus=0;percentage=false;
            if(config==null || Model.State==null || id<1 || id>config.Upgrades.Count)return false;
            var definition=config.Upgrades[id-1];level=Model.State.UpgradeLevel(id);
            currentBonus=definition.BonusAtLevel(level);nextBonus=definition.BonusAtLevel(level+1);
            percentage=definition.Kind=="Damage" || definition.Kind=="FireRate" || definition.Kind=="MoveSpeed";
            return true;
        }
        /// <summary>拾取强化卡读取实际半径及下一层半径，与战斗拾取判定使用同一基础值和累计加成。</summary>
        public bool TryGetPickupUpgradeDetails(int id,out double currentRadius,out double nextRadius)
        {
            currentRadius=nextRadius=0;
            if(!TryGetUpgradeDetails(id,out _,out var currentBonus,out var nextBonus,out _)||config.Upgrades[id-1].Kind!="Pickup")return false;
            currentRadius=config.PickupRadius+Bonus("Pickup");nextRadius=currentRadius+nextBonus-currentBonus;return true;
        }
        /// <summary>标题只以当前快照的稳定类型寻址，不依赖表行顺序。</summary>
        public bool TryGetUpgradeKind(int id,out string kind)
        {kind=null;if(config==null||id<1||id>config.Upgrades.Count)return false;kind=config.Upgrades[id-1].Kind;return true;}
        /// <summary>速度卡读取与实际移动相同的基础速度和加成。</summary>
        public bool TryGetMoveSpeedUpgradeDetails(int id,out double current,out double next)
        {current=next=0;if(!TryGetUpgradeDetails(id,out _,out var before,out var after,out _)||config.Upgrades[id-1].Kind!="MoveSpeed")return false;current=config.PlayerMoveSpeed*(1+before);next=config.PlayerMoveSpeed*(1+after);return true;}

        /// <summary>武器卡片读当前及下一等级，未获取时当前参数为空。</summary>
        public bool TryGetWeaponUpgrade(int id,out string kind,out int level,out SurvivorWeaponLevelDefinition current,out SurvivorWeaponLevelDefinition next)
        {
            kind=null;level=0;current=next=null;
            if(config==null||Model.Loadout==null||id<1||id>config.Upgrades.Count||!config.Upgrades[id-1].IsWeapon)return false;
            kind=config.Upgrades[id-1].Kind;level=Model.Loadout.LevelOf(kind);
            if(!Model.Loadout.CanUpgrade(kind,config.MaximumWeaponLevel(kind)))return false;
            current=level>0?config.WeaponLevel(kind,level):null;next=config.WeaponLevel(kind,level+1);return true;
        }
        /// <summary>菜单暂停不清空升级队列，恢复时仍先完成升级。</summary>
        public void SetPaused(bool paused){if(!Model.Active||Model.State.Finished)return;menuPaused=paused;Model.Paused=paused||Model.State.PendingChoices>0;Publish();}
        public bool Choose(int revision,int upgradeId)
        {
            var m=Model;if(!m.Active||config==null||upgradeId<1||upgradeId>config.Upgrades.Count)return false;
            var definition=config.Upgrades[upgradeId-1];
            // 停用项即使收到旧选择请求也不能再获得。
            if(definition.Weight<=0||!CanChooseRoute(definition)||!CanChooseModifier(definition,upgradeId))return false;
            if(definition.IsWeapon&&(m.Loadout==null||!m.Loadout.CanUpgrade(definition.Kind,config.MaximumWeaponLevel(definition.Kind))))return false;
            if(!m.State.Choose(revision,upgradeId))return false;
            if(definition.IsWeapon)
            {
                // 首次获取从当前玩家身边出现；升级不重置正在飞行的无人机。
                if(definition.Kind=="Drone"&&m.Loadout.LevelOf("Drone")==0){dronePosition=player+new Vector2(catalog.Rule.Drone.OffsetX,catalog.Rule.Drone.OffsetZ);droneFacing=facing;droneFireClock=0;}
                m.Loadout.TryUpgrade(definition.Kind,config.MaximumWeaponLevel(definition.Kind));
            }
            if(definition.Kind=="GlobalPickup"){EnsurePickupRuntimeConfigured();pickupRuntime.ActivateGlobalPickup(m.State.ElapsedSeconds,definition.ActivationDelaySeconds);}
            if(definition.Kind=="DroneFlame")m.DroneFlameUpgrade=definition;
            if(definition.IsRecovery&&m.State.UpgradeLevel(upgradeId)==1)ResetRecovery();
            UpdateRifleCapacity();int maximum=config.PlayerMaxHealth+(int)Bonus("Health");m.Health+=maximum-m.MaximumHealth;m.MaximumHealth=maximum;Offer();Publish();return true;
        }
        private double Bonus(string kind){double value=0;for(int i=0;i<config.Upgrades.Count;i++)if(config.Upgrades[i].Kind==kind)value+=config.Upgrades[i].BonusAtLevel(Model.State.UpgradeLevel(i+1));return value;}
        /// <summary>幸存者抽卡按实际选中次数降权；统一放大十倍，保留半点权重的精度。</summary>
        private int UpgradeDrawWeight(int id)
        {
            int weight=config.Upgrades[id-1].Weight;
            if(missionMode)return weight;
            int chosen=Model.State.UpgradeLevel(id);
            return weight*(chosen<2?10:chosen==2?9:8);
        }
        /// <summary>已有武器只提供升级，满槽/满级过滤；首次选择保底无人机。</summary>
        private void Offer()
        {
            var m=Model;var ids=EligibleUpgradeIds();
            int preferred=m.State.ChoiceRevision==0?ids.FirstOrDefault(id=>config.Upgrades[id-1].Kind=="Drone"&&m.Loadout.LevelOf("Drone")==0):0;
            m.Choices=m.State.OfferWeighted(ids,ids.Select(UpgradeDrawWeight).ToArray(),unchecked((int)runId+m.State.ChoiceRevision),preferred);
            m.Paused=menuPaused||m.State.PendingChoices>0;
        }
        /// <summary>初次候选与逐卡刷新统一使用武器归属、互斥、启用和满级过滤。</summary>
        private int[] EligibleUpgradeIds()
        {
            var m=Model;return Enumerable.Range(1,config.Upgrades.Count).Where(id=>{
                var u=config.Upgrades[id-1];return u.Weight>0 && CanChooseRoute(u) && CanChooseModifier(u,id) && (u.IsWeapon?m.Loadout!=null&&m.Loadout.CanUpgrade(u.Kind,config.MaximumWeaponLevel(u.Kind)):u.MaxLevel==0||m.State.UpgradeLevel(id)<u.MaxLevel);
            }).ToArray();
        }
        /// <summary>界面查询单卡是否存在合法替代项；不改变候选与次数。</summary>
        public bool CanRefreshUpgrade(int revision,int slot)
        {
            if(!Model.Active||Model.State==null||config==null)return false;
            var ids=EligibleUpgradeIds();return Model.State.CanRefresh(revision,slot,ids,ids.Select(UpgradeDrawWeight).ToArray());
        }
        /// <summary>仅替换指定槽位，失败不扣次数；成功同步快照，仍保持升级及菜单暂停。</summary>
        public bool RefreshUpgrade(int revision,int slot)
        {
            var m=Model;if(!m.Active||m.State==null||config==null)return false;
            var ids=EligibleUpgradeIds();
            if(!m.State.TryRefresh(revision,slot,ids,ids.Select(UpgradeDrawWeight).ToArray(),unchecked((int)runId+m.State.ChoiceRevision+7919)))return false;
            Offer();Publish();return true;
        }
        /// <summary>将角色中心限制在战场内，并沿最短方向推出矩形障碍。</summary>
        private Vector2 Resolve(Vector2 position, float radius) =>
            ResolvePosition(position, radius, HalfWidth, HalfHeight, obstacles);

        internal static Vector2 ResolvePosition(Vector2 position, float radius, float halfWidth, float halfHeight,
            IReadOnlyList<ArcadeObstacleDefinition> obstacles)
        {
            float horizontal = halfWidth - radius;
            float vertical = halfHeight - radius;
            Vector2 Clamp(Vector2 point) => new Vector2(
                Mathf.Clamp(point.x, -horizontal, horizontal),
                Mathf.Clamp(point.y, -vertical, vertical));

            var result = Clamp(position);
            if (obstacles == null) return result;
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (var obstacle in obstacles)
                {
                    var half = obstacle.HalfExtents + Vector2.one * radius;
                    var local = result - obstacle.Center;
                    if (Mathf.Abs(local.x) >= half.x || Mathf.Abs(local.y) >= half.y) continue;
                    float pushX = half.x - Mathf.Abs(local.x);
                    float pushY = half.y - Mathf.Abs(local.y);
                    if (pushX <= pushY)
                        result.x = obstacle.Center.x + (local.x < 0f ? -half.x : half.x);
                    else
                        result.y = obstacle.Center.y + (local.y < 0f ? -half.y : half.y);
                    result = Clamp(result);
                }
            }
            return result;
        }
        /// <summary>将权威换弹计时投影到既有角色进度圈与动作；暂停只重绘，不推进计时。</summary>
        private void Publish()
        {
            var m=Model;
            bool reloading=m.Active&&m.State!=null&&!m.State.Finished&&m.RifleReloadRemaining>0&&m.RifleReloadDuration>0;
            view?.SetPlayerReload(reloading,reloading?Mathf.Clamp01(1-m.RifleReloadRemaining/m.RifleReloadDuration):0f);
            // 余弹改由底部武器图标外圈显示，隐藏重复的头顶数字；换弹动作与进度仍保留。
            view?.SetPlayerAmmo(false,m.RifleRounds,m.RifleCapacity);
            this.SendEvent<SurvivorChangedEvent>();
        }
        /// <summary>暂停时不推进敌人、子弹、刷怪或升级时钟。</summary>
        private void Tick()
            => TickFrame(Time.deltaTime);

        /// <summary>按本帧实际时间推进；单独接收时间以便在非运行态准确验证移动及暂停规则。</summary>
        private void TickFrame(float frameSeconds)
        {
            using var sample=SurvivorFrameMarker.Auto();
            var m=Model;if(!m.Active||m.State.Finished)return;
            if(battlePrepared&&(!view.IsActive||!view.IsRoundLayoutReady||!view.IsSurvivorMolotovReady||!string.IsNullOrEmpty(view.RoundLayoutLoadError??view.SurvivorMolotovLoadError)))
            {
                // 已交接场地失效不能永久静默等待，也不把加载故障保存为一局结算。
                if(string.IsNullOrEmpty(LastError))
                {
                    LastError=view.RoundLayoutLoadError??view.SurvivorMolotovLoadError??"幸存者战场已失效，请返回主菜单重新进入";
                    m.Paused=true;input.Disable();Publish();
                }
                return;
            }
            if(!string.IsNullOrEmpty(view.RoundLayoutLoadError)){if(LastError!=view.RoundLayoutLoadError){LastError=view.RoundLayoutLoadError;m.Paused=true;Publish();}return;}
            if(!view.IsRoundLayoutReady||!view.IsSurvivorMolotovReady||m.Paused||this.GetModel<AppStateModel>().CurrentState.Value!=AppState.Playing||UIHelper.HasUIOpen)return;
            if(frameSeconds<=0)return;
            recoveryDamagedThisFrame=false;var previousPlayer=player;
            float dt=Mathf.Min(frameSeconds,.05f);view.TickPlayerFeedback(dt);m.State.Advance(dt,false);view.SetSurvivorTime(m.State.ElapsedSeconds+dayNightTimeOffset);weaponRuntime.AdvanceFrameClock(dt);hurtClock-=dt;
            if (missionMode || spawningEnabled) spawnClock -= dt;
            var movement=input.MoveInput*(float)(config.PlayerMoveSpeed*(1+Bonus("MoveSpeed")))*dt;
            if(movement.sqrMagnitude>0)player=Resolve(player+movement*ContactMoveMultiplier(),catalog.Rule.PlayerRadius);
            view.SetPlayer(player,facing,true,hurtClock>0);
            if(view.TryGetPlayerPosition(out var actualPlayer))player=Resolve(actualPlayer,catalog.Rule.PlayerRadius);
            ProjectVisibility();
            view.TickSurvivorBuildingVisibility(dt);
            if(navigation==null)navigation=new SurvivorNavigation(HalfWidth,HalfHeight,catalog.Rule.EnemyContactRadius,obstacles);
            navigation.SetTarget(player);
            if (!missionMode && spawningEnabled)
            {
                bool usesHorde = TickHorde(dt);
                if (m.Paused) return;
                if (spawnClock <= 0f)
                {
                    if (!usesHorde || ++nearbySpawnSequence % config.HordeNearEvery == 0) Spawn();
                    if (m.Paused) return;
                    spawnClock = SurvivorCombatRules.SpawnInterval(m.State.ElapsedSeconds, config.SpawnIntervalSeconds,
                        config.MinimumSpawnIntervalSeconds, config.SpawnIntervalReductionPerMinute);
                }
            }
            AdvanceStatusEffects(dt);AdvanceEnchantments(dt);enemyRuntime.Tick(dt);AdvanceHostileProjectiles(dt);RebuildHordeSpatial();
            weaponRuntime.Tick(dt);
            EnsurePickupRuntimeConfigured();
            bool collectAll=pickupRuntime.AdvanceGlobalPickup(m.State.ElapsedSeconds,identity);
            TickExperienceDrops(collectAll);
            AdvanceRecovery(dt,input.MoveInput.sqrMagnitude>.0001f||(player-previousPlayer).sqrMagnitude>.000001f);
            TickGold(dt);Offer();view.SetPlayerCombatState(facing,hurtClock>0);view.SetPlayerHealth(m.Health,m.MaximumHealth);
            if(!SyncEnemyPresentations())return;
            foreach(var b in bullets.Values)
                if(b.SourceWeaponId=="survivor.drone")view.SetDroneProjectile(b.Id,b.Position,b.Velocity.normalized,weapon.ProjectileVisualResourceName,droneVisual.VisualOffset.y);
                else view.SetProjectile(b.Id,false,b.Position,b.Velocity.normalized,weapon.ProjectileVisualResourceName,!IsSplitProjectile(b.Id));
            pickupRuntime.PresentExperienceDrops(view,config.ExperienceVisualPrefabAddress);
            if(m.Health<=0)TryFinish(out _);else {if(missionMode)TickMission(dt);Publish();}
        }

        /// <summary>在直接调用测试入口时同步注入配置；正常开局由TryPrepare绑定一次。</summary>
        private void EnsurePickupRuntimeConfigured(){if(config!=null&&catalog!=null)pickupRuntime.Configure(config,catalog);}

        /// <summary>直接规则入口与异步开局共用经验证的状态效果配置。</summary>
        private void EnsureStatusEffectConfiguration(){if(config!=null&&!StatusEffectOwner.IsConfigured)StatusEffectOwner.Configure(config);}

        /// <summary>出生值由状态系统保留，供效果投影和金币规则查询。</summary>
        private void TrackStatusTarget(ArcadeEnemyRuntime enemy){EnsureStatusEffectConfiguration();StatusEffectOwner.TrackTarget(enemy.Id,enemy.MaxHealth,enemy.Speed);}

        /// <summary>周期伤害回到唯一敌人伤害与死亡事务。</summary>
        void ISurvivorStatusEffectDamageSink.ApplyStatusEffectDamage(int targetId,int damage)
        {if(enemies.TryGetValue(targetId,out var enemy))ApplyModifierDamage(enemy,damage);}

        /// <summary>按原战斗帧阶段更新经验掉落，不创建额外系统回调。</summary>
        private void TickExperienceDrops(bool collectAll)
        {
            EnsurePickupRuntimeConfigured();
            pickupRuntime.TickExperienceDrops(collectAll,player,config.PickupRadius+Bonus("Pickup"),Model.State,view);
        }

        /// <summary>按原战斗帧次序推进所有武器，不为单种武器注册独立回调。</summary>
        private void TickWeapons(float dt)
        {
            AdvanceModifierEffects(dt);AdvanceRifleReload(dt);Fire();
            TickDrone(dt);TickMolotov(dt);TickSlimeBottle(dt);TickSupport(dt);AdvanceBullets(dt);
        }
        /// <summary>从玩家所在可达地面爬出，不限制存活数量；没有安全落点时等待下一次刷新。</summary>
        private void Spawn()=>SpawnEnemy(null);
        // 任务可指定敌人；普通生存继续按原有权重选取。
        private void SpawnEnemy(SurvivorEnemyDefinition missionChoice)
        {
            if(enemyRoster==null&&!PrepareEnemyRoster(out var rosterError)){LastError=rosterError;Model.Paused=true;input.Disable();Publish();return;}
            var choice=missionChoice??enemyRoster.Select(Model.State.ElapsedSeconds,(float)Math.Min(enemyRandom.NextDouble(),.99999994));
            var selected=enemyConfigs[choice.EnemyId];
            float radius=catalog.Rule.EnemyContactRadius*choice.BodyRadiusMultiplier;
            if(!TryGroundSpawn(radius,out var groundEntry))return;
            {
                var position=SurvivorGroundEntryRules.Position(groundEntry);
                // 倍率乘积先取最近整数，避免0.9的浮点误差把90血截成89。
                double minutes=Model.State.ElapsedSeconds/60;int health=(int)Math.Min(int.MaxValue,Math.Round(selected.MaxHP*choice.HealthMultiplier*(1+minutes*config.EnemyHealthGrowthPerMinute),MidpointRounding.AwayFromZero));
                var e=new ArcadeEnemyRuntime{Id=++identity,ConfigId=choice.EnemyId,AttackKind=selected.AttackKind,Position=position,GroundEntry=groundEntry,Health=health,MaxHealth=health,Damage=(int)Math.Min(int.MaxValue,selected.AttackDamage*choice.DamageMultiplier*(1+minutes*config.EnemyDamageGrowthPerMinute)),Speed=selected.MoveSpeed*choice.SpeedMultiplier*(float)(1+minutes*config.EnemySpeedGrowthPerMinute)};enemies.Add(e.Id,e);TrackStatusTarget(e);
            }
        }
        /// <summary>只对画面内、射程内无遮挡的最近目标发射，弹丸保留发射时伤害。</summary>
        private void Fire()
        {
            if(fireClock>0){UpdateFacingBetweenRifleShots();return;}
            EnsureHordeSpatial();
            var level=config.WeaponLevel("Rifle",Model.Loadout.LevelOf("Rifle"));
            float range=Mathf.Min(CurrentAimRange,level.Range);enemySpatial.QueryCircle(player.x,player.y,range,enemyCandidates);
            long target=0;float nearest=range*range;
            foreach(int id in enemyCandidates)
            {
                if(!enemies.TryGetValue(id,out var e)||e.Health<=0)continue;float distance=(e.Position-player).sqrMagnitude;
                if(distance>nearest||!CanSeeTarget(e.Position)||Blocked(player,e.Position)||!CanAimGroundBody(e,player,.75f))continue;
                if(distance==nearest&&target!=0&&id>target)continue;target=id;nearest=distance;
            }
            EnsureRifleMagazine();
            if(target==0||Model.RifleReloadRemaining>0||Model.RifleRounds<=0||!CanFirePrimary()){FaceMovementWhenNotFiring();return;}
            rifleFacingTarget=(int)target;
            var aim=enemies[rifleFacingTarget].Position-player;
            if(aim.sqrMagnitude>.0001f)facing=aim.normalized;
            fireClock=level.FireIntervalSeconds/(float)(1+Bonus("FireRate"));
            ShootRifleVolley(level);view.SetPlayerFireSequence(++fireSequence,fireClock);
        }
        /// <summary>冷却只检查上次目标；失去射程、视线、生命或可用弹药立即恢复移动朝向。</summary>
        private void UpdateFacingBetweenRifleShots()
        {
            if(rifleFacingTarget!=0&&Model.RifleReloadRemaining<=0&&Model.RifleRounds>0&&
                enemies.TryGetValue(rifleFacingTarget,out var enemy)&&enemy.Health>0){
                float range=Mathf.Min(CurrentAimRange,config.WeaponLevel("Rifle",Model.Loadout.LevelOf("Rifle")).Range);
                var direction=enemy.Position-player;
                if(direction.sqrMagnitude<=range*range&&CanSeeTarget(enemy.Position)&&!Blocked(player,enemy.Position)&&CanAimGroundBody(enemy,player,.75f)){
                    if(direction.sqrMagnitude>.0001f)facing=direction.normalized;
                    return;
                }
            }
            FaceMovementWhenNotFiring();
        }
        /// <summary>无有效射击时跟随移动输入，松开输入保留最后朝向；不新增位移或消耗弹药。</summary>
        private void FaceMovementWhenNotFiring()
        {
            rifleFacingTarget=0;var movement=input.MoveInput;
            if(movement.sqrMagnitude>.0001f)facing=movement.normalized;
        }
        /// <summary>常驻无人机优先保护玩家附近目标；升级暂停和结算时此入口不执行。</summary>
        private void TickDrone(float dt)
        {
            int levelNumber=Model.Loadout?.LevelOf("Drone")??0;if(levelNumber==0)return;
            EnsureHordeSpatial();
            var level=config.WeaponLevel("Drone",levelNumber);droneFireClock-=dt;
            dronePosition=Vector2.Lerp(dronePosition,player+new Vector2(catalog.Rule.Drone.OffsetX,catalog.Rule.Drone.OffsetZ),1-Mathf.Exp(-12*dt));
            if(Model.DroneFlameUpgraded)
            {
                TickDroneFlame(dt,level,Model.DroneFlameUpgrade);
                view.SetDrone(1,droneVisual,dronePosition,droneFacing,(int)ArcadeDronePhase.Following,1);
                view.SetDroneFlame(true,dronePosition,droneFacing,droneFlameEmitting,dt);
                return;
            }
            enemySpatial.QueryCircle(dronePosition.x,dronePosition.y,level.Range,enemyCandidates);
            ArcadeEnemyRuntime target=null;float nearest=float.MaxValue;
            foreach(int id in enemyCandidates)
            {
                if(!enemies.TryGetValue(id,out var e)||e.Health<=0||!CanSeeTarget(e.Position)||Blocked(dronePosition,e.Position)||!CanAimGroundBody(e,dronePosition,droneVisual.VisualOffset.y))continue;
                float distance=(e.Position-player).sqrMagnitude;if(distance<nearest||(distance==nearest&&(target==null||id<target.Id))){target=e;nearest=distance;}
            }
            if(target!=null){droneFacing=(target.Position-dronePosition).normalized;if(droneFireClock<=0&&CanFirePrimary()){Shoot(dronePosition,droneFacing,level,"Drone");droneFireClock=level.FireIntervalSeconds/(float)(1+Bonus("FireRate"));}}
            view.SetDrone(1,droneVisual,dronePosition,droneFacing,(int)ArcadeDronePhase.Following,1);
        }
        /// <summary>全部武器共享弹丸预算及命中入口，弹丸保留发射时伤害。</summary>
        private void Shoot(Vector2 origin,Vector2 direction,SurvivorWeaponLevelDefinition level,string kind)
        {
            var b=new ArcadeProjectileRuntime{Id=++identity,Position=origin,Velocity=direction*level.ProjectileSpeed,Damage=(int)Math.Min(int.MaxValue,level.Damage*(1+Bonus("Damage"))),RemainingSeconds=level.ProjectileLifetimeSeconds,SourceWeaponId=kind=="Drone"?"survivor.drone":config.WeaponId};bullets.Add(b.Id,b);SnapshotModifiers(b,kind);
        }
        /// <summary>先排除无关障碍，再沿用原0.1米采样判断，保持墙体阻挡规则。</summary>
        private bool Blocked(Vector2 from, Vector2 to)
        {
            int steps = Math.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / .1f));
            // Lerp的末点可能因浮点运算与to略有差异；同时包含实际采样末点，避免边缘漏判。
            var sampledEnd = Vector2.Lerp(from, to, 1f);
            float minX = Mathf.Min(from.x, Mathf.Min(to.x, sampledEnd.x));
            float maxX = Mathf.Max(from.x, Mathf.Max(to.x, sampledEnd.x));
            float minY = Mathf.Min(from.y, Mathf.Min(to.y, sampledEnd.y));
            float maxY = Mathf.Max(from.y, Mathf.Max(to.y, sampledEnd.y));
            foreach (var obstacle in obstacles)
            {
                if (!obstacle.BlocksProjectiles) continue;
                // 用原Abs差值比较，不改写成center±half，保留边界舍入和包含端点的语义。
                if ((minX > obstacle.Center.x && Mathf.Abs(minX - obstacle.Center.x) > obstacle.HalfExtents.x) ||
                    (maxX < obstacle.Center.x && Mathf.Abs(maxX - obstacle.Center.x) > obstacle.HalfExtents.x) ||
                    (minY > obstacle.Center.y && Mathf.Abs(minY - obstacle.Center.y) > obstacle.HalfExtents.y) ||
                    (maxY < obstacle.Center.y && Mathf.Abs(maxY - obstacle.Center.y) > obstacle.HalfExtents.y)) continue;
                for (int i = 0; i <= steps; i++)
                {
                    var point = Vector2.Lerp(from, to, (float)i / steps);
                    if (Mathf.Abs(point.x - obstacle.Center.x) <= obstacle.HalfExtents.x &&
                        Mathf.Abs(point.y - obstacle.Center.y) <= obstacle.HalfExtents.y) return true;
                }
            }
            return false;
        }
        /// <summary>亮区与主角攻击边界来自同一份实时规则。</summary>
        private float CurrentAimRange=>SurvivorDayNightRules.Range(config.AimRange,config.NightAimRange,Model.State.ElapsedSeconds);
        /// <summary>使用投影后的实际玩家位置同步照明中心。</summary>
        private void ProjectVisibility()
        {
            view?.SetSurvivorVisibility(SurvivorDayNightRules.NightWeight(Model.State.ElapsedSeconds+dayNightTimeOffset),CurrentAimRange,player);
        }
        /// <summary>自动索敌只在俯视画面和角色视线同时可达时选择目标。</summary>
        private bool CanSeeTarget(Vector2 position) => view.IsArenaTargetVisible(position) && view.IsSurvivorPointVisible(position);
        /// <summary>敌人中心和在途弹丸必须处于当前主角亮区内。</summary>
        private bool InsidePlayerVisibility(Vector2 position)=>(position-player).sqrMagnitude<=CurrentAimRange*CurrentAimRange;
        /// <summary>强化弹结算由同一权威分部完成，不引入第二套命中来源。</summary>
        private void AdvanceBullets(float dt)=>AdvanceModifierBullets(dt);
    }
}
