using System;
using System.Collections.Generic;
using System.Linq;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;
namespace Game
{
    /// <summary>独立幸存者战斗权威；不进入闯关节点和存档事务。</summary>
    public sealed partial class SurvivorSystem : AbstractSystem
    {
        private static readonly Unity.Profiling.ProfilerMarker SurvivorFrameMarker=new Unity.Profiling.ProfilerMarker(Unity.Profiling.ProfilerCategory.Scripts,"FirepowerLoop.Survivor.Frame");
        // 本局依赖及运行实体只由本系统创建和释放。
        private SurvivorConfiguration config;
        private ArcadeConfigCatalogDefinition catalog;
        private ArcadeRoundLayoutParameters layout;
        private EnemyConfigDefinition enemyConfig;
        private ArcadeObstacleDefinition[] obstacles;
        private ISurvivorCombatViewPort view;
        private PlayerInputCtrl input;
        private SurvivorResultFileStore store;
        /// <summary>拾取阶段委托给独立注册的拾取规则系统。</summary>
        private Vector2 player {get=>Model.PlayerPosition;set=>Model.PlayerPosition=value;}
        private Vector2 facing {get=>Model.PlayerFacing;set=>Model.PlayerFacing=value;}
        private float spawnClock;
        private float hurtClock {get=>Model.HurtClock;set=>Model.HurtClock=value;}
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
        public string LastError {get;private set;}
        private SurvivorModel Model=>this.GetModel<SurvivorModel>();
        private SurvivorEconomySystem Economy=>this.GetSystem<SurvivorEconomySystem>();
        private SurvivorPickupSystem Pickup=>this.GetSystem<SurvivorPickupSystem>();
        private SurvivorStatusEffectSystem StatusEffectOwner=>this.GetSystem<SurvivorStatusEffectSystem>();
        private SurvivorEnemySystem EnemySystem=>this.GetSystem<SurvivorEnemySystem>();
        private SurvivorWeaponSystem WeaponSystem=>this.GetSystem<SurvivorWeaponSystem>();
        public const float MissileWarningSeconds=SurvivorWeaponSystem.MissileWarningSeconds;
        public const float MissileDescentSeconds=SurvivorWeaponSystem.MissileDescentSeconds;
        /// <summary>复用农场权威尺寸，不能退回旧竞技场的小边界。</summary>
        private ArcadeEarlyStageParameters Stage => catalog.EarlyStages.FirstOrDefault(x => x.ArenaConfigNumber == layout.ArenaConfigNumber);
        private float HalfWidth => Stage?.HalfWidth ?? catalog.Rule.ArenaHalfWidth;
        private float HalfHeight => Stage?.HalfHeight ?? catalog.Rule.ArenaHalfHeight;
        /// <summary>保留场景准备调用契约，实际预热由敌人系统执行。</summary>
        public bool TryPrepareHordePresentation(out bool complete,out string error)
            =>EnemySystem.TryPrepareHordePresentation(out complete,out error);
        /// <summary>保留既有 UI 查询入口，结果直接来自状态效果系统。</summary>
        public bool TryGetEnchantSnapshot(int id,out SurvivorEnchantSnapshot snapshot)
            =>EnemySystem.TryGetEnchantSnapshot(id,out snapshot);
        protected override void OnInit(){input=new PlayerInputCtrl();view=this.GetUtility<ISurvivorCombatViewPort>();LifeCycle.RegisterUpdate(Tick);}
        protected override void OnDeinit(){LifeCycle.UnregisterUpdate(Tick);Stop();input?.Dispose();}
        /// <summary>准备配置和独立结果文件；错误发生时拒绝进入地图。</summary>
        public bool TryPrepare(out string error)
        {
            error=null;
            try {
                var provider=this.GetUtility<IRuntimeConfigProvider>();
                if(!provider.TryGetSurvivor(out config,out error)||!provider.TryGetArcadeCatalog(out catalog,out error)||!provider.TryGetEnemy(config.EnemyId,out enemyConfig,out error))return false;
                layout=config.Layout;
                var primaryWeapon=catalog.Weapons.Single(x=>x.Id==config.WeaponId);
                var support=catalog.SupportVisuals.Single(x=>x.ProductId=="arcade.support.drone");
                var droneVisual=new ArcadePowerupDefinition("survivor.drone",global::ArcadePowerupBehavior.Drone,support.ActiveVisualPrefabAddress,false,new Vector3(0,1.6f,0),0,0,0,0,0,0);
                // 经验模型由幸存者独立配置提供，不再借用金币掉落。
                obstacles=layout.Obstacles.Select(o=>new ArcadeObstacleDefinition(o.X,o.Y,o.HalfWidth,o.HalfHeight,o.BlocksProjectiles)).ToArray();
                StatusEffectOwner.Configure(config);
                Pickup.Configure(config,catalog);
                WeaponSystem.Configure(config,catalog,primaryWeapon,droneVisual,obstacles,view);
                if(!EnemySystem.Configure(config,catalog,layout,obstacles,view,
                    (damage,source)=>DamageSurvivorFrom(damage,source),WeaponSystem.SlimeMovementFraction,
                    ReportEnemySystemFailure,out error))return false;
                // 幸存者场内爬出不再依赖场外入口；地图障碍仍以同一权威布局为准。
                store = new SurvivorResultFileStore(1);
                if (!store.TryRead(out _, out error)) return false;
                if (!Economy.TryReadGold(out _, out error))
                {
                    // 默认角色同样校验钱包；表现层只接收稳定错误码，不暴露存档解析细节。
                    Log.Error($"[SurvivorSystem] 开局金币读取失败：{error}");
                    error = "wallet.read_failed";
                    return false;
                }
                return true;
            }catch(Exception ex){error=ex.Message;return false;}
        }
        /// <summary>敌人系统无法恢复表现对象时统一暂停输入并刷新幸存者界面。</summary>
        private void ReportEnemySystemFailure(string error)
        {
            LastError=error;
            Model.Paused=true;
            input.Disable();
            Publish();
        }
        /// <summary>地图已加载后创建本局；资源准备完成之前不推进时间。</summary>
        public bool TryStart(out string error)
        {
            if(Model.Active){error="幸存者局已经开始";return false;}
            if(this.GetModel<MapSceneModel>().Status.Value!=MapLoadStatus.Loaded){error="战场尚未加载完成";return false;}
            if(!TryPrepare(out error)||!Economy.TrySelectCharacter(Model.SelectedCharacter,out error))return false;
            Stop();StatusEffectOwner.BeginRun();if(!Economy.BeginRun(out error))return false;Pickup.BeginRun();var m=Model;m.State=new SurvivorRunState(config.InitialExperienceThreshold,config.ExperienceThresholdGrowth,config.UpgradeRefreshes);
            m.Loadout=new SurvivorLoadout(config.WeaponSlots,"Rifle");WeaponSystem.EnsureRifleMagazine();
            m.Health=m.MaximumHealth=config.PlayerMaxHealth;m.Kills=0;m.Score=0;m.Result=null;m.Active=true;m.Paused=false;m.RunCharacter=m.SelectedCharacter;
            runId=DateTime.UtcNow.Ticks;saved=false;menuPaused=false;Model.ResetEntityIds();spawnClock=hurtClock=0;dayNightTimeOffset=0;LastError=null;
            player=Resolve(new Vector2(layout.SpawnX,layout.SpawnY),catalog.Rule.PlayerRadius);
            facing=Vector2.up;
            EnemySystem.BeginRun(player);
            WeaponSystem.BeginRun(player,facing);
            try{this.SendEvent<SurvivorCharacterApplyEvent>();ownsView=true;view.Begin(layout.ArenaConfigNumber,HalfWidth,HalfHeight,obstacles);view.BeginSurvivorDayNight();view.SetSurvivorEnvironment(config.EnvironmentPrefabAddress);view.SetRoundLayout(layout);view.SetPlayerWeapon(WeaponSystem.PrimaryWeapon);input.Enable();Publish();return true;}
            catch(Exception ex){Stop();error=ex.Message;return false;}
        }
        /// <summary>释放现场，不修改闯关进度；正常退出必须先结算。</summary>
        public void Stop(){spawningEnabled=true;dayNightTimeOffset=0;ResetRecovery();battlePrepared=false;input?.Disable();Pickup.Stop();EnemySystem.Stop();WeaponSystem.Stop();StatusEffectOwner.EndRun();if(ownsView)view?.End();ownsView=false;Model.HurtClock=0;Model.Active=false;Model.Paused=false;Model.Loadout=null;Model.RifleRounds=Model.RifleCapacity=0;Model.RifleReloadRemaining=Model.RifleReloadDuration=0;Model.Choices=Array.Empty<int>();}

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
        /// <summary>仅偏移昼夜画面时钟；幸存计时、攻击范围与刷怪进度仍使用权威局内时间。</summary>
        internal bool TrySetDayNightTimeForTests(int seconds, out string message)
        {
            if (!battlePrepared || !Model.Active || Model.State == null || Model.State.Finished)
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
            EnemySystem.UpdateNavigationTargets();
            ProjectVisibility();
            view.TickSurvivorBuildingVisibility(0f);
            battlePrepared=true;
        }
        /// <summary>失败可以用同一结果重试，不覆盖本局统计。</summary>
        public bool TryFinish(out string error)
        {
            error=null;var m=Model;if(m.State==null){error="当前没有幸存者局";return false;}
            if(m.Result==null){m.State.Finish();m.Paused=true;input.Disable();m.Choices=Array.Empty<int>();m.Result=new SurvivorResultData{RunId=runId,Score=0,Gold=m.RunGold,SurvivalSeconds=m.State.ElapsedSeconds,Kills=m.Kills,Level=m.State.Level,Outcome=m.Health<=0?"failed":"abandoned"};}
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
            =>WeaponSystem.TryGetWeaponUpgrade(id,out kind,out level,out current,out next);
        public bool TryGetRifleUpgradeDetails(int id,out bool magazine,out double current,out double next)
            =>WeaponSystem.TryGetRifleUpgradeDetails(id,out magazine,out current,out next);
        public bool TryGetModifierUpgrade(int id,out SurvivorUpgradeDefinition definition,out int level)
            =>WeaponSystem.TryGetModifierUpgrade(id,out definition,out level);
        public bool TryGetModifierStatusEffect(int id,out SurvivorEffectApplicationDefinition application,out int level)
            =>WeaponSystem.TryGetModifierStatusEffect(id,out application,out level);
        public bool TryGetDroneFlameUpgradeDamage(int id,out float currentDps,out float nextDps)
            =>WeaponSystem.TryGetDroneFlameUpgradeDamage(id,out currentDps,out nextDps);
        public bool TryGetSlimeUpgradeStrength(int id,out float current,out float next)
            =>WeaponSystem.TryGetSlimeUpgradeStrength(id,out current,out next);
        /// <summary>菜单暂停不清空升级队列，恢复时仍先完成升级。</summary>
        public void SetPaused(bool paused){if(!Model.Active||Model.State.Finished)return;menuPaused=paused;Model.Paused=paused||Model.State.PendingChoices>0;Publish();}
        public bool Choose(int revision,int upgradeId)
        {
            var m=Model;if(!m.Active||config==null||upgradeId<1||upgradeId>config.Upgrades.Count)return false;
            var definition=config.Upgrades[upgradeId-1];
            // 停用项即使收到旧选择请求也不能再获得。
            if(definition.Weight<=0||!CanChooseRoute(definition)||!WeaponSystem.CanChooseModifier(definition,upgradeId))return false;
            if(definition.IsWeapon&&(m.Loadout==null||!m.Loadout.CanUpgrade(definition.Kind,config.MaximumWeaponLevel(definition.Kind))))return false;
            if(!m.State.Choose(revision,upgradeId))return false;
            if(definition.IsWeapon)
            {
                // 首次获取从当前玩家身边出现；升级不重置正在飞行的无人机。
                if(definition.Kind=="Drone"&&m.Loadout.LevelOf("Drone")==0)WeaponSystem.ResetDronePosition(player,facing);
                m.Loadout.TryUpgrade(definition.Kind,config.MaximumWeaponLevel(definition.Kind));
            }
            if(definition.Kind=="GlobalPickup"){EnsurePickupSystemConfigured();Pickup.ActivateGlobalPickup(m.State.ElapsedSeconds,definition.ActivationDelaySeconds);}
            if(definition.Kind=="DroneFlame")m.DroneFlameUpgrade=definition;
            if(definition.IsRecovery&&m.State.UpgradeLevel(upgradeId)==1)ResetRecovery();
            WeaponSystem.UpdateRifleCapacity();int maximum=config.PlayerMaxHealth+(int)Bonus("Health");m.Health+=maximum-m.MaximumHealth;m.MaximumHealth=maximum;Offer();Publish();return true;
        }
        private double Bonus(string kind){double value=0;for(int i=0;i<config.Upgrades.Count;i++)if(config.Upgrades[i].Kind==kind)value+=config.Upgrades[i].BonusAtLevel(Model.State.UpgradeLevel(i+1));return value;}
        /// <summary>幸存者抽卡按实际选中次数降权；统一放大十倍，保留半点权重的精度。</summary>
        private int UpgradeDrawWeight(int id)
        {
            int weight=config.Upgrades[id-1].Weight;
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
                var u=config.Upgrades[id-1];return u.Weight>0 && CanChooseRoute(u) && WeaponSystem.CanChooseModifier(u,id) && (u.IsWeapon?m.Loadout!=null&&m.Loadout.CanUpgrade(u.Kind,config.MaximumWeaponLevel(u.Kind)):u.MaxLevel==0||m.State.UpgradeLevel(id)<u.MaxLevel);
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
            float dt=Mathf.Min(frameSeconds,.05f);view.TickPlayerFeedback(dt);m.State.Advance(dt,false);view.SetSurvivorTime(m.State.ElapsedSeconds+dayNightTimeOffset);WeaponSystem.AdvanceFrameClock(dt);hurtClock-=dt;
            if (spawningEnabled) spawnClock -= dt;
            var movement=input.MoveInput*(float)(config.PlayerMoveSpeed*(1+Bonus("MoveSpeed")))*dt;
            if(movement.sqrMagnitude>0)player=Resolve(player+movement*EnemySystem.ContactMoveMultiplier(),catalog.Rule.PlayerRadius);
            view.SetPlayer(player,facing,true,hurtClock>0);
            if(view.TryGetPlayerPosition(out var actualPlayer))player=Resolve(actualPlayer,catalog.Rule.PlayerRadius);
            ProjectVisibility();
            view.TickSurvivorBuildingVisibility(dt);
            EnemySystem.UpdateNavigationTargets();
            if (spawningEnabled)
            {
                bool usesHorde = EnemySystem.TickHorde(dt);
                if (m.Paused) return;
                if (spawnClock <= 0f)
                {
                    if (!usesHorde || ++EnemySystem.NearbySpawnSequence % config.HordeNearEvery == 0) Spawn();
                    if (m.Paused) return;
                    spawnClock = SurvivorCombatRules.SpawnInterval(m.State.ElapsedSeconds, config.SpawnIntervalSeconds,
                        config.MinimumSpawnIntervalSeconds, config.SpawnIntervalReductionPerMinute);
                }
            }
            AdvanceStatusEffects(dt);EnemySystem.AdvanceEnchantments(dt);EnemySystem.TickEnemies(dt);EnemySystem.AdvanceHostileProjectiles(dt);EnemySystem.RebuildHordeSpatial();
            WeaponSystem.Tick(dt,input.MoveInput);
            EnsurePickupSystemConfigured();
            bool collectAll=Pickup.AdvanceGlobalPickup(m.State.ElapsedSeconds,m.CurrentEntityId);
            TickExperienceDrops(collectAll);
            AdvanceRecovery(dt,input.MoveInput.sqrMagnitude>.0001f||(player-previousPlayer).sqrMagnitude>.000001f);
            TickGold(dt);Offer();view.SetPlayerCombatState(facing,hurtClock>0);view.SetPlayerHealth(m.Health,m.MaximumHealth);
            if(!EnemySystem.SyncEnemyPresentations())return;
            WeaponSystem.PresentProjectiles();
            Pickup.PresentExperienceDrops(view,config.ExperienceVisualPrefabAddress);
            if(m.Health<=0)TryFinish(out _);else Publish();
        }

        /// <summary>在直接调用测试入口时同步注入配置；正常开局由TryPrepare绑定一次。</summary>
        private void EnsurePickupSystemConfigured(){if(config!=null&&catalog!=null)Pickup.Configure(config,catalog);}

        /// <summary>直接规则入口与异步开局共用经验证的状态效果配置。</summary>
        private void EnsureStatusEffectConfiguration(){if(config!=null&&!StatusEffectOwner.IsConfigured)StatusEffectOwner.Configure(config);}

        /// <summary>出生值由状态系统保留，供效果投影和金币规则查询。</summary>
        /// <summary>按原战斗帧阶段更新经验掉落，不创建额外系统回调。</summary>
        private void TickExperienceDrops(bool collectAll)
        {
            EnsurePickupSystemConfigured();
            Pickup.TickExperienceDrops(collectAll,player,config.PickupRadius+Bonus("Pickup"),Model.State,view);
        }

        /// <summary>从玩家所在可达地面爬出，不限制存活数量；没有安全落点时等待下一次刷新。</summary>
        private void Spawn()
        {
            if(EnemySystem.TrySpawnEnemy(out var spawnError))return;
            LastError=spawnError;Model.Paused=true;input.Disable();Publish();
        }
        /// <summary>亮区与主角攻击边界来自同一份实时规则。</summary>
        private float CurrentAimRange=>SurvivorDayNightRules.Range(config.AimRange,config.NightAimRange,Model.State.ElapsedSeconds);
        /// <summary>使用投影后的实际玩家位置同步照明中心。</summary>
        private void ProjectVisibility()
        {
            view?.SetSurvivorVisibility(SurvivorDayNightRules.NightWeight(Model.State.ElapsedSeconds+dayNightTimeOffset),CurrentAimRange,player);
        }
    }
}
