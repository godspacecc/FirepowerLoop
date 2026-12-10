using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者武器射击、改装、弹丸和区域效果的唯一规则所有者。</summary>
    public sealed partial class SurvivorWeaponSystem : AbstractSystem
    {
        private SurvivorConfiguration config;
        private ArcadeConfigCatalogDefinition catalog;
        private ArcadeWeaponDefinition weapon;
        private ArcadePowerupDefinition droneVisual;
        private ArcadeObstacleDefinition[] obstacles;
        private ISurvivorCombatViewPort view;

        private SurvivorModel Model=>this.GetModel<SurvivorModel>();
        private SurvivorUpgradeModel Upgrades=>this.GetModel<SurvivorUpgradeModel>();
        private SurvivorWeaponModel State=>this.GetModel<SurvivorWeaponModel>();
        private SurvivorEnemySystem EnemyOwner=>this.GetSystem<SurvivorEnemySystem>();
        private SurvivorStatusEffectSystem StatusEffectOwner=>this.GetSystem<SurvivorStatusEffectSystem>();
        internal ArcadeWeaponDefinition PrimaryWeapon=>weapon;
        private Dictionary<int,ArcadeProjectileRuntime> bullets=>State.bullets;
        private List<int> expiredBullets=>State.expiredBullets;
        private List<int> targetCandidates=>State.targetCandidates;
        private List<int> segmentCandidates=>State.segmentCandidates;
        private float fireClock {get=>State.fireClock;set=>State.fireClock=value;}
        private int fireSequence {get=>State.fireSequence;set=>State.fireSequence=value;}
        private int rifleFacingTarget {get=>State.rifleFacingTarget;set=>State.rifleFacingTarget=value;}
        private Vector2 player {get=>Model.PlayerPosition;set=>Model.PlayerPosition=value;}
        private Vector2 facing {get=>Model.PlayerFacing;set=>Model.PlayerFacing=value;}
        private Vector2 dronePosition {get=>State.dronePosition;set=>State.dronePosition=value;}
        private Vector2 droneFacing {get=>State.droneFacing;set=>State.droneFacing=value;}
        private float droneFireClock {get=>State.droneFireClock;set=>State.droneFireClock=value;}
        private Dictionary<int,SurvivorWeaponModel.ModifierShot> modifierShots=>State.modifierShots;
        private List<ArcadeProjectileRuntime> pendingSplitShots=>State.pendingSplitShots;
        private List<(int Id,float Fraction)> modifierHits=>State.modifierHits;
        private List<int> blastCandidates=>State.blastCandidates;
        private List<SurvivorWeaponModel.ModifierBlast> modifierBlasts=>State.modifierBlasts;
        private int splitShotCount {get=>State.splitShotCount;set=>State.splitShotCount=value;}
        private float droneFlameElapsed {get=>State.droneFlameElapsed;set=>State.droneFlameElapsed=value;}
        private float droneFlameFraction {get=>State.droneFlameFraction;set=>State.droneFlameFraction=value;}
        private bool droneFlameEmitting {get=>State.droneFlameEmitting;set=>State.droneFlameEmitting=value;}
        private List<int> droneFlameCandidates=>State.droneFlameCandidates;
        private List<int> droneFlameTargets=>State.droneFlameTargets;
        private List<SurvivorWeaponModel.MolotovFlight> molotovFlights=>State.molotovFlights;
        private List<SurvivorWeaponModel.MolotovZone> molotovZones=>State.molotovZones;
        private List<int> molotovCandidates=>State.molotovCandidates;
        private float molotovClock {get=>State.molotovClock;set=>State.molotovClock=value;}
        private List<SurvivorWeaponModel.SlimeBottleFlight> slimeBottleFlights=>State.slimeBottleFlights;
        private List<SurvivorWeaponModel.SlimeBottleZone> slimeBottleZones=>State.slimeBottleZones;
        private List<int> slimeBottleCandidates=>State.slimeBottleCandidates;
        private float slimeBottleClock {get=>State.slimeBottleClock;set=>State.slimeBottleClock=value;}
        private List<int> missileTargets=>State.missileTargets;
        private List<int> missileNeighbors=>State.missileNeighbors;
        private float missileRetry {get=>State.missileRetry;set=>State.missileRetry=value;}
        private float missileAge {get=>State.missileAge;set=>State.missileAge=value;}
        private int missileSearchOffset {get=>State.missileSearchOffset;set=>State.missileSearchOffset=value;}
        private Vector2 missileImpact {get=>State.missileImpact;set=>State.missileImpact=value;}
        private SurvivorWeaponLevelDefinition armedMissile {get=>State.armedMissile;set=>State.armedMissile=value;}

        protected override void OnInit() { }
        protected override void OnDeinit()=>Stop();

        /// <summary>绑定本局已校验武器配置、障碍与表现端口；武器系统不自行注册帧回调。</summary>
        public void Configure(SurvivorConfiguration survivor,ArcadeConfigCatalogDefinition arcade,
            ArcadeWeaponDefinition primaryWeapon,ArcadePowerupDefinition dronePresentation,
            ArcadeObstacleDefinition[] arenaObstacles,ISurvivorCombatViewPort combatView)
        {
            config=survivor;
            catalog=arcade;
            weapon=primaryWeapon;
            droneVisual=dronePresentation;
            obstacles=arenaObstacles??System.Array.Empty<ArcadeObstacleDefinition>();
            view=combatView;
        }

        /// <summary>武器卡读取当前与下一级效果，配置仍从统一 Survivor 配置读取。</summary>
        public bool TryGetUpgradeDetails(int id,out int level,out double currentBonus,out double nextBonus,out bool percentage)
        {
            level=0;currentBonus=nextBonus=0;percentage=false;
            if(config==null||Model.State==null||id<1||id>config.Upgrades.Count)return false;
            var definition=config.Upgrades[id-1];level=Upgrades.LevelOf(id);
            currentBonus=definition.BonusAtLevel(level);nextBonus=definition.BonusAtLevel(level+1);
            percentage=definition.Kind=="Damage"||definition.Kind=="FireRate"||definition.Kind=="MoveSpeed";
            return true;
        }

        /// <summary>读取武器当前与下一等级快照；未拥有时 current 为空。</summary>
        public bool TryGetWeaponUpgrade(int id,out string kind,out int level,out SurvivorWeaponLevelDefinition current,out SurvivorWeaponLevelDefinition next)
        {
            kind=null;level=0;current=next=null;
            if(config==null||Model.Loadout==null||id<1||id>config.Upgrades.Count||!config.Upgrades[id-1].IsWeapon)return false;
            kind=config.Upgrades[id-1].Kind;level=Model.Loadout.LevelOf(kind);
            if(!Model.Loadout.CanUpgrade(kind,config.MaximumWeaponLevel(kind)))return false;
            current=level>0?config.WeaponLevel(kind,level):null;
            next=config.WeaponLevel(kind,level+1);
            return true;
        }

        /// <summary>新局把常驻无人机放回玩家偏移点并清零其独立攻击计时。</summary>
        internal void BeginRun(Vector2 playerPosition,Vector2 playerFacing)
        {
            State.dronePosition=playerPosition+new Vector2(catalog.Rule.Drone.OffsetX,catalog.Rule.Drone.OffsetZ);
            State.droneFacing=playerFacing.sqrMagnitude>.0001f?playerFacing.normalized:Vector2.up;
            State.droneFireClock=0;
        }

        /// <summary>首次取得无人机时从玩家位置部署，不复用此前未装备的漂移位置。</summary>
        internal void ResetDronePosition(Vector2 playerPosition,Vector2 playerFacing)
        {
            State.dronePosition=playerPosition+new Vector2(catalog.Rule.Drone.OffsetX,catalog.Rule.Drone.OffsetZ);
            State.droneFacing=playerFacing.sqrMagnitude>.0001f?playerFacing.normalized:Vector2.up;
            State.droneFireClock=0;
        }

        /// <summary>退出本局时清除弹丸、强化快照、冷却和区域状态。</summary>
        public void Stop()
        {
            ClearMolotov();
            ClearSlimeBottle();
            ClearSupport();
            ClearDroneFlame();
            ClearModifiers();
            State.Stop();
        }

        /// <summary>减速由粘液区域规则查询；区域实际伤害与投影同属此 System。</summary>
    }
}
