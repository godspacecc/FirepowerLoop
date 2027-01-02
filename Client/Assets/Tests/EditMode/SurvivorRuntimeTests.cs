using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using FirepowerLoop.Arcade;
using Luban;
using NUnit.Framework;
using QFramework;
using UnityEngine;
using UnityEngine.TestTools;
namespace Game.Tests
{
    /// <summary>幸存者限定方法验证；真实配置、假表现、独立临时存档。</summary>
    public sealed class SurvivorRuntimeTests
    {
        /// <summary>从上方跨墙锁定，预警与垂降冻结落点，离屏后按原落点炸一次。</summary>
        [Test] public void MissileLocksGroupAcrossWallAndHitsOnlyAfterDescent()
        {
            Assert.That(weaponSystem.TryUpgradeWeapon("RocketSupport"),Is.True);
            Assert.That(weaponSystem.UsedWeaponSlots,Is.EqualTo(2));
            Assert.That(weaponSystem.WeaponLevel("Rifle"),Is.EqualTo(1));
            magazineModel.Rounds=17;
            var enemies=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            var near=new ArcadeEnemyRuntime{Id=900,ConfigId=config.EnemyId,Health=1000,MaxHealth=1000,Position=new Vector2(0,2)};
            enemies.Add(near.Id,near);
            Set("obstacles",new[]{new ArcadeObstacleDefinition(0,1,3,.05f,true)});
            Call("TickSupport",.01f);
            Assert.That(view.MissileActive,Is.False);
            var second=new ArcadeEnemyRuntime{Id=901,ConfigId=config.EnemyId,Health=1000,MaxHealth=1000,Position=new Vector2(.5f,2)};
            enemies.Add(second.Id,second);
            Call("TickSupport",.3f);
            Assert.That(view.MissileActive,Is.True);
            Assert.That(view.MissilePoint,Is.EqualTo(near.Position));
            Assert.That(view.MissileAge,Is.Zero);
            Assert.That(model.SupportCooldownTimeRemaining("RocketSupport"),Is.EqualTo(5));
            Set("player",new Vector2(8,8));
            view.TargetVisible=false;
            Call("TickSupport",.75f);
            Assert.That(view.MissileAge,Is.EqualTo(.75f));
            system.SetPaused(true);Call("TickFrame",1f);
            Assert.That(view.MissileAge,Is.EqualTo(.75f));
            system.SetPaused(false);
            second.Position=new Vector2(4,4);Set("spatialFrameReady",false);
            Call("TickSupport",.89f);
            Assert.That(view.MissilePoint,Is.EqualTo(near.Position));
            Assert.That(view.MissileExplosions,Is.Zero);
            Call("TickSupport",.02f);
            Assert.That(view.MissileActive,Is.False);
            Assert.That(view.MissileExplosions,Is.EqualTo(1));
            Assert.That(near.Health,Is.EqualTo(1000-config.WeaponLevel("RocketSupport",1).Damage));
            Assert.That(second.Health,Is.EqualTo(1000));
            Assert.That(magazineModel.Rounds,Is.EqualTo(17));
        }

        /// <summary>只有已装备无人机能抽取改装，提交后保留原武器等级及槽位。</summary>
        [Test] public void DroneFlameRequiresOwnedDroneAndCanOnlyBeChosenOnce()
        {
            int id=Enumerable.Range(1,config.Upgrades.Count).Single(i=>config.Upgrades[i-1].Kind=="DroneFlame");
            Assert.That((int[])CallUpgrade("EligibleUpgradeIds"),Has.No.Member(id));
            model.State.AddExperience(config.InitialExperienceThreshold);
            draftModel.OfferWeighted(new[]{id},new[]{1},1,0);
            Assert.That(system.Choose(draftModel.ChoiceRevision,id),Is.False);
            weaponSystem.TryUpgradeWeapon("Drone");weaponSystem.TryUpgradeWeapon("Drone");
            Assert.That((int[])CallUpgrade("EligibleUpgradeIds"),Does.Contain(id));
            Assert.That(system.Choose(draftModel.ChoiceRevision,id),Is.True);
            Assert.That((droneModel.FlameUpgrade!=null),Is.True);
            Assert.That(weaponSystem.WeaponLevel("Drone"),Is.EqualTo(2));Assert.That(weaponSystem.UsedWeaponSlots,Is.EqualTo(2));
            Assert.That((int[])CallUpgrade("EligibleUpgradeIds"),Has.No.Member(id));
            model.State.AddExperience(model.State.RequiredExperience);
            draftModel.OfferWeighted(new[]{id},new[]{1},1,0);
            Assert.That(system.Choose(draftModel.ChoiceRevision,id),Is.False);
        }

        /// <summary>喷火不再生成无人机子弹；锥内多个身体持续受伤，升级增加伤害，暂停及退出清理。</summary>
        [Test] public void DroneFlameReplacesBulletsAndScalesConeDamageWithDroneLevel()
        {
            weaponSystem.TryUpgradeWeapon("Drone");
            int droneId=Enumerable.Range(1,config.Upgrades.Count).Single(i=>config.Upgrades[i-1].Kind=="Drone");
            Assert.That(system.TryGetDroneFlameUpgradeDamage(droneId,out _,out _),Is.False);
            int id=Enumerable.Range(1,config.Upgrades.Count).Single(i=>config.Upgrades[i-1].Kind=="DroneFlame");
            model.State.AddExperience(config.InitialExperienceThreshold);draftModel.OfferWeighted(new[]{id},new[]{1},1,0);
            Assert.That(system.Choose(draftModel.ChoiceRevision,id),Is.True);
            Assert.That(system.TryGetDroneFlameUpgradeDamage(droneId,out var currentDps,out var nextDps),Is.True);
            Assert.That(currentDps,Is.EqualTo(24f));Assert.That(nextDps,Is.EqualTo(36f));
            Assert.That(system.TryGetDroneFlameUpgradeDamage(id,out _,out _),Is.False);
            var tuning=Get<ArcadeConfigCatalogDefinition>("catalog").Rule.Drone;
            var origin=new Vector2(tuning.OffsetX,tuning.OffsetZ);
            Set("dronePosition",origin);
            var enemies=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            Vector2[] offsets={Vector2.up,new Vector2(.25f,1.8f),Vector2.right*2,Vector2.up*4,new Vector2(-.5f,2)};
            for(int i=0;i<offsets.Length;i++)
                enemies[i+1]=new ArcadeEnemyRuntime{Id=i+1,ConfigId=config.EnemyId,Health=1000,MaxHealth=1000,Position=origin+offsets[i]};
            var underground=new ArcadeEnemyRuntime{Id=6,ConfigId="enemy.arcade.zombie.shambler",Health=1000,MaxHealth=1000,
                Position=origin+Vector2.up*2};
            SetGroundState(underground,new SurvivorGroundEntryState{Started=true,ForwardZ=1,Age=0});
            enemies.Add(6,underground);
            Set("droneVisual",new ArcadePowerupDefinition("survivor.drone",global::ArcadePowerupBehavior.Drone,"",false,new Vector3(0,1.6f,0),0,0,0,0,0,0));
            Set("obstacles",new[]{new ArcadeObstacleDefinition(origin.x-.25f,origin.y+1,.05f,.2f,true)});
            magazineModel.Rounds=17;
            Call("TickDrone",.2f);
            int damage=1000-enemies[1].Health;
            Assert.That(damage,Is.GreaterThan(0));
            Assert.That(enemies[2].Health,Is.EqualTo(enemies[1].Health));
            Assert.That(new[]{enemies[3].Health,enemies[4].Health,enemies[5].Health},Is.EqualTo(new[]{1000,1000,1000}));
            Assert.That(underground.Health,Is.EqualTo(1000),"地下身体不能被喷火命中");
            Assert.That(view.FlameEquipped && view.FlameEmitting,Is.True);
            Assert.That(Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets"),Is.Empty);
            system.SetPaused(true);Call("TickFrame",.2f);
            Assert.That(enemies[1].Health,Is.EqualTo(1000-damage));
            system.SetPaused(false);
            weaponSystem.TryUpgradeWeapon("Drone");
            Call("TickDrone",.2f);
            Assert.That(1000-damage-enemies[1].Health,Is.GreaterThan(damage));
            Assert.That(weaponSystem.UsedWeaponSlots,Is.EqualTo(2));Assert.That(magazineModel.Rounds,Is.EqualTo(17));
            view.TargetVisible=false;Call("TickDrone",.2f);
            Assert.That(view.FlameEquipped,Is.True);Assert.That(view.FlameEmitting,Is.False);
            system.Stop();
            Assert.That(view.FlameEquipped,Is.False);Assert.That((droneModel.FlameUpgrade!=null),Is.False);
        }

        /// <summary>只看到一只敌人时保持就绪，邻居必须同时在屏内且在当前射程中。</summary>
        [Test] public void MissileNeedsTwoVisibleEnemiesInsideLockRange()
        {
            weaponSystem.TryUpgradeWeapon("RocketSupport");
            float range=Mathf.Min(config.AimRange,config.WeaponLevel("RocketSupport",1).Range);
            var enemies=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            var first=new ArcadeEnemyRuntime{Id=900,ConfigId=config.EnemyId,Health=100,Position=new Vector2(0,range-.5f)};
            var other=new ArcadeEnemyRuntime{Id=901,ConfigId=config.EnemyId,Health=100,Position=new Vector2(0,range-.25f)};
            enemies.Add(first.Id,first);enemies.Add(other.Id,other);
            view.TargetVisibility=position=>position==first.Position;
            Call("TickSupport",.3f);
            Assert.That(view.MissileActive,Is.False,"离屏邻居不能触发预警");
            Assert.That(model.SupportCooldownTimeRemaining("RocketSupport"),Is.Zero);
            view.TargetVisibility=null;
            other.Position=new Vector2(0,range+.25f);Set("spatialFrameReady",false);
            Call("TickSupport",.3f);
            Assert.That(view.MissileActive,Is.False,"射程外的邻居不能计入敌群");
            Assert.That(model.SupportCooldownTimeRemaining("RocketSupport"),Is.Zero);
            other.Position=new Vector2(0,range-.25f);Set("spatialFrameReady",false);
            Call("TickSupport",.3f);
            Assert.That(view.MissileActive,Is.True);
            Assert.That(model.SupportCooldownTimeRemaining("RocketSupport"),Is.GreaterThan(0));
        }

        /// <summary>爆心与身体间的墙挡住伤害；新一轮空袭可在预警时退出。</summary>
        [Test] public void MissileBlastRespectsWallAndStopClearsPendingStrike()
        {
            weaponSystem.TryUpgradeWeapon("RocketSupport");
            var enemies=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            for(int id=900;id<903;id++)
                enemies[id]=new ArcadeEnemyRuntime{Id=id,ConfigId=config.EnemyId,Health=1000,MaxHealth=1000,Position=new Vector2((id-900)*.3f,2)};
            Set("obstacles",new[]{new ArcadeObstacleDefinition(.45f,2,.03f,.5f,true)});
            Call("TickSupport",.01f);
            Assert.That(view.MissilePoint,Is.EqualTo(enemies[900].Position),"锁点在薄墙左侧");
            var underground=new ArcadeEnemyRuntime{Id=903,ConfigId="enemy.arcade.zombie.shambler",Health=1000,MaxHealth=1000,
                Position=new Vector2(-.8f,2)};
            SetGroundState(underground,new SurvivorGroundEntryState{Started=true,StartX=-.8f,StartZ=2,ForwardZ=1,Age=0});
            enemies.Add(underground.Id,underground);
            Call("TickSupport",1.66f);
            Assert.That(underground.Health,Is.EqualTo(1000),"地下身体避开爆炸");
            Assert.That(enemies[902].Health,Is.EqualTo(1000),"薄墙阻挡爆心到右侧敌人的范围伤害");
            Assert.That(enemies[900].Health,Is.LessThan(1000));
            Call("TickSupport",5f);Assert.That(view.MissileActive,Is.True);
            system.Stop();
            Assert.That(view.MissileActive,Is.False);
            Assert.That(view.MissileExplosions,Is.EqualTo(1));
            Assert.That(model.SupportCooldownTimeRemaining("RocketSupport"),Is.Zero);
        }

        /// <summary>粘液池不伤血，区域减速不叠加，离开立即恢复。</summary>
        [Test] public void SlimeZonesSlowWithoutDamageAndRestoreOutside()
        {
            weaponSystem.TryUpgradeWeapon("SlimeBottle");
            var e=new ArcadeEnemyRuntime{Id=900,ConfigId=config.EnemyId,Health=100,MaxHealth=100,Position=new Vector2(0,2)};
            Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Add(e.Id,e);
            Call("TickSlimeBottle",.01f);Call("TickSlimeBottle",.8f);
            Assert.That((float)CallResult("SlimeMovementFraction",e),Is.EqualTo(.3f).Within(.00001));
            e.Position=new Vector2(20,20);Assert.That((float)CallResult("SlimeMovementFraction",e),Is.Zero);
            Assert.That(e.Health,Is.EqualTo(100));Call("ClearSlimeBottle");
            e.Position=new Vector2(0,2);Assert.That((float)CallResult("SlimeMovementFraction",e),Is.Zero);
        }
        /// <summary>两片粘液与冰霜取更强值，不相乘；到期停止后恢复原速。</summary>
        [Test] public void SlimeOverlapAndFrostUseStrongestAndExpire()
        {
            weaponSystem.TryUpgradeWeapon("SlimeBottle");
            var e=new ArcadeEnemyRuntime{Id=900,ConfigId=config.EnemyId,Health=100,MaxHealth=100,Position=new Vector2(0,2)};
            Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Add(e.Id,e);
            Call("TickSlimeBottle",.01f);Call("TickSlimeBottle",.8f);
            Set("slimeBottleClock",0f);Call("TickSlimeBottle",.01f);Call("TickSlimeBottle",.8f);
            Assert.That((float)CallResult("ElementMovementSeconds",e,.1f),Is.EqualTo(.07f).Within(.00001));
            var application=config.FindEffectApplication("Upgrade","survivor.rifle.frost","DirectHit");
            var status=architecture.GetSystem<SurvivorStatusEffectSystem>();status.Configure(config);status.TrackTarget(e.Id,e.MaxHealth,e.Speed);
            Assert.That(status.Apply(e.Id,new SurvivorStatusEffectPayload(application.Effect.Id,2f,.5f),e.MaxHealth,e.Speed),Is.True);
            Assert.That((float)CallResult("ElementMovementSeconds",e,.1f),Is.EqualTo(.05f).Within(.00001));
            Call("TickSlimeBottle",3f);Assert.That((float)CallResult("SlimeMovementFraction",e),Is.Zero);
            Assert.That(e.Health,Is.EqualTo(100));
        }
        /// <summary>投掷路线在选择及刷新共用拒绝门槛，步枪燃烧弹头仍兼容。</summary>
        [Test] public void SlimeRouteRejectsMolotovAndKeepsRifleFire()
        {
            int id=Enumerable.Range(1,config.Upgrades.Count).Single(i=>config.Upgrades[i-1].Kind=="SlimeBottle");
            model.State.AddExperience(model.State.RequiredExperience);draftModel.OfferWeighted(new[]{id},new[]{1},1,0);
            Assert.That(system.Choose(draftModel.ChoiceRevision,id),Is.True);
            Assert.That((bool)CallUpgrade("CanChooseRoute",config.Upgrades.Single(x=>x.Kind=="Molotov")),Is.False);
            Assert.That((bool)CallUpgrade("CanChooseRoute",config.Upgrades.Single(x=>x.Kind=="RifleFire")),Is.True);
            system.Stop();Assert.That(Get<System.Collections.IList>("slimeBottleZones").Count,Is.Zero);
        }
        /// <summary>移速卡使用真实战斗速度，删除前置行后标题仍以类型绑定。</summary>
        [Test] public void MoveSpeedCardUsesMetersPerSecondAndStableKind()
        {
            int id=Enumerable.Range(1,config.Upgrades.Count).Single(i=>config.Upgrades[i-1].Kind=="MoveSpeed");
            Assert.That(system.TryGetMoveSpeedUpgradeDetails(id,out var before,out var after),Is.True);
            Assert.That(before,Is.EqualTo(6.5).Within(.00001));Assert.That(after,Is.EqualTo(7.02).Within(.00001));
            Assert.That(system.TryGetUpgradeKind(id,out var kind),Is.True);Assert.That(kind,Is.EqualTo("MoveSpeed"));
            Assert.That(system.TryGetUpgradeKind(config.Upgrades.Count+1,out _),Is.False);
        }
        /// <summary>暂停冻结在途、区域和冷却；停止及复用不残留上一局粘液。</summary>
        [Test] public void SlimePauseStopAndReuseClearEffects()
        {
            weaponSystem.TryUpgradeWeapon("SlimeBottle");
            Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Add(900,new ArcadeEnemyRuntime{Id=900,ConfigId=config.EnemyId,Health=100,MaxHealth=100,Position=new Vector2(0,2)});
            Call("TickSlimeBottle",.01f);Call("TickSlimeBottle",.8f);Set("slimeBottleClock",0f);Call("TickSlimeBottle",.01f);
            var flights=Get<System.Collections.IList>("slimeBottleFlights");var zones=Get<System.Collections.IList>("slimeBottleZones");
            Assert.That(flights.Count,Is.EqualTo(1));Assert.That(zones.Count,Is.EqualTo(1));
            float Age(object x)=>(float)x.GetType().GetField("Age").GetValue(x);
            float flightAge=Age(flights[0]),zoneAge=Age(zones[0]),clock=Get<float>("slimeBottleClock");
            system.SetPaused(true);Call("TickFrame",1f);Assert.That(Age(flights[0]),Is.EqualTo(flightAge));Assert.That(Age(zones[0]),Is.EqualTo(zoneAge));Assert.That(Get<float>("slimeBottleClock"),Is.EqualTo(clock));
            system.Stop();Assert.That(flights,Is.Empty);Assert.That(zones,Is.Empty);Assert.That(model.MolotovCooldownTimeRemaining,Is.Zero);
            weaponSystem.BeginRun(config.WeaponSlots);Call("TickSlimeBottle",.1f);Assert.That(flights,Is.Empty);Assert.That(zones,Is.Empty);
        }
        private object CallResult(string name,params object[] args)=>typeof(SurvivorSystem).GetMethod(name,Flags).Invoke(system,args);
        private SurvivorGroundEntryState GroundState(ArcadeEnemyRuntime enemy)
            =>architecture.GetModel<SurvivorEnemyEntryModel>().Crawls.TryGetValue(enemy.Id,out var state)?state:default;
        private void SetGroundState(ArcadeEnemyRuntime enemy,SurvivorGroundEntryState state)
            =>architecture.GetModel<SurvivorEnemyEntryModel>().Crawls[enemy.Id]=state;
        private Game architecture;
        private SurvivorSystem system;
        private SurvivorEconomySystem economy;
        private SurvivorModel model;
        private SurvivorPlayerModel playerModel;
        private SurvivorMagazineModel magazineModel;
        private SurvivorMagazineSystem magazineSystem;
        private SurvivorUpgradeModel upgradeModel;
        private SurvivorWeaponUpgradeModel weaponUpgradeModel;
        private SurvivorDraftModel draftModel;
        private SurvivorDroneModel droneModel;
        private SurvivorUpgradeSystem upgradeSystem;
        private SurvivorWeaponUpgradeSystem weaponUpgradeSystem;
        private SurvivorDraftSystem draftSystem;
        private SurvivorWeaponSystem weaponSystem;
        private SurvivorConfiguration config;
        private TestView view;
        private PlayerInputCtrl input;
        private string root;
        private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        /// <summary>正式抽取排除停用项，旧请求不能偷偷提升主武器。</summary>
        [Test] public void DisabledMainWeaponChoicesAreNotOfferedOrAccepted()
        {
            model.State.AddExperience(config.InitialExperienceThreshold);Call("Offer");
            foreach(int id in draftModel.Choices)Assert.That(config.Upgrades[id-1].Weight,Is.GreaterThan(0));
            foreach(string kind in new[]{"Rifle","Damage","FireRate"})
            {
                Assert.That(config.Upgrades.Any(x=>x.Kind==kind),Is.False);
                Assert.That(system.Choose(0,config.Upgrades.Count+1),Is.False);
            }
            Assert.That(weaponSystem.WeaponLevel("Rifle"),Is.EqualTo(1));
        }
        /// <summary>快速弹夹等有限项升满后，生命仍能完成下一次强化，不因只剩一项而卡住。</summary>
        [Test] public void MaxedLimitedUpgradesLeaveUsableHealthChoice()
        {
            for(int i=0;i<5;i++){weaponSystem.TryUpgradeWeapon("Drone");weaponSystem.TryUpgradeWeapon("Molotov");}
            foreach(int id in Enumerable.Range(1,config.Upgrades.Count).Where(i=>config.Upgrades[i-1].Weight>0&&!config.Upgrades[i-1].IsWeapon&&config.Upgrades[i-1].MaxLevel>0))
                for(int level=0;level<config.Upgrades[id-1].MaxLevel;level++)
                {
                    model.State.AddExperience(model.State.RequiredExperience);
                    draftModel.OfferWeighted(new[]{id},new[]{1},1,0);
                    Assert.That(system.Choose(draftModel.ChoiceRevision,id),Is.True);
                }
            model.State.AddExperience(model.State.RequiredExperience);Call("Offer");
            Assert.That(draftModel.Choices.Select(i=>config.Upgrades[i-1].Kind),Is.EquivalentTo(new[]{"Health"}));
            Assert.That(system.Choose(draftModel.ChoiceRevision,draftModel.Choices[0]),Is.True);
            Assert.That(model.Paused,Is.False);
        }
        /// <summary>燃烧弹完整落地后固定持续三秒，独立结算且不消耗步枪弹夹。</summary>
        [Test] public void MolotovBurnsForThreeSecondsWithoutSpendingRifleAmmo()
        {
            Assert.That(config.Upgrades.Any(x=>x.Kind=="Molotov"),Is.True);
            weaponSystem.TryUpgradeWeapon("Molotov");
            var enemy=new ArcadeEnemyRuntime{Id=900,ConfigId=config.EnemyId,Health=100,MaxHealth=100,Position=new Vector2(0,2)};
            Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Add(enemy.Id,enemy);
            int ammo=magazineModel.Rounds;
            Call("TickMolotov",.01f);Call("TickMolotov",.8f);Call("TickMolotov",3f);
            Assert.That(enemy.Health,Is.EqualTo(64));Assert.That(magazineModel.Rounds,Is.EqualTo(ammo));
            Call("TickMolotov",.1f);Assert.That(enemy.Health,Is.EqualTo(64));
        }
        /// <summary>无有效屏内目标保持就绪，升级提高火区输出但固定五秒投掷一次。</summary>
        [Test] public void MolotovWaitsForVisibleTargetAndKeepsFiveSecondInterval()
        {
            weaponSystem.TryUpgradeWeapon("Molotov");Call("TickMolotov",10f);
            Assert.That(view.MolotovLaunched,Is.Empty);
            var enemy=new ArcadeEnemyRuntime{Id=900,ConfigId=config.EnemyId,Health=1000,MaxHealth=1000,Position=new Vector2(0,2)};
            Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Add(enemy.Id,enemy);Set("spatialFrameReady",false);
            view.TargetVisible=false;Call("TickMolotov",10f);Assert.That(view.MolotovLaunched,Is.Empty);
            view.TargetVisible=true;Call("TickMolotov",.01f);Assert.That(view.MolotovLaunched.Count,Is.EqualTo(1));
            Call("TickMolotov",.8f);Call("TickMolotov",3f);Assert.That(enemy.Health,Is.EqualTo(964));
            Assert.That(view.LastFireZoneRadius,Is.EqualTo(1.2f));
            for(int i=0;i<4;i++)weaponSystem.TryUpgradeWeapon("Molotov");
            Call("TickMolotov",1.19f);Assert.That(view.MolotovLaunched.Count,Is.EqualTo(1));
            Call("TickMolotov",.02f);Assert.That(view.MolotovLaunched.Count,Is.EqualTo(2));
            Assert.That(Get<float>("molotovClock"),Is.EqualTo(5f));
            Call("TickMolotov",.8f);Call("TickMolotov",3f);
            Assert.That(enemy.Health,Is.EqualTo(820));Assert.That(view.LastFireZoneRadius,Is.EqualTo(2.1f));
        }
        /// <summary>暂停入口冻结在途与燃烧时间，停止时显式回收两类表现及领域实体。</summary>
        [Test] public void MolotovPauseAndStopClearActiveEffects()
        {
            weaponSystem.TryUpgradeWeapon("Molotov");
            Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Add(900,new ArcadeEnemyRuntime{Id=900,ConfigId=config.EnemyId,Health=1000,MaxHealth=1000,Position=new Vector2(0,2)});
            Call("TickMolotov",.01f);Call("TickMolotov",.8f);
            // 独立制造在途与燃烧同时存在，以检查停止事务两种回收分支。
            Set("molotovClock",0f);Call("TickMolotov",.01f);
            var flights=Get<System.Collections.IList>("molotovFlights");var zones=Get<System.Collections.IList>("molotovZones");
            Assert.That(flights.Count,Is.EqualTo(1));Assert.That(zones.Count,Is.EqualTo(1));
            float Age(object value)=>(float)value.GetType().GetField("Age").GetValue(value);
            float flightAge=Age(flights[0]),zoneAge=Age(zones[0]),cooldown=Get<float>("molotovClock");
            system.SetPaused(true);Call("TickFrame",1f);
            Assert.That(Age(flights[0]),Is.EqualTo(flightAge));Assert.That(Age(zones[0]),Is.EqualTo(zoneAge));Assert.That(Get<float>("molotovClock"),Is.EqualTo(cooldown));
            int bottlesRemoved=view.MolotovRemovals,zonesRemoved=view.FireZoneRemovals;
            system.Stop();Assert.That(flights,Is.Empty);Assert.That(zones,Is.Empty);
            Assert.That(view.ActiveMolotov,Is.Empty);Assert.That(view.ActiveFireZones,Is.Empty);
            Assert.That(view.MolotovRemovals,Is.EqualTo(bottlesRemoved+1));Assert.That(view.FireZoneRemovals,Is.EqualTo(zonesRemoved+1));
        }
        /// <summary>火区沿用实体障碍与真实爬出身体判定，不能穿墙或提前伤害地下敌人。</summary>
        [Test] public void MolotovFireRespectsWallsAndUndergroundBodies()
        {
            weaponSystem.TryUpgradeWeapon("Molotov");
            var enemies=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            var visible=new ArcadeEnemyRuntime{Id=900,ConfigId=config.EnemyId,Health=100,MaxHealth=100,Position=new Vector2(0,2)};
            enemies.Add(visible.Id,visible);Call("TickMolotov",.01f);Call("TickMolotov",.8f);
            // 落地后加入附近目标，固定投掷落点，不让选敌规则代替火区命中验证。
            var behindWall=new ArcadeEnemyRuntime{Id=901,ConfigId=config.EnemyId,Health=100,MaxHealth=100,Position=new Vector2(.8f,2)};
            var underground=new ArcadeEnemyRuntime{Id=902,ConfigId="enemy.arcade.zombie.shambler",Health=100,MaxHealth=100,Position=new Vector2(-.8f,2)};
            SetGroundState(underground,new SurvivorGroundEntryState{Started=true,StartX=-.8f,StartZ=2,ForwardZ=1,Age=0});
            enemies.Add(behindWall.Id,behindWall);enemies.Add(underground.Id,underground);
            Set("obstacles",new[]{new ArcadeObstacleDefinition(.4f,2,.05f,.3f,true)});Set("spatialFrameReady",false);
            Assert.That(architecture.GetSystem<SurvivorEnemySystem>().CanAimGroundBody(underground.Id,new Vector2(0,2),.75f),Is.False,"使用正式身体采样确认该敌人仍在地下");
            Call("TickMolotov",3f);
            Assert.That(new[]{visible.Health,behindWall.Health,underground.Health},Is.EqualTo(new[]{64,100,100}),"地面目标受伤，墙后和地下目标不受伤");
        }

        /// <summary>显示快照跟随真实投掷冷却，暂停冻结，无目标就绪和退出清理。</summary>
        [Test] public void MolotovCooldownSnapshotTracksThrowPauseReadyAndStop()
        {
            weaponSystem.TryUpgradeWeapon("Molotov");Assert.That(model.MolotovCooldownProgress,Is.EqualTo(1f));
            var enemies=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            enemies.Add(900,new ArcadeEnemyRuntime{Id=900,ConfigId=config.EnemyId,Health=100,MaxHealth=100,Position=new Vector2(0,2)});
            Call("TickMolotov",.01f);Assert.That(model.MolotovCooldownProgress,Is.Zero);Assert.That(model.MolotovCooldownTimeRemaining,Is.EqualTo(5f));
            enemies.Clear();Call("TickMolotov",2.5f);Assert.That(model.MolotovCooldownProgress,Is.EqualTo(.5f));
            model.Paused=true;Call("TickFrame",1f);Assert.That(model.MolotovCooldownProgress,Is.EqualTo(.5f));
            model.Paused=false;Call("TickMolotov",2.5f);Assert.That(model.MolotovCooldownProgress,Is.EqualTo(1f));Call("TickMolotov",1f);Assert.That(model.MolotovCooldownProgress,Is.EqualTo(1f));
            system.Stop();Assert.That(model.MolotovCooldownTimeRemaining,Is.Zero);
        }
        private void Set(string name,object value)=>SurvivorTestRuntimeAccess.Set(system,name,value);
        private T Get<T>(string name)=>SurvivorTestRuntimeAccess.Get<T>(system,name);
        private void SetEconomy(string name,object value)=>typeof(SurvivorEconomySystem).GetField(name,Flags).SetValue(economy,value);
        private T GetEconomy<T>(string name)=>(T)typeof(SurvivorEconomySystem).GetField(name,Flags).GetValue(economy);
        private object Call(string name,params object[] args)=>SurvivorTestRuntimeAccess.Call(system,name,args);
        private object CallMagazine(string name,params object[] args)=>typeof(SurvivorMagazineSystem).GetMethod(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Invoke(magazineSystem,args);
        [Test] public void ReloadPresentationFollowsAuthorityAndClearsAtCompletion()
        {
            magazineModel.Capacity=30;magazineModel.Rounds=0;magazineModel.ReloadDuration=2;magazineModel.ReloadRemaining=1.5f;
            Call("Publish");Assert.That(view.ReloadVisible,Is.True);Assert.That(view.ReloadProgress,Is.EqualTo(.25f));
            Assert.That(view.AmmoVisible,Is.False);Assert.That(view.AmmoCurrent,Is.Zero);Assert.That(view.AmmoCapacity,Is.EqualTo(30));
            system.SetPaused(true);Assert.That(view.ReloadProgress,Is.EqualTo(.25f));
            magazineModel.ReloadRemaining=0;magazineModel.Rounds=30;Call("Publish");Assert.That(view.ReloadVisible,Is.False);
            Assert.That(view.AmmoCurrent,Is.EqualTo(30));
            magazineModel.ReloadRemaining=1;model.Active=false;Call("Publish");Assert.That(view.ReloadVisible,Is.False);
            Assert.That(view.AmmoVisible,Is.False);
        }
        /// <summary>新强化不能给未拥有的武器，满级及旧请求不能再次领取。</summary>
        [Test] public void ModifierChoicesRespectWeaponOwnershipAndCap()
        {
            int drone=config.Upgrades.Count+1,rifle=ModifierId("RiflePierce");
            model.State.AddExperience(model.State.RequiredExperience);
            draftModel.OfferWeighted(new[]{drone},new[]{1},1,0);
            Assert.That(system.Choose(draftModel.ChoiceRevision,drone),Is.False);
            // 从另一轮干净状态验证合法武器独立升满。
            model.State=new SurvivorRunState(10,5);upgradeSystem.BeginRun();weaponUpgradeSystem.BeginRun();draftSystem.BeginRun(config.UpgradeRefreshes,123);weaponSystem.BeginRun(config.WeaponSlots);
            for(int i=0;i<3;i++)GrantModifier("RiflePierce");
            model.State.AddExperience(model.State.RequiredExperience);Call("Offer");
            Assert.That(draftModel.Choices,Has.No.Member(rifle));
            Assert.That(draftModel.Choices,Has.No.Member(drone));
            Assert.That(system.Choose(draftModel.ChoiceRevision,rifle),Is.False);
        }
        [Test] public void ModifierShotSnapshotsAreIndependentPerWeapon()
        {
            GrantModifier("RiflePierce");
            Call("Shoot",Vector2.zero,Vector2.up,config.WeaponLevel("Rifle",1),"Rifle");
            var shots=Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets");
            var first=shots.Values.Single();Assert.That(first.RemainingHits,Is.EqualTo(2));
            GrantModifier("RiflePierce");Assert.That(first.RemainingHits,Is.EqualTo(2),"在途弹不追改");
            weaponSystem.TryUpgradeWeapon("Drone");
            Call("Shoot",Vector2.zero,Vector2.up,config.WeaponLevel("Drone",1),"Drone");
            Assert.That(shots.Values.Single(b=>b.SourceWeaponId=="survivor.drone").RemainingHits,Is.EqualTo(1));
        }
        [Test] public void PiercingHitsNearEnemyFirstAndNeverRepeatsSameEnemy()
        {
            GrantModifier("RiflePierce");
            var foes=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            foes.Add(90,new ArcadeEnemyRuntime{Id=90,Health=100,Position=new Vector2(0,.7f)});
            foes.Add(1,new ArcadeEnemyRuntime{Id=1,Health=100,Position=new Vector2(0,1.8f)});
            Call("Shoot",Vector2.zero,Vector2.up,config.WeaponLevel("Rifle",1),"Rifle");
            Call("AdvanceBullets",.05f);Assert.That(foes[90].Health,Is.EqualTo(64));Assert.That(foes[1].Health,Is.EqualTo(100));
            Call("AdvanceBullets",.01f);Assert.That(foes[90].Health,Is.EqualTo(64));
            Call("AdvanceBullets",.1f);Assert.That(foes[1].Health,Is.EqualTo(64));Assert.That(Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets"),Is.Empty);
        }
        [Test] public void ExplosionExcludesDirectTargetAndOnlyTriggersOnce()
        {
            GrantModifier("RifleExplosion");GrantModifier("RiflePierce");
            var foes=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            foes.Add(90,new ArcadeEnemyRuntime{Id=90,Health=100,Position=new Vector2(0,.7f)});
            foes.Add(91,new ArcadeEnemyRuntime{Id=91,Health=100,Position=new Vector2(1.2f,.7f)});
            foes.Add(92,new ArcadeEnemyRuntime{Id=92,Health=100,Position=new Vector2(0,2.5f)});
            Call("Shoot",Vector2.zero,Vector2.up,config.WeaponLevel("Rifle",1),"Rifle");
            Call("AdvanceBullets",.06f);Assert.That(foes[90].Health,Is.EqualTo(64));Assert.That(foes[91].Health,Is.EqualTo(88));Assert.That(foes[92].Health,Is.EqualTo(100));
            Call("AdvanceBullets",.12f);Assert.That(foes[91].Health,Is.EqualTo(88));
        }
        [Test] public void SplitChildrenDoNotRecurseAndRespectBudget()
        {
            GrantModifier("RifleSplit");GrantModifier("RiflePierce");
            var foes=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");foes.Add(90,new ArcadeEnemyRuntime{Id=90,Health=1000,Position=new Vector2(0,.7f)});
            Call("Shoot",Vector2.zero,Vector2.up,config.WeaponLevel("Rifle",1),"Rifle");Call("AdvanceBullets",.06f);
            var shots=Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets");
            Assert.That(shots.Count,Is.EqualTo(3));var children=shots.Values.Where(b=>b.Damage<36).ToArray();Assert.That(children.Length,Is.EqualTo(2));
            foreach(var child in children){Assert.That(child.RemainingHits,Is.EqualTo(1));Assert.That(child.HitEnemyIds,Does.Contain(90));}
            foes.Clear();
            foreach(var child in children){int id=100+child.Id;foes.Add(id,new ArcadeEnemyRuntime{Id=id,Health=100,Position=child.Position+child.Velocity.normalized*.5f});}
            Call("AdvanceBullets",.06f);
            Assert.That(shots.Count,Is.LessThanOrEqualTo(1),"子弹不得继续分裂");
            system.Stop();Assert.That(shots,Is.Empty);
        }
        [Test] public void ModifierBudgetsPreservePrimaryFireAndBlastDamage()
        {
            GrantModifier("RifleSplit");
            var foes=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            foes.Add(90,new ArcadeEnemyRuntime{Id=90,Health=100000,Position=new Vector2(0,.7f)});
            for(int i=0;i<30;i++){Call("Shoot",Vector2.zero,Vector2.up,config.WeaponLevel("Rifle",1),"Rifle");Call("AdvanceBullets",.001f);}
            var shots=Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets");
            Assert.That(shots.Count,Is.EqualTo(config.MaxSplitProjectiles));
            while(shots.Count<config.MaxProjectiles)Call("Shoot",new Vector2(8,8),Vector2.up,config.WeaponLevel("Rifle",1),"Rifle");
            Assert.That(Call("CanFirePrimary"),Is.True);Assert.That(shots.Count,Is.EqualTo(config.MaxProjectiles-1));
            // 两个分支互斥，另起独立战斗验证爆炸预算，避免旧分裂弹继续命中干扰范围伤害断言。
            Cleanup();Setup();GrantModifier("RifleExplosion");
            foes=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            foes.Add(90,new ArcadeEnemyRuntime{Id=90,Health=100000,Position=new Vector2(0,.7f)});
            foes.Add(91,new ArcadeEnemyRuntime{Id=91,Health=100000,Position=new Vector2(1.2f,.7f)});
            for(int i=0;i<30;i++){Call("Shoot",Vector2.zero,Vector2.up,config.WeaponLevel("Rifle",1),"Rifle");Call("AdvanceBullets",.001f);}
            Assert.That(Get<System.Collections.ICollection>("modifierBlasts").Count,Is.EqualTo(config.MaxBlastEffects));
            Assert.That(foes[91].Health,Is.EqualTo(100000-30*12),"视觉预算满后伤害不能丢");
            system.Stop();Assert.That(Get<System.Collections.ICollection>("modifierBlasts").Count,Is.Zero);
        }
        [Test] public void FullBudgetWithoutValidShotKeepsChildren()
        {
            GrantModifier("RifleSplit");
            var foes=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            foes.Add(90,new ArcadeEnemyRuntime{Id=90,Health=100000,Position=new Vector2(0,.7f)});
            for(int i=0;i<20;i++){Call("Shoot",Vector2.zero,Vector2.up,config.WeaponLevel("Rifle",1),"Rifle");Call("AdvanceBullets",.001f);}
            var shots=Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets");
            while(shots.Count<config.MaxProjectiles)Call("Shoot",new Vector2(8,8),Vector2.up,config.WeaponLevel("Rifle",1),"Rifle");
            int children=Get<int>("splitShotCount");foes.Clear();Call("Fire");
            Assert.That(shots.Count,Is.EqualTo(config.MaxProjectiles));Assert.That(Get<int>("splitShotCount"),Is.EqualTo(children));
            foes.Add(90,new ArcadeEnemyRuntime{Id=90,Health=100000,Position=new Vector2(0,.7f)});Set("spatialFrameReady",false);
            magazineModel.ReloadRemaining=2;magazineModel.Rounds=0;Call("Fire");
            Assert.That(Get<int>("splitShotCount"),Is.EqualTo(children));
            magazineModel.ReloadRemaining=0;magazineModel.Rounds=1;Call("Fire");
            Assert.That(shots.Count,Is.EqualTo(config.MaxProjectiles));Assert.That(Get<int>("splitShotCount"),Is.EqualTo(children-1));
        }
        [Test] public void InFlightExplosionAndSplitKeepLaunchLevel()
        {
            foreach(string branch in new[]{"RifleExplosion","RifleSplit"}){
                Cleanup();Setup();GrantModifier(branch);
                Call("Shoot",Vector2.zero,Vector2.up,config.WeaponLevel("Rifle",1),"Rifle");
                GrantModifier(branch);
                var foes=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
                foes.Add(90,new ArcadeEnemyRuntime{Id=90,Health=100,Position=new Vector2(0,.7f)});
                foes.Add(91,new ArcadeEnemyRuntime{Id=91,Health=100,Position=new Vector2(1.2f,.7f)});
                Call("AdvanceBullets",.06f);
                Assert.That(foes[91].Health,Is.EqualTo(branch=="RifleExplosion"?88:100));
                var shots=Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets");
                Assert.That(shots.Count,Is.EqualTo(branch=="RifleSplit"?2:0));
                Assert.That(shots.Values.All(b=>b.Damage==12),Is.True);
            }
        }
        [Test] public void ModifierShotsAndBlastRespectSolidObstacles()
        {
            GrantModifier("RiflePierce");GrantModifier("RifleExplosion");
            var foes=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            foes.Add(90,new ArcadeEnemyRuntime{Id=90,Health=100,Position=new Vector2(0,2.5f)});
            Set("obstacles",new[]{new ArcadeObstacleDefinition(0,.2f,10,.05f,true)});
            Call("Shoot",Vector2.zero,Vector2.up,config.WeaponLevel("Rifle",1),"Rifle");Call("AdvanceBullets",.25f);
            Assert.That(foes[90].Health,Is.EqualTo(100));Assert.That(Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets"),Is.Empty);
            foes.Clear();foes.Add(90,new ArcadeEnemyRuntime{Id=90,Health=100,Position=new Vector2(0,.7f)});
            foes.Add(91,new ArcadeEnemyRuntime{Id=91,Health=100,Position=new Vector2(1.2f,.7f)});
            Set("obstacles",new[]{new ArcadeObstacleDefinition(.6f,.7f,.05f,3,true)});
            Call("Shoot",Vector2.zero,Vector2.up,config.WeaponLevel("Rifle",1),"Rifle");Call("AdvanceBullets",.06f);
            Assert.That(foes[91].Health,Is.EqualTo(100),"范围伤害不能穿实体障碍");
        }
        [Test] public void SimultaneousModifierShotsCommitOneKillAndDrop()
        {
            GrantModifier("RifleExplosion");GrantModifier("RiflePierce");
            var foes=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            foes.Add(90,new ArcadeEnemyRuntime{Id=90,Health=1,MaxHealth=1,Position=new Vector2(0,.7f)});
            for(int i=0;i<4;i++)Call("Shoot",Vector2.zero,Vector2.up,config.WeaponLevel("Rifle",1),"Rifle");
            Call("AdvanceBullets",.06f);
            Assert.That(model.Kills,Is.EqualTo(1));
            Assert.That(Get<Dictionary<int,(Vector2 Position,long Experience)>>("drops").Values.Sum(x=>x.Experience),Is.EqualTo(config.ExperiencePerKill));
        }
        /// <summary>无人机不接受弹丸强化，历史等级也不应影响新发射的子弹。</summary>
        [Test] public void DroneRejectsAllProjectileModifiersAndIgnoresLegacyLevels()
        {
            weaponSystem.TryUpgradeWeapon("Drone");
            foreach(var effect in new[]{"Pierce","Explosion","Split"})
                Assert.That(config.Upgrades.Any(x=>x.Kind=="Drone"+effect),Is.False);
            model.State.AddExperience(model.State.RequiredExperience);Call("Offer");
            Assert.That(draftModel.Choices.Any(id=>config.Upgrades[id-1].IsModifier&&config.Upgrades[id-1].TargetWeapon=="Drone"),Is.False);
            Call("Shoot",Vector2.zero,Vector2.up,config.WeaponLevel("Drone",1),"Drone");
            var shot=Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets").Values.Single();
            Assert.That(shot.RemainingHits,Is.EqualTo(1));
            var snapshot=Get<System.Collections.IDictionary>("modifierShots")[shot.Id];var type=snapshot.GetType();
            Assert.That(type.GetField("SplitCount").GetValue(snapshot),Is.EqualTo(0));
            Assert.That(type.GetField("BlastDamage").GetValue(snapshot),Is.EqualTo(0));
        }
        /// <summary>每级只增加一条步枪弹道，每颗扣一发；无人机仍为单弹。</summary>
        [Test] public void RifleMultishotAddsOneLanePerLevelAndConsumesMatchingRounds()
        {
            var foes=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            foes.Add(90,new ArcadeEnemyRuntime{Id=90,Health=1000,Position=new Vector2(0,3)});
            var shots=Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets");
            for(int level=1;level<=4;level++){
                GrantModifier("RifleMultishot");shots.Clear();Set("fireClock",0f);
                magazineModel.Capacity=30;magazineModel.Rounds=30;magazineModel.ReloadRemaining=0;
                Call("Fire");Assert.That(shots.Count,Is.EqualTo(level+1));
                Assert.That(magazineModel.Rounds,Is.EqualTo(30-level-1));
                Assert.That(shots.Values.All(b=>b.Damage==config.WeaponLevel("Rifle",1).Damage),Is.True);
                Assert.That(shots.Values.Sum(b=>b.Velocity.x),Is.EqualTo(0).Within(.001));
                var angles=shots.Values.Select(b=>Mathf.Atan2(b.Velocity.x,b.Velocity.y)*Mathf.Rad2Deg).OrderBy(a=>a).ToArray();
                for(int i=1;i<angles.Length;i++)Assert.That(angles[i]-angles[i-1],Is.EqualTo(6).Within(.001));
            }
            Assert.That(config.Upgrades.Any(u=>u.Kind=="DroneMultishot"),Is.False);
            shots.Clear();Call("Shoot",Vector2.zero,Vector2.up,config.WeaponLevel("Drone",1),"Drone");
            Assert.That(shots.Count,Is.EqualTo(1));
            model.State.AddExperience(model.State.RequiredExperience);Call("Offer");
            Assert.That(draftModel.Choices,Has.No.Member(ModifierId("RifleMultishot")));
        }
        /// <summary>预算只剩一个位置仍能发射，且不会超额或额外扣弹。</summary>
        [Test] public void MultishotRespectsCapacityAndCopiesPiercingToEachLane()
        {
            for(int i=0;i<4;i++)GrantModifier("RifleMultishot");
            GrantModifier("RiflePierce");GrantModifier("RifleExplosion");
            var foes=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            foes.Add(90,new ArcadeEnemyRuntime{Id=90,Health=1000,Position=new Vector2(0,3)});
            var shots=Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets");
            Call("Fire");Assert.That(shots.Count,Is.EqualTo(5));
            Assert.That(shots.Values.All(b=>b.RemainingHits==2),Is.True);
            var snapshots=Get<System.Collections.IDictionary>("modifierShots");
            foreach(var shot in shots.Values){
                var snapshot=snapshots[shot.Id];var type=snapshot.GetType();
                Assert.That(type.GetField("SplitCount").GetValue(snapshot),Is.EqualTo(0));
                Assert.That(type.GetField("BlastDamage").GetValue(snapshot),Is.EqualTo(12));
            }
            shots.Clear();
            while(shots.Count<config.MaxProjectiles-1)Call("Shoot",new Vector2(10,10),Vector2.up,config.WeaponLevel("Rifle",1),"Rifle");
            int ammo=magazineModel.Rounds;Set("fireClock",0f);Call("Fire");
            Assert.That(shots.Count,Is.EqualTo(config.MaxProjectiles));
            Assert.That(magazineModel.Rounds,Is.EqualTo(ammo-1));
            var last=shots.Values.OrderByDescending(b=>b.Id).First();
            Assert.That(last.Velocity.x,Is.EqualTo(0).Within(.001));
            Set("fireClock",0f);Call("Fire");Assert.That(magazineModel.Rounds,Is.EqualTo(ammo-1));
        }
        /// <summary>双向分支互斥不影响继续升级或叠加穿透、多重；旧请求也必须被拒绝。</summary>
        [Test] public void BodyBranchLocksRivalButKeepsChosenUpgrades()
        {
            foreach(var chosen in new[]{"RifleExplosion","RifleSplit"}){
                model.State=new SurvivorRunState(10,5);upgradeSystem.BeginRun();weaponUpgradeSystem.BeginRun();draftSystem.BeginRun(config.UpgradeRefreshes,123);weaponSystem.BeginRun(config.WeaponSlots);
                string rival=chosen=="RifleExplosion"?"RifleSplit":"RifleExplosion";
                GrantModifier(chosen);
                int rivalId=ModifierId(rival);
                Assert.That(CallWeapon("CanChooseModifier",config.Upgrades[rivalId-1],rivalId),Is.False);
                GrantModifier(chosen);GrantModifier(chosen);
                GrantModifier("RiflePierce");GrantModifier("RifleMultishot");
                model.State.AddExperience(model.State.RequiredExperience);Call("Offer");
                Assert.That(draftModel.Choices,Has.No.Member(rivalId));
                draftModel.OfferWeighted(new[]{rivalId},new[]{1},1,0);
                Assert.That(system.Choose(draftModel.ChoiceRevision,rivalId),Is.False);
                int id=ModifierId(chosen);Assert.That(CallWeapon("CanChooseModifier",config.Upgrades[id-1],id),Is.False);
            }
        }
        /// <summary>齐射数量受剩余弹药约束，每颗扣一发，打空后正常换弹。</summary>
        [Test] public void MultishotConsumesActualRoundsAndReloadsAfterPartialVolley()
        {
            for(int i=0;i<4;i++)GrantModifier("RifleMultishot");
            var foes=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            foes.Add(90,new ArcadeEnemyRuntime{Id=90,Health=1000,Position=new Vector2(0,3)});
            var shots=Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets");
            for(int rounds=1;rounds<=5;rounds++){
                shots.Clear();Set("fireClock",0f);magazineModel.Rounds=rounds;magazineModel.Capacity=30;magazineModel.ReloadRemaining=0;
                Call("Fire");Assert.That(shots.Count,Is.EqualTo(rounds));
                Assert.That(magazineModel.Rounds,Is.Zero);Assert.That(magazineModel.ReloadRemaining,Is.GreaterThan(0));
                Set("fireClock",0f);Call("Fire");Assert.That(shots.Count,Is.EqualTo(rounds));
            }
        }
        private int ModifierId(string kind)
        {
            int index=config.Upgrades.ToList().FindIndex(x=>x.Kind==kind);
            Assert.That(index,Is.GreaterThanOrEqualTo(0),"缺少正式强化："+kind);return index+1;
        }
        private void GrantModifier(string kind)
        {
            int id=ModifierId(kind);model.State.AddExperience(model.State.RequiredExperience);
            draftModel.OfferWeighted(new[]{id},new[]{1},1,0);
            Assert.That(system.Choose(draftModel.ChoiceRevision,id),Is.True);
        }
        private object CallUpgrade(string name,params object[] args)=>typeof(SurvivorUpgradeSystem).GetMethod(name,Flags).Invoke(upgradeSystem,args);
        private object CallWeapon(string name,params object[] args)=>typeof(SurvivorWeaponSystem).GetMethod(name,Flags).Invoke(architecture.GetSystem<SurvivorWeaponSystem>(),args);
        [SetUp] public void Setup()
        {
            architecture=new Game();model=new SurvivorModel();upgradeModel=new SurvivorUpgradeModel();weaponUpgradeModel=new SurvivorWeaponUpgradeModel();draftModel=new SurvivorDraftModel();droneModel=new SurvivorDroneModel();magazineModel=new SurvivorMagazineModel();architecture.RegisterModel(model);architecture.RegisterModel(new SurvivorWeaponModel());architecture.RegisterModel(new SurvivorEnemyModel());architecture.RegisterModel(new SurvivorEnemyEntryModel());architecture.RegisterModel(new SurvivorEnemyAuraModel());architecture.RegisterModel(new SurvivorEnemyAbilityModel());architecture.RegisterModel(upgradeModel);architecture.RegisterModel(weaponUpgradeModel);architecture.RegisterModel(draftModel);architecture.RegisterModel(droneModel);architecture.RegisterModel(magazineModel);architecture.RegisterModel(new MapSceneModel());
            SurvivorTestRuntimeAccess.EnsureCombatArchitecture(architecture);
            playerModel=architecture.GetModel<SurvivorPlayerModel>();
            var provider=new LubanRuntimeConfigProvider(()=>new Tables(name=>new ByteBuf(File.ReadAllBytes(Path.Combine(Application.dataPath,"Game/Config",name+".bytes")))));
            architecture.RegisterUtility<IRuntimeConfigProvider>(provider);
            economy=new SurvivorEconomySystem();architecture.RegisterSystem(economy);
            magazineSystem=architecture.GetSystem<SurvivorMagazineSystem>();
            weaponSystem=architecture.GetSystem<SurvivorWeaponSystem>();
            upgradeSystem=architecture.GetSystem<SurvivorUpgradeSystem>();
            weaponUpgradeSystem=architecture.GetSystem<SurvivorWeaponUpgradeSystem>();
            draftSystem=architecture.GetSystem<SurvivorDraftSystem>();
            Assert.That(provider.TryGetSurvivor(out config,out var error),Is.True,error);Assert.That(provider.TryGetArcadeCatalog(out var catalog,out error),Is.True,error);Assert.That(provider.TryGetEnemy(config.EnemyId,out var enemy,out error),Is.True,error);
            system=new SurvivorSystem();((ICanSetArchitecture)system).SetArchitecture(architecture);view=new TestView();input=new PlayerInputCtrl();root=Path.Combine(Path.GetTempPath(),"SurvivorRuntimeTests-"+Guid.NewGuid().ToString("N"));
            architecture.RegisterSystem(system);
            var support=catalog.SupportVisuals.Single(x=>x.ProductId=="arcade.support.drone");
            var droneVisual=new ArcadePowerupDefinition("survivor.drone",global::ArcadePowerupBehavior.Drone,support.ActiveVisualPrefabAddress,false,new Vector3(0,1.6f,0),0,0,0,0,0,0);
            weaponSystem.Configure(config,catalog,catalog.Weapons.Single(x=>x.Id==config.WeaponId),droneVisual,Array.Empty<ArcadeObstacleDefinition>(),view,view,view);
            upgradeSystem.Configure(config);weaponUpgradeSystem.Configure(config);draftSystem.Configure(config);upgradeSystem.BeginRun();weaponUpgradeSystem.BeginRun();draftSystem.BeginRun(config.UpgradeRefreshes,123);magazineSystem.Configure(config);
            Set("config",config);Set("catalog",catalog);Set("layout",config.Layout);Set("weapon",catalog.Weapons.Single(x=>x.Id==config.WeaponId));Set("enemyConfig",enemy);Set("obstacles",Array.Empty<ArcadeObstacleDefinition>());Set("view",view);Set("input",input);Set("store",new SurvivorResultFileStore(1,root));Set("runId",123L);
            model.State=new SurvivorRunState(config.InitialExperienceThreshold,config.ExperienceThresholdGrowth);weaponSystem.BeginRun(config.WeaponSlots);magazineSystem.BeginRun();model.Active=true;playerModel.Health=playerModel.MaximumHealth=config.PlayerMaxHealth;
            SurvivorTestRuntimeAccess.ConfigureWeaponFeatures(architecture,config,catalog,view,Array.Empty<ArcadeObstacleDefinition>());
            SurvivorTestRuntimeAccess.ConfigureEnemyFeatures(architecture,config,catalog,view,Array.Empty<ArcadeObstacleDefinition>(),model);
            draftSystem.BeginRun(config.UpgradeRefreshes,123);
        }
        [TearDown] public void Cleanup(){system.Stop();input.Dispose();if(Directory.Exists(root))Directory.Delete(root,true);}
        /// <summary>拾取状态集中在普通运行模块内，不新增独立逐帧系统。</summary>
        [Test] public void PickupRuntimeOwnsDropStateWithoutAddingFrameSystem()
        {
            var runtimeType=typeof(SurvivorSystem).Assembly.GetType("Game.SurvivorPickupRuntime");
            Assert.That(runtimeType,Is.Not.Null,"拾取状态应由独立的运行模块承载");
            Assert.That(typeof(AbstractSystem).IsAssignableFrom(runtimeType),Is.False,"模块不能注册第二个逐帧更新");
            var runtimeField=typeof(SurvivorSystem).GetField("pickupRuntime",Flags);
            Assert.That(runtimeField,Is.Not.Null,"战斗系统应持有唯一拾取运行模块");
            Assert.That(runtimeField.GetValue(system),Is.Not.Null);
            foreach(string fieldName in new[]{"drops","goldDrops","experienceDropIds","goldDropIds","globalPickupInterval","globalGoldThroughId","goldRetryRemaining"})
            {
                Assert.That(runtimeType.GetField(fieldName,Flags),Is.Not.Null,$"运行模块必须拥有 {fieldName}");
                Assert.That(typeof(SurvivorSystem).GetField(fieldName,Flags),Is.Null,$"战斗系统不能继续拥有 {fieldName}");
            }
        }
        /// <summary>敌人实体归敌人 Model，爬出与光环状态归各自 QFramework Model/System。</summary>
        [Test] public void EnemyFeaturesUseExplicitQFrameworkOwners()
        {
            Assert.That(typeof(AbstractSystem).IsAssignableFrom(typeof(SurvivorEnemySystem)),Is.True);
            Assert.That(architecture.GetSystem<SurvivorEnemySystem>(),Is.Not.Null);
            Assert.That(architecture.GetSystem<SurvivorEnemyEntrySystem>(),Is.Not.Null);
            Assert.That(architecture.GetSystem<SurvivorEnemyAuraSystem>(),Is.Not.Null);
            foreach(string fieldName in new[]{"enemies","enemyRoster","enemyRandom","enemyConfigs","navigation","sizedNavigation","presentedEnemies","enemySpatial","enemyCandidates","pickupNavigation"})
            {
                Assert.That(typeof(SurvivorEnemyModel).GetField(fieldName,Flags),Is.Not.Null,$"敌人 Model 必须拥有 {fieldName}");
                Assert.That(typeof(SurvivorSystem).GetField(fieldName,Flags),Is.Null,$"战斗系统不能直接持有 {fieldName}");
            }
            Assert.That(typeof(ArcadeEnemyRuntime).GetField("GroundEntry",Flags),Is.Null,"爬出状态由 Entry Model 按敌人 ID 管理");
            Assert.That(typeof(SurvivorEnemyEntryModel).GetField("Crawls",Flags),Is.Not.Null);
            Assert.That(typeof(SurvivorEnemyEntryModel).GetField("ActiveIds",Flags),Is.Not.Null);
            Assert.That(typeof(SurvivorEnemyAuraModel).GetField("ElapsedBySource",Flags),Is.Not.Null);
        }
        /// <summary>状态定义、实例和时钟由独立注册系统拥有，不再塞进敌人运行状态。</summary>
        [Test] public void StatusEffectSystemOwnsStatusStateWithoutAddingFrameUpdate()
        {
            var type=typeof(SurvivorSystem).Assembly.GetType("Game.SurvivorStatusEffectSystem");
            Assert.That(type,Is.Not.Null);Assert.That(typeof(AbstractSystem).IsAssignableFrom(type),Is.True);
            Assert.That(architecture.GetSystem<SurvivorStatusEffectSystem>(),Is.Not.Null);
            foreach(string fieldName in new[]{"elementStatuses","elementStatusIds","enchantments"})
            {
                Assert.That(type.GetField(fieldName,Flags),Is.Null);
            Assert.That(typeof(SurvivorEnemyModel).GetField(fieldName,Flags),Is.Null);
                Assert.That(typeof(SurvivorSystem).GetField(fieldName,Flags),Is.Null);
            }
        }
        /// <summary>弹丸与武器冷却由单一武器模块持有，不新增逐帧系统。</summary>
        [Test] public void WeaponRuntimeOwnsProjectileAndWeaponStateWithoutAddingFrameSystem()
        {
            var runtimeType=typeof(SurvivorSystem).Assembly.GetType("Game.SurvivorWeaponRuntime");
            Assert.That(runtimeType,Is.Not.Null,"武器和弹丸状态应由独立运行模块承载");
            Assert.That(typeof(AbstractSystem).IsAssignableFrom(runtimeType),Is.False,"模块不能注册第二个逐帧更新");
            var runtimeField=typeof(SurvivorSystem).GetField("weaponRuntime",Flags);
            Assert.That(runtimeField,Is.Not.Null,"战斗系统应持有唯一武器运行模块");
            Assert.That(runtimeField.GetValue(system),Is.Not.Null);
            foreach(string fieldName in new[]{"bullets","expiredBullets","fireClock","fireSequence","rifleFacingTarget","dronePosition","droneFacing","droneFireClock","modifierShots","pendingSplitShots","modifierHits","blastCandidates","modifierBlasts","splitShotCount","droneFlameElapsed","droneFlameFraction","droneFlameEmitting","droneFlameCandidates","droneFlameTargets","molotovFlights","molotovZones","molotovCandidates","molotovClock","slimeBottleFlights","slimeBottleZones","slimeBottleCandidates","slimeBottleClock","missileTargets","missileNeighbors","missileRetry","missileAge","missileSearchOffset","missileImpact","armedMissile"})
            {
                Assert.That(runtimeType.GetField(fieldName,Flags),Is.Not.Null,$"运行模块必须拥有 {fieldName}");
                Assert.That(typeof(SurvivorSystem).GetField(fieldName,Flags),Is.Null,$"战斗系统不能直接持有 {fieldName}");
            }
        }
        /// <summary>武器运行模块在原战斗帧推进一次，停止时清空运行状态。</summary>
        [Test] public void WeaponRuntimeAdvancesFromBattleFrameAndStops()
        {
            UIHelper.ResetForTests();architecture.RegisterModel(new AppStateModel());
            architecture.GetModel<AppStateModel>().CurrentState.Value=AppState.Playing;
            Set("spawnClock",100f);Set("spawningEnabled",false);
            magazineModel.Capacity=30;magazineModel.Rounds=0;magazineModel.ReloadDuration=2;magazineModel.ReloadRemaining=1;
            Call("TickFrame",.05f);
            Assert.That(magazineModel.ReloadRemaining,Is.EqualTo(.95f).Within(.0001f),"武器帧必须由战斗唯一入口推进");
            var bullets=Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets");
            bullets.Add(99,new ArcadeProjectileRuntime{Id=99});system.Stop();
            Assert.That(bullets,Is.Empty,"退出应由武器运行模块释放弹丸状态");
        }
        /// <summary>省略主武器攻击能力时，战斗帧仍推进，满弹也不会自动开火。</summary>
        [Test] public void BattleFrameAdvancesWithoutPrimaryAttack()
        {
            UIHelper.ResetForTests();
            var app = new AppStateModel();
            architecture.RegisterModel(app);
            app.CurrentState.Value = AppState.Playing;
            Set("spawningEnabled", false);
            var enemy = new ArcadeEnemyRuntime { Id = 901, Health = 100, MaxHealth = 100, Position = playerModel.Position + Vector2.up * 2 };
            Get<Dictionary<int, ArcadeEnemyRuntime>>("enemies").Add(enemy.Id, enemy);
            int rounds = magazineModel.Rounds;
            var elapsed = model.State.ElapsedSeconds;

            Call("TickFrame", .05f);

            Assert.That(model.State.ElapsedSeconds, Is.GreaterThan(elapsed));
            Assert.That(magazineModel.Rounds, Is.EqualTo(rounds));
            Assert.That(weaponSystem.ProjectileCount, Is.Zero);
        }

        /// <summary>经验与金币拾取重复更新时复用同一 ID 缓冲区，退出只清内容不替换实例。</summary>
        [Test] public void DropUpdateReusesStableScratchBuffers()
        {
            var pickupRuntime=typeof(SurvivorSystem).GetField("pickupRuntime",Flags).GetValue(system);
            var runtimeType=pickupRuntime.GetType();
            var experienceIdsField=runtimeType.GetField("experienceDropIds",Flags);
            var goldIdsField=runtimeType.GetField("goldDropIds",Flags);
            Assert.That(experienceIdsField,Is.Not.Null,"经验拾取必须持有可复用的 ID 缓冲区");
            Assert.That(goldIdsField,Is.Not.Null,"金币拾取必须持有独立可复用的 ID 缓冲区");
            var experienceIds=experienceIdsField.GetValue(pickupRuntime);
            var goldIds=goldIdsField.GetValue(pickupRuntime);
            Assert.That(experienceIds,Is.TypeOf<List<int>>());
            Assert.That(goldIds,Is.TypeOf<List<int>>());

            model.State=new SurvivorRunState(1000,config.ExperienceThresholdGrowth);
            var drops=Get<Dictionary<int,(Vector2 Position,long Experience)>>("drops");
            drops.Add(502,(Vector2.zero,7));drops.Add(501,(Vector2.zero,11));Set("player",Vector2.zero);
            Call("TickExperienceDrops",false);Call("TickExperienceDrops",false);
            Assert.That(drops,Is.Empty);Assert.That(model.State.Experience,Is.EqualTo(18));
            Assert.That(experienceIdsField.GetValue(pickupRuntime),Is.SameAs(experienceIds));

            SetEconomy("goldStore",new SurvivorGoldFileStore(1,root));
            Assert.That(economy.BeginRun(out _,out var beginErrorDetail),Is.True,beginErrorDetail);
            var coins=Get<Dictionary<int,Vector2>>("goldDrops");coins.Add(700,Vector2.zero);
            Call("TickGold",.1f);Call("TickGold",.1f);
            Assert.That(coins,Is.Empty);Assert.That(model.CollectedGold,Is.EqualTo(1));
            Assert.That(goldIdsField.GetValue(pickupRuntime),Is.SameAs(goldIds));

            system.Stop();
            Assert.That(((List<int>)experienceIds).Count,Is.Zero);
            Assert.That(((List<int>)goldIds).Count,Is.Zero);
        }
        /// <summary>已开局的账本不可替换时保留现场金币，恢复可写后冷却重试只提交一次。</summary>
        [Test] public void GoldWriteFailureKeepsDropUntilCooldownRetrySucceeds()
        {
            var gold=new SurvivorGoldFileStore(1,root);SetEconomy("goldStore",gold);
            Assert.That(economy.BeginRun(out _,out var beginErrorDetail),Is.True,beginErrorDetail);
            var coins=Get<Dictionary<int,Vector2>>("goldDrops");coins.Add(701,Vector2.zero);Set("player",Vector2.zero);
            var path=Path.Combine(root,"Saves","survivor-gold-1.json");var previous=File.ReadAllText(path);
            try
            {
                File.SetAttributes(path,FileAttributes.ReadOnly);
                Assert.That(gold.TryCollect(GetEconomy<string>("goldRunToken")+":1",out _,out _,out var errorDetail),Is.False,"必须制造实际落盘失败");
                // 同一错误已经提示过，避免本测试启动无关的浮动提示资源加载。
                typeof(SurvivorSystem).GetProperty("LastError").SetValue(system,errorDetail);
                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"\[SurvivorEconomySystem\] CollectRunGold/WalletTransactionFailed:"));
                Call("TickGold",.1f);
                Assert.That(coins.Count,Is.EqualTo(1));Assert.That(view.RemovedDrops,Is.Zero);
                Assert.That(model.CollectedGold,Is.Zero);Assert.That(model.TotalGold,Is.Zero);Assert.That(view.GoldFeedbacks,Is.Zero,"失败不能播放成功反馈");
                Assert.That(File.ReadAllText(path),Is.EqualTo(previous));
            }
            finally { File.SetAttributes(path,FileAttributes.Normal); }
            Call("TickGold",1f);Assert.That(coins.Count,Is.EqualTo(1));Assert.That(view.RemovedDrops,Is.Zero);
            Call("TickGold",1.1f);Call("TickGold",.1f);
            Assert.That(coins,Is.Empty);Assert.That(view.RemovedDrops,Is.EqualTo(1));Assert.That(view.GoldFeedbacks,Is.EqualTo(1),"重试成功仅反馈一次");
            Assert.That(model.CollectedGold,Is.EqualTo(1));Assert.That(model.TotalGold,Is.EqualTo(1));
            Assert.That(gold.TryRead(out var balance,out _,out var readErrorDetail),Is.True,readErrorDetail);Assert.That(balance,Is.EqualTo(1));
        }
        /// <summary>真实金币拾取落盘后才移除；重复Tick不能重复入账，重开保留余额。</summary>
        [Test] public void GoldPickupPersistsBeforeRemovalAndNewRunKeepsBalance()
        {
            SetEconomy("goldStore",new SurvivorGoldFileStore(1,root));
            Assert.That(economy.BeginRun(out _,out var beginErrorDetail),Is.True,beginErrorDetail);
            var coins=Get<Dictionary<int,Vector2>>("goldDrops");coins.Add(700,Vector2.zero);
            Set("player",Vector2.zero);Call("TickGold",.1f);Call("TickGold",.1f);
            Assert.That(view.GoldFeedbacks,Is.EqualTo(1),"成功领取必须反馈且不能重播");Assert.That(view.LastGoldPosition,Is.EqualTo(Vector2.zero));
            Assert.That(coins,Is.Empty);Assert.That(model.CollectedGold,Is.EqualTo(1));Assert.That(model.TotalGold,Is.EqualTo(1));
            Assert.That(new SurvivorGoldFileStore(1,root).TryRead(out var balance,out _,out var errorDetail),Is.True,errorDetail);Assert.That(balance,Is.EqualTo(1));
            Assert.That(economy.BeginRun(out _,out errorDetail),Is.True,errorDetail);Assert.That(model.CollectedGold,Is.Zero);Assert.That(model.TotalGold,Is.EqualTo(1));
        }
        /// <summary>步枪打空30发后停火，换弹完成才重新发射，备弹不限制循环。</summary>
        [Test] public void RifleWaitsForAutomaticReloadAfterThirtyRounds()
        {
            Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Add(901,new ArcadeEnemyRuntime{Id=901,Health=100,Position=new Vector2(2,0)});
            var shots=Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets");
            for(int i=0;i<31;i++){Set("fireClock",0f);Call("Fire");}
            Assert.That(shots.Count,Is.EqualTo(30),"空弹夹必须停火");
            CallMagazine("AdvanceReload",1f);Set("fireClock",0f);Call("Fire");Assert.That(shots.Count,Is.EqualTo(30));
            CallMagazine("AdvanceReload",1f);Set("fireClock",0f);Call("Fire");Assert.That(shots.Count,Is.EqualTo(31));
        }
        /// <summary>据点空仓反馈由每次按键触发，自动换弹期间保持安静。</summary>
        [Test] public void DefenseDryFireSoundsOncePerPressAndSkipsReload()
        {
            int dryFireCues = 0;
            var subscription = architecture.RegisterEvent<DefenseSoundCueEvent>(evt =>
            {
                if (evt.Kind == DefenseSoundCueKind.DryFire) dryFireCues++;
            });
            try
            {
                magazineSystem.BeginRun(1);
                magazineModel.Rounds = 1;
                Assert.That(magazineSystem.TryConsumeRound(), Is.True);

                var aim = playerModel.Position + Vector2.right;
                architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, aim, true);
                Assert.That(dryFireCues, Is.Zero);

                magazineSystem.AdvanceReload(magazineSystem.ReloadDuration);
                Assert.That(magazineSystem.TryConsumeRound(), Is.True);
                architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, aim, true);
                Assert.That(dryFireCues, Is.Zero);

                for (int press = 1; press <= 2; press++)
                {
                    architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, aim, false);
                    architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, aim, true);
                    architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, aim, true);
                    Assert.That(dryFireCues, Is.EqualTo(press));
                }
            }
            finally
            {
                subscription.UnRegister();
            }
        }

        /// <summary>备弹不足时只装剩余弹量，打空停火，主据点可一次恢复两种弹量。</summary>
        [Test] public void DefenseRifleUsesFiniteReserveAndRefillsAtLiveOutpost()
        {
            UIHelper.ResetForTests();
            var app = new AppStateModel();
            architecture.RegisterModel(app);
            app.CurrentState.Value = AppState.Playing;
            var run = new DefenseRunModel();
            architecture.RegisterModel(run);
            architecture.RegisterSystem(new DefenseRunSystem());
            run.Active = true;
            run.Phase = DefenseRunPhase.Playing;
            run.BaseHealth = 100;
            run.BasePosition = playerModel.Position + Vector2.right * 4;

            var provider = architecture.GetUtility<IRuntimeConfigProvider>();
            Assert.That(provider.TryGetDefense(out var defense, out var error), Is.True, error);
            Assert.That(defense.Rule.RifleReserveCapacity, Is.EqualTo(90));
            magazineSystem.BeginRun(defense.Rule.RifleReserveCapacity);
            magazineModel.ReserveRounds = 2;
            while (magazineSystem.Rounds > 0) Assert.That(magazineSystem.TryConsumeRound(), Is.True);
            magazineSystem.AdvanceReload(magazineSystem.ReloadDuration);
            Assert.That(magazineSystem.Rounds, Is.EqualTo(2));
            Assert.That(magazineSystem.Snapshot.ReserveRounds, Is.Zero);
            Assert.That(magazineSystem.TryConsumeRound(), Is.True);
            Assert.That(magazineSystem.TryConsumeRound(), Is.True);
            Assert.That(magazineSystem.IsReloading, Is.False);
            Assert.That(system.TryRequestReload(), Is.False);
            Assert.That(magazineSystem.TryConsumeRound(), Is.False);
            Assert.That(system.TryRequestBaseAmmoRefill(), Is.False, "范围外不能补给");

            run.BasePosition = playerModel.Position + Vector2.right * 3;
            run.BaseHealth = 0;
            run.BaseBuildRemainingSeconds = 1f;
            Assert.That(system.TryRequestBaseAmmoRefill(), Is.False, "施工中的据点不能补给");
            run.BaseBuildRemainingSeconds = 0f;
            run.BaseHealth = 100;
            Assert.That(system.TryRequestBaseAmmoRefill(), Is.True);
            Assert.That(magazineSystem.Rounds, Is.EqualTo(magazineSystem.Capacity));
            Assert.That(magazineSystem.Snapshot.ReserveRounds, Is.EqualTo(90));
            Assert.That(system.TryRequestBaseAmmoRefill(), Is.False, "满弹时不重复补给");
        }

        /// <summary>通过真实选择事务取得指定强化，避免直接改内部层数。</summary>
        private int SelectMagazineUpgrade(string kind)
        {
            int id=Enumerable.Range(1,config.Upgrades.Count).Single(i=>config.Upgrades[i-1].Kind==kind);
            model.State.AddExperience(model.State.RequiredExperience);draftModel.OfferWeighted(new[]{id,1,2},new[]{1,1,1},17,0);
            Assert.That(system.Choose(draftModel.ChoiceRevision,id),Is.True);return id;
        }
        [Test] public void MagazineUpgradeAddsThreeRoundsWithoutRefillingCurrentMagazine()
        {
            CallMagazine("RefreshCapacity");for(int i=0;i<8;i++)Assert.That(CallMagazine("TryConsumeRound"),Is.True);
            int id=SelectMagazineUpgrade("Magazine");SelectMagazineUpgrade("Magazine");
            Assert.That(magazineModel.Rounds,Is.EqualTo(22));Assert.That(magazineModel.Capacity,Is.EqualTo(36));
            Assert.That(system.TryGetRifleUpgradeDetails(id,out var magazine,out var current,out var next),Is.True);
            Assert.That(magazine,Is.True);Assert.That(current,Is.EqualTo(36));Assert.That(next,Is.EqualTo(39));
            for(int i=0;i<22;i++)CallMagazine("TryConsumeRound");CallMagazine("AdvanceReload",2f);Assert.That(magazineModel.Rounds,Is.EqualTo(36));
        }
        [Test] public void ReloadUpgradeKeepsActiveTimerAndStopsAtOneSecond()
        {
            for(int i=0;i<30;i++)CallMagazine("TryConsumeRound");CallMagazine("AdvanceReload",.5f);
            int id=SelectMagazineUpgrade("Reload");Assert.That(magazineModel.ReloadRemaining,Is.EqualTo(1.5f));
            for(int i=0;i<4;i++)SelectMagazineUpgrade("Reload");
            Assert.That(system.TryGetRifleUpgradeDetails(id,out _,out var current,out _),Is.True);Assert.That(current,Is.EqualTo(1));
            CallMagazine("AdvanceReload",1.5f);for(int i=0;i<30;i++)CallMagazine("TryConsumeRound");Assert.That(magazineModel.ReloadRemaining,Is.EqualTo(1f));
            model.State.AddExperience(model.State.RequiredExperience);Call("Offer");Assert.That(draftModel.Choices,Has.No.Member(id));
        }
        [Test] public void ReloadFreezesDuringPauseAndResetsForNewRun()
        {
            UIHelper.ResetForTests();architecture.RegisterModel(new AppStateModel());architecture.GetModel<AppStateModel>().CurrentState.Value=AppState.Playing;
            Set("navigation",new SurvivorNavigation(30.5f,30.5f,.5f,Array.Empty<ArcadeObstacleDefinition>()));Set("spawnClock",100f);
            for(int i=0;i<30;i++)CallMagazine("TryConsumeRound");system.SetPaused(true);Call("TickFrame",.05f);Assert.That(magazineModel.ReloadRemaining,Is.EqualTo(2f));
            system.SetPaused(false);Call("TickFrame",.05f);Assert.That(magazineModel.ReloadRemaining,Is.LessThan(2f));
            system.Stop();Assert.That(magazineModel.Rounds,Is.Zero);Assert.That(magazineModel.ReloadRemaining,Is.Zero);
            model.State=new SurvivorRunState(10,5);CallMagazine("RefreshCapacity");Assert.That(magazineModel.Rounds,Is.EqualTo(30));
        }
        /// <summary>半匣主动换弹沿用原计时，满匣、暂停和重复请求均被拦截。</summary>
        [Test] public void ManualReloadRefillsPartialMagazineAndRejectsInvalidRequests()
        {
            UIHelper.ResetForTests();
            var app = new AppStateModel();
            architecture.RegisterModel(app);
            app.CurrentState.Value = AppState.Playing;
            Assert.That(system.TryRequestReload(), Is.False);
            Assert.That(magazineSystem.TryConsumeRound(), Is.True);
            system.SetPaused(true);
            Assert.That(system.TryRequestReload(), Is.False);
            system.SetPaused(false);
            Assert.That(system.TryRequestReload(), Is.True);
            Assert.That(magazineSystem.CanFire, Is.False);
            magazineSystem.AdvanceReload(.5f);
            var remaining = magazineSystem.ReloadTimeRemaining;
            Assert.That(system.TryRequestReload(), Is.False);
            Assert.That(magazineSystem.ReloadTimeRemaining, Is.EqualTo(remaining));
            magazineSystem.AdvanceReload(remaining);
            Assert.That(magazineSystem.Rounds, Is.EqualTo(magazineSystem.Capacity));
            Assert.That(magazineSystem.CanFire, Is.True);
        }
        [Test] public void MissingTargetAndProjectileBudgetDoNotConsumeAmmoAndDroneKeepsFiring()
        {
            CallMagazine("RefreshCapacity");Call("Fire");Assert.That(magazineModel.Rounds,Is.EqualTo(30));
            Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Add(901,new ArcadeEnemyRuntime{Id=901,Health=100,Position=new Vector2(2,0)});
            var shots=Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets");for(int i=0;i<config.MaxProjectiles;i++)shots.Add(1000+i,new ArcadeProjectileRuntime());
            Call("Fire");Assert.That(magazineModel.Rounds,Is.EqualTo(30));shots.Clear();
            for(int i=0;i<30;i++)CallMagazine("TryConsumeRound");weaponSystem.TryUpgradeWeapon("Drone");Call("TickDrone",.01f);
            Assert.That(shots.Values.Single().SourceWeaponId,Is.EqualTo("survivor.drone"));Assert.That(magazineModel.Rounds,Is.Zero);
        }
        /// <summary>拾取卡展示包含基础半径的真实数值，后续升级持续累加。</summary>
        [Test] public void PickupUpgradeDetailsIncludeBaseRadiusAndCurrentLevels()
        {
            int id=Array.FindIndex(config.Upgrades.ToArray(),x=>x.Kind=="Pickup")+1;
            var method=typeof(SurvivorSystem).GetMethod("TryGetPickupUpgradeDetails");Assert.That(method,Is.Not.Null);
            for(int level=0;level<12;level++)
            {
                object[] args={id,0d,0d};Assert.That(method.Invoke(system,args),Is.True);
                Assert.That((double)args[1],Is.EqualTo(2+level*.25));Assert.That((double)args[2],Is.EqualTo(2+(level+1)*.25));
                model.State.AddExperience(model.State.RequiredExperience);
                draftModel.OfferWeighted(new[]{id,1,2},new[]{1,1,1},17,0);Assert.That(system.Choose(draftModel.ChoiceRevision,id),Is.True);
            }
            object[] other={1,0d,0d};Assert.That(method.Invoke(system,other),Is.False);
        }
        /// <summary>幸存者敌人持续累积，超过旧的存活阈值仍按刷新节奏生成。</summary>
        [Test] public void SpawnContinuesBeyondFormerAliveLimit()
        {
            var enemies=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            for(int i=0;i<125;i++)Call("Spawn");
            Assert.That(enemies.Count,Is.EqualTo(125),"不能因存活数量达到60而停止刷新");
            Assert.That(model.Paused,Is.False);
        }
        [Test] public void GroundSpawnWithNoWalkableFloorWaitsWithoutFailingRun()
        {
            Set("obstacles",new[]{new ArcadeObstacleDefinition(0,0,100,100,true)});
            Call("Spawn");
            Assert.That(Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies"),Is.Empty);
            Assert.That(model.Paused,Is.False);Assert.That(system.LastError,Is.Null);
            Assert.That(model.ResultSnapshot,Is.Null,"配置故障不能伪造失败结算");
            Call("Spawn");Assert.That(Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies"),Is.Empty);
        }
        [TestCase(false)] [TestCase(true)]
        public void SpawnCameraCheckIncludesBodyAndScreenMargin(bool orthographic)
        {
            var cameraObject=new GameObject("SpawnCameraTest");var map=new GameObject("SpawnMapTest");
            try
            {
                var camera=cameraObject.AddComponent<Camera>();camera.enabled=true;camera.orthographic=orthographic;
                camera.orthographicSize=10;camera.fieldOfView=90;camera.aspect=1;
                camera.transform.position=new Vector3(0,10,0);camera.transform.rotation=Quaternion.Euler(90,0,0);
                var method=typeof(SurvivorArenaPresentationController).GetMethod("IsSpawnHiddenByCamera",BindingFlags.Static|BindingFlags.NonPublic);
                bool Hidden(Vector2 p)=>(bool)method.Invoke(null,new object[]{camera,map.transform,p,.5f,new Plane[6]});
                Assert.That(Hidden(Vector2.zero),Is.False);
                Assert.That(Hidden(new Vector2(10.6f,0)),Is.False,"画面边缘外仍保留身体与镜头移动余量");
                Assert.That(Hidden(new Vector2(20,0)),Is.True);
                map.transform.position=Vector3.right*40;Assert.That(Hidden(Vector2.zero),Is.True,"应使用正式地图世界变换");
                Assert.That((bool)method.Invoke(null,new object[]{null,map.transform,Vector2.zero,.5f,new Plane[6]}),Is.False);
            }
            finally{UnityEngine.Object.DestroyImmediate(cameraObject);UnityEngine.Object.DestroyImmediate(map);}
        }
        [Test] public void HiddenLaneExtensionRejectsWallBeyondOriginalSpawn()
        {
            var layout=Get<ArcadeRoundLayoutParameters>("layout");
            var stage=Get<ArcadeConfigCatalogDefinition>("catalog").EarlyStages.Single(x=>x.ArenaConfigNumber==layout.ArenaConfigNumber);
            Assert.That(ArcadeOutsideRouteRules.TryStart(layout,0,stage.HalfWidth,stage.HalfHeight,.5f,out var entry),Is.True);
            var dx=(entry.StartX-entry.TargetX)/entry.Distance;var dz=(entry.StartZ-entry.TargetZ)/entry.Distance;
            var clone=(ArcadeRoundLayoutParameters)typeof(object).GetMethod("MemberwiseClone",Flags).Invoke(layout,null);
            var wall=new ArcadeLayoutObstacle(entry.StartX+dx*3,entry.StartZ+dz*3,1,1);
            typeof(ArcadeRoundLayoutParameters).GetField("<Obstacles>k__BackingField",Flags).SetValue(clone,layout.Obstacles.Concat(new[]{wall}).ToArray());
            Assert.That(ArcadeOutsideRouteRules.TryExtendToHidden(clone,entry,.5f,(x,z)=>Mathf.Abs(x)>60||Mathf.Abs(z)>60,out _),Is.False);
        }
        [Test] public void GroundSpawnKeepsEnemyInsideFarmEvenWhenCameraSeesIt()
        {
            view.SpawnHidden=p=>Mathf.Abs(p.x)>45||Mathf.Abs(p.y)>45;
            Call("Spawn");var enemy=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Values.Single();
            Assert.That(view.SpawnHidden(enemy.Position),Is.False,"场内可见落点应通过爬出过程自然登场");
            Assert.That(enemy.OutsideEntry.Active,Is.False);Assert.That(GroundState(enemy).Active,Is.True);
            var state=GroundState(enemy);Assert.That(SurvivorGroundEntryRules.Advance(ref state,.1f),Is.True);
            Assert.That(state.Age,Is.EqualTo(.1f));Assert.That(SurvivorGroundEntryRules.Position(state),Is.EqualTo(enemy.Position),"翻土提示期不移动");
        }
        [Test] public void VisibleGroundSpawnDoesNotNeedHiddenOutsideLane()
        {
            view.SpawnHidden=p=>false;Call("Spawn");
            Assert.That(Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Count,Is.EqualTo(1));
            Assert.That(model.Paused,Is.False);Assert.That(system.LastError,Is.Null);
        }
        [Test] public void GroundSpawnPauseAndStandingKillLandExperienceInsideFarm()
        {
            Call("Spawn");var enemies=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");var enemy=enemies.Values.Single();
            Assert.That(GroundState(enemy).Active,Is.True);Assert.That(Mathf.Abs(enemy.Position.x),Is.LessThan(30.5f));
            var start=enemy.Position;system.SetPaused(true);Call("Tick");Assert.That(enemy.Position,Is.EqualTo(start));
            var bullets=Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets");
            var entryState=GroundState(enemy);entryState.Age=SurvivorGroundEntryRules.TotalSeconds;SetGroundState(enemy,entryState);
            bullets.Add(500,new ArcadeProjectileRuntime{Id=500,Position=start-Vector2.right,Velocity=Vector2.right*10,Damage=enemy.Health,RemainingSeconds=1});
            Call("AdvanceBullets",.1f);Assert.That(enemies,Is.Empty);Assert.That(model.Kills,Is.EqualTo(1));
            var drops=Get<Dictionary<int,(Vector2 Position,long Experience)>>("drops");
            Assert.That(drops.Values.Single().Position,Is.EqualTo(start));
        }
        /// <summary>没有射击目标时跟随移动输入；松开方向保持，换弹不锁住旧瞄准方向。</summary>
        [Test] public void IdleAndReloadFacingFollowsMovementAndStopKeepsDirection()
        {
            typeof(PlayerInputCtrl).GetProperty("MoveInput").SetValue(input,Vector2.right);Call("Fire");
            Assert.That(Get<Vector2>("facing"),Is.EqualTo(Vector2.right));
            typeof(PlayerInputCtrl).GetProperty("MoveInput").SetValue(input,Vector2.zero);Call("Fire");
            Assert.That(Get<Vector2>("facing"),Is.EqualTo(Vector2.right));
            Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Add(901,new ArcadeEnemyRuntime{Id=901,Health=100,Position=new Vector2(0,4)});
            CallMagazine("RefreshCapacity");magazineModel.ReloadRemaining=1;
            typeof(PlayerInputCtrl).GetProperty("MoveInput").SetValue(input,Vector2.left);Call("Fire");
            Assert.That(Get<Vector2>("facing"),Is.EqualTo(Vector2.left));Assert.That(Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets"),Is.Empty);
        }
        /// <summary>两发间只跟踪上次有效目标，不向移动方向抖动；目标离屏或死亡立即恢复移动朝向。</summary>
        [Test] public void ContinuousFireKeepsAimUntilTargetOrAmmoBecomesInvalid()
        {
            var enemy=new ArcadeEnemyRuntime{Id=901,Health=100,Position=new Vector2(0,4)};
            Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Add(901,enemy);
            typeof(PlayerInputCtrl).GetProperty("MoveInput").SetValue(input,Vector2.right);Call("Fire");
            Assert.That(Get<Vector2>("facing"),Is.EqualTo(Vector2.up));int count=Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets").Count;
            enemy.Position=new Vector2(1,4);Call("Fire");
            Assert.That(Vector2.Distance(Get<Vector2>("facing"),enemy.Position.normalized),Is.LessThan(.001f));
            Assert.That(Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets").Count,Is.EqualTo(count),"冷却阶段不额外发射");
            view.TargetVisible=false;Call("Fire");Assert.That(Get<Vector2>("facing"),Is.EqualTo(Vector2.right));
            view.TargetVisible=true;Set("fireClock",0f);Call("Fire");enemy.Health=0;Call("Fire");Assert.That(Get<Vector2>("facing"),Is.EqualTo(Vector2.right));
            enemy.Health=100;Set("fireClock",0f);Call("Fire");magazineModel.ReloadRemaining=1;
            typeof(PlayerInputCtrl).GetProperty("MoveInput").SetValue(input,Vector2.down);Call("Fire");Assert.That(Get<Vector2>("facing"),Is.EqualTo(Vector2.down));
        }
        [Test] public void ContactSlowIsIndependentOfInvulnerabilityAndNeverStacks()
        {
            var crowd=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            Set("hurtClock",1f);
            for(int id=1;id<=2;id++)
                crowd.Add(id,new ArcadeEnemyRuntime{Id=id,Health=10,Position=Get<Vector2>("player")});
            Assert.That(Call("ContactMoveMultiplier"),Is.EqualTo(.7f));
            crowd[1].Health=0;
            var entryState=GroundState(crowd[2]);entryState.Started=true;SetGroundState(crowd[2],entryState);
            Assert.That(Call("ContactMoveMultiplier"),Is.EqualTo(1f));
            entryState.Started=false;SetGroundState(crowd[2],entryState);
            Set("player",Get<Vector2>("player")+Vector2.right*10);
            Assert.That(Call("ContactMoveMultiplier"),Is.EqualTo(1f));
        }
        [Test] public void GlobalPickupCollectsDistantDropsEveryThirtyActiveSeconds()
        {
            UIHelper.ResetForTests();
            architecture.RegisterModel(new AppStateModel());
            architecture.GetModel<AppStateModel>().CurrentState.Value=AppState.Playing;
            Set("spawnClock",100f);
            SetEconomy("goldStore",new SurvivorGoldFileStore(1,root));
            Assert.That(economy.BeginRun(out _,out var beginErrorDetail),Is.True,beginErrorDetail);
            int id=config.Upgrades.ToList().FindIndex(u=>u.Kind=="GlobalPickup")+1;
            model.State.AddExperience(config.InitialExperienceThreshold);
            draftModel.OfferWeighted(new[]{id},new[]{1},1,0);
            Assert.That(system.Choose(draftModel.ChoiceRevision,id),Is.True);
            var xp=Get<Dictionary<int,(Vector2 Position,long Experience)>>("drops");
            var gold=Get<Dictionary<int,Vector2>>("goldDrops");
            var far=new Vector2(25,25);
            for(int cycle=1;cycle<=2;cycle++)
            {
                Set("identity",cycle*2);
                xp.Add(cycle*2-1,(far,1));gold.Add(cycle*2,far);
                model.State.Advance(29.95,false);
                Call("TickFrame",.01f);
                Assert.That(xp.Count,Is.EqualTo(1));Assert.That(gold.Count,Is.EqualTo(1));
                Call("TickFrame",.05f);
                Assert.That(xp,Is.Empty);Assert.That(gold,Is.Empty);
                Assert.That(model.RunGold,Is.EqualTo(cycle));
            }
        }
        [Test] public void DrawWeightFallsOnlyAfterTwoActualChoices()
        {
            int id=config.Upgrades.ToList().FindIndex(u=>u.Kind=="RocketSupport")+1;
            int other=config.Upgrades.ToList().FindIndex(u=>u.Kind=="MoveSpeed")+1;
            foreach(int expected in new[]{150,150,135,120,120})
            {
                model.State.AddExperience(model.State.RequiredExperience);
                draftModel.OfferWeighted(new[]{id,other},new[]{15,10},1,0);
                Assert.That(CallUpgrade("DrawWeight",id),Is.EqualTo(expected));
                Assert.That(CallUpgrade("DrawWeight",other),Is.EqualTo(100));
                Assert.That(system.Choose(draftModel.ChoiceRevision,id),Is.True);
            }
        }
        [Test] public void MovementTickDoesNotClearAnimationWithSecondMove()
        {
            UIHelper.ResetForTests();
            architecture.RegisterModel(new AppStateModel());
            architecture.GetModel<AppStateModel>().CurrentState.Value=AppState.Playing;
            Set("navigation",new SurvivorNavigation(30.5f,30.5f,.5f,Array.Empty<ArcadeObstacleDefinition>()));
            Set("spawnClock",100f);
            typeof(PlayerInputCtrl).GetProperty("MoveInput").SetValue(input,Vector2.right);
            Call("TickFrame",.02f);
            Assert.That(Get<Vector2>("player").x,Is.GreaterThan(0));
            Assert.That(view.PlayerWrites,Is.EqualTo(1),"同帧第二次零位移会清空腿部动画速度");
            Assert.That(view.CombatPoseWrites,Is.EqualTo(1),"末尾仍需刷新本帧射击朝向和保护状态");
            Assert.That(view.LastCombatFacing,Is.EqualTo(Vector2.right));
        }
        [Test] public void PauseFreezesClockEnemiesAndInputPresentation()
        {
            system.SetPaused(true);var before=Get<Vector2>("player");Call("Tick");Assert.That(model.State.ElapsedSeconds,Is.Zero);Assert.That(Get<Vector2>("player"),Is.EqualTo(before));Assert.That(view.PlayerWrites,Is.Zero);Assert.That(Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies"),Is.Empty);
        }
        [Test] public void LostPreparedBattleReportsFailureOnceInsteadOfSilentlyFreezing()
        {
            var commit=typeof(SurvivorSystem).GetMethod("ConfirmBattlePrepared");
            Assert.That(commit,Is.Not.Null,"缺少准备完成交接");
            commit.Invoke(system,null);
            int changes=0;architecture.RegisterEvent<SurvivorChangedEvent>(_=>changes++);
            view.Ready=false;
            Call("Tick");Call("Tick");
            Assert.That(model.Paused,Is.True);
            Assert.That(system.LastError,Does.Contain("战场"));
            Assert.That(changes,Is.EqualTo(1));
            Assert.That(model.State.ElapsedSeconds,Is.Zero);
            Assert.That(Directory.Exists(root),Is.False,"准备故障不能伪造结算存档");
        }
        [Test] public void InitialPreparationWaitDoesNotReportLostBattle()
        {
            view.Ready=false;Call("Tick");
            Assert.That(system.LastError,Is.Null);
            Assert.That(model.Paused,Is.False);
        }
        [Test] public void UnreadyBattleCannotCommitPreparation()
        {
            view.Ready=false;
            Assert.Throws<InvalidOperationException>(()=>system.ConfirmBattlePrepared());
            Assert.That(model.State.ElapsedSeconds,Is.Zero);
        }
        [Test] public void FarmEntryUsesItsConfiguredArenaBounds()
        {
            var position = new Vector2(-28, -14);
            var resolved = (Vector2)Call("Resolve", position, .5f);
            Assert.That(resolved, Is.EqualTo(position), "不能用旧竞技场的小边界截断草地入口");
        }
        [Test] public void ConsecutiveLevelsRequireSeparateVersionedChoices()
        {
            model.State.AddExperience(config.InitialExperienceThreshold*2L+config.ExperienceThresholdGrowth);Call("Offer");Assert.That(model.State.PendingChoices,Is.EqualTo(2));int revision=draftModel.ChoiceRevision,id=draftModel.Choices[0];Assert.That(system.Choose(revision,id),Is.True);Assert.That(model.Paused,Is.True);Assert.That(system.Choose(revision,id),Is.False);Assert.That(system.Choose(draftModel.ChoiceRevision,draftModel.Choices[0]),Is.True);Assert.That(model.Paused,Is.False);
        }
        [Test] public void FirstUpgradeAcquiresDroneAndNextChoiceUpgradesSameSlot()
        {
            int id=Enumerable.Range(1,config.Upgrades.Count).Single(i=>config.Upgrades[i-1].Kind=="Drone");
            model.State.AddExperience(config.InitialExperienceThreshold);Call("Offer");Assert.That(draftModel.Choices,Does.Contain(id));
            Assert.That(system.Choose(0,id),Is.True);Assert.That(weaponSystem.WeaponLevel("Drone"),Is.EqualTo(1));Assert.That(weaponSystem.UsedWeaponSlots,Is.EqualTo(2));
            Assert.That(system.TryGetWeaponUpgrade(id,out var kind,out var level,out var current,out var next),Is.True);Assert.That(level,Is.EqualTo(1));Assert.That(next.Damage,Is.GreaterThan(current.Damage));
            model.State.AddExperience(model.State.RequiredExperience);draftModel.OfferWeighted(new[]{id,1,2},new[]{1,1,1},1,id);
            Assert.That(system.Choose(1,id),Is.True);Assert.That(weaponSystem.WeaponLevel("Drone"),Is.EqualTo(2));Assert.That(weaponSystem.UsedWeaponSlots,Is.EqualTo(2));Assert.That(system.Choose(1,id),Is.False);
        }
        [Test] public void MaxLevelDroneIsRemovedFromCandidates()
        {
            int id=Enumerable.Range(1,config.Upgrades.Count).Single(i=>config.Upgrades[i-1].Kind=="Drone");
            for(int i=0;i<5;i++)weaponSystem.TryUpgradeWeapon("Drone");
            model.State.AddExperience(config.InitialExperienceThreshold);Call("Offer");Assert.That(draftModel.Choices,Has.No.Member(id));Assert.That(system.Choose(0,id),Is.False);
        }
        [Test] public void NewlyAcquiredDroneStartsBesideCurrentPlayer()
        {
            var player=new Vector2(12,-8);Set("player",player);Set("dronePosition",new Vector2(-20,20));
            int id=Enumerable.Range(1,config.Upgrades.Count).Single(i=>config.Upgrades[i-1].Kind=="Drone");
            model.State.AddExperience(config.InitialExperienceThreshold);Call("Offer");Assert.That(system.Choose(0,id),Is.True);
            var tuning=Get<ArcadeConfigCatalogDefinition>("catalog").Rule.Drone;
            Assert.That(Get<Vector2>("dronePosition"),Is.EqualTo(player+new Vector2(tuning.OffsetX,tuning.OffsetZ)));
        }
        [Test] public void DroneFiresAtPlayerThreatAndSharesProjectileBudget()
        {
            weaponSystem.TryUpgradeWeapon("Drone");
            var enemies=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            enemies.Add(201,new ArcadeEnemyRuntime{Id=201,Health=100,Position=new Vector2(0,2)});
            enemies.Add(202,new ArcadeEnemyRuntime{Id=202,Health=100,Position=new Vector2(4,0)});
            Set("dronePosition",new Vector2(4,0));Call("TickDrone",.01f);
            var shots=Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets");Assert.That(shots.Count,Is.EqualTo(1));var shot=shots.Values.Single();Assert.That(shot.SourceWeaponId,Is.EqualTo("survivor.drone"));Assert.That(shot.Velocity.x,Is.LessThan(0));Assert.That(shot.Velocity.y,Is.GreaterThan(0));
            for(int i=shots.Count;i<config.MaxProjectiles;i++)shots.Add(1000+i,new ArcadeProjectileRuntime());
            Set("droneFireClock",0f);Call("TickDrone",.01f);Assert.That(shots.Count,Is.EqualTo(config.MaxProjectiles));
        }
        [Test] public void UpgradeSelectionDoesNotDismissMenuPause()
        {
            model.State.AddExperience(config.InitialExperienceThreshold);Call("Offer");system.SetPaused(true);Assert.That(system.Choose(draftModel.ChoiceRevision,draftModel.Choices[0]),Is.True);Assert.That(model.Paused,Is.True);system.SetPaused(false);Assert.That(model.Paused,Is.False);
        }
        [Test] public void HealthUpgradeAddsOnlyNewCapacityWithoutFullHeal()
        {
            int id=Enumerable.Range(1,config.Upgrades.Count).Single(i=>config.Upgrades[i-1].Kind=="Health");playerModel.Health=20;model.State.AddExperience(config.InitialExperienceThreshold);var eligible=Enumerable.Range(1,config.Upgrades.Count).ToArray();int seed=0;
            while(true){model.State=new SurvivorRunState(config.InitialExperienceThreshold,config.ExperienceThresholdGrowth);upgradeSystem.BeginRun();weaponUpgradeSystem.BeginRun();draftSystem.BeginRun(config.UpgradeRefreshes,seed);weaponSystem.BeginRun(config.WeaponSlots);model.State.AddExperience(config.InitialExperienceThreshold);if(draftModel.OfferWeighted(eligible,Enumerable.Repeat(1,eligible.Length).ToArray(),seed++,0).Contains(id))break;Assert.That(seed,Is.LessThan(100));}
            Assert.That(system.Choose(0,id),Is.True);Assert.That(playerModel.Health,Is.EqualTo(20+playerModel.MaximumHealth-config.PlayerMaxHealth));Assert.That(playerModel.Health,Is.LessThan(playerModel.MaximumHealth));
        }
        [Test] public void AutoWeaponsWaitUntilTargetIsVisible()
        {
            Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Add(901,new ArcadeEnemyRuntime{Id=901,Health=100,MaxHealth=100,Position=new Vector2(2,0)});
            weaponSystem.TryUpgradeWeapon("Drone");
            Set("droneVisual",new ArcadePowerupDefinition("survivor.drone",global::ArcadePowerupBehavior.Drone,"",false,Vector3.zero,0,0,0,0,0,0));
            var bullets=Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets");
            view.TargetVisible=false;Call("Fire");Call("TickDrone",.01f);
            Assert.That(bullets,Is.Empty,"看不到敌人时两种自动武器都应等待");
            view.TargetVisible=true;Call("Fire");Call("TickDrone",.01f);
            Assert.That(bullets.Count,Is.EqualTo(2),"进入画面后步枪和无人机都应恢复攻击");
        }
        [Test] public void RifleDoesNotAcquireOrRetainTargetsOutsidePlayerSight()
        {
            var enemy = new ArcadeEnemyRuntime { Id = 901, Health = 100, MaxHealth = 100, Position = new Vector2(0, 4) };
            Get<Dictionary<int, ArcadeEnemyRuntime>>("enemies").Add(enemy.Id, enemy);
            var bullets = Get<Dictionary<int, ArcadeProjectileRuntime>>("bullets");
            view.SightVisible = false;
            Call("Fire");
            Assert.That(bullets, Is.Empty, "在镜头内但角色看不见时不能自动开火");
            view.SightVisible = true;
            Call("Fire");
            Assert.That(Get<int>("rifleFacingTarget"), Is.EqualTo(enemy.Id));
            int previousShots = bullets.Count;
            view.SightVisible = false;
            Call("Fire");
            Assert.That(Get<int>("rifleFacingTarget"), Is.Zero, "离开视野时解除锁定");
            Assert.That(bullets.Count, Is.EqualTo(previousShots), "已经发射的子弹不依赖重新锁定");
        }
        [Test] public void RifleProjectileStopsAtWallBeforeHittingEnemy()
        {
            Set("obstacles", new[] { new ArcadeObstacleDefinition(0, 2, 3, .25f, true) });
            var enemy = new ArcadeEnemyRuntime { Id = 901, Health = 100, MaxHealth = 100, Position = new Vector2(0, 4) };
            Get<Dictionary<int, ArcadeEnemyRuntime>>("enemies").Add(enemy.Id, enemy);
            Call("Shoot", Vector2.zero, Vector2.up, config.WeaponLevel("Rifle", 1), "Rifle");
            Call("AdvanceBullets", .35f);
            Assert.That(enemy.Health, Is.EqualTo(100));
            Assert.That(Get<Dictionary<int, ArcadeProjectileRuntime>>("bullets"), Is.Empty);
        }
        [Test] public void ExactOverlapKeepsOneDropWithAllExperience()
        {
            KillOne();KillOne();
            var drops=Get<Dictionary<int,(Vector2 Position,long Experience)>>("drops");
            Assert.That(drops.Count,Is.EqualTo(1));
            Assert.That(drops.Values.Single().Experience,Is.EqualTo(config.ExperiencePerKill*2));
            Assert.That(model.State.Experience,Is.Zero,"经验仍需拾取才能获得");
        }
        [Test] public void NearbyDistinctDropsRemainSeparate()
        {
            KillOne();KillOne(new Vector2(1.000001f,0));
            Assert.That(Get<Dictionary<int,(Vector2 Position,long Experience)>>("drops").Count,Is.EqualTo(2),"不能用距离容差合并不同落点");
        }
        [Test] public void ExperiencePresentationSendsNoNameOrQuantityLabel()
        {
            var rootObject=new GameObject("ExperienceNameTest");
            try
            {
                var port=new ExperienceLootSpy();var presentation=new SurvivorPickupFeedbackPresentationController();
                presentation.Begin(rootObject.transform,null,port);
                presentation.SetExperienceDrop(1,config.ExperienceVisualPrefabAddress,Vector2.zero,3);
                Assert.That(port.Name,Is.Empty);Assert.That(port.Amount,Is.EqualTo(3));
                Assert.That(port.Address,Is.EqualTo(config.ExperienceVisualPrefabAddress));
                presentation.End();
            }
            finally{UnityEngine.Object.DestroyImmediate(rootObject);}
        }
        private sealed class ExperienceLootSpy:ILootPresentationPort
        {
            public string Name,Address;public int Amount;
            public bool TrySetDrop(int id,Vector3 position,string name,int amount,out string error){Name=name;Amount=amount;error=null;return true;}
            public bool TrySetDrop(int id,Vector3 position,string name,int amount,string address,out string error){Address=address;return TrySetDrop(id,position,name,amount,out error);}
            public void RemoveDrop(int id){}
            public void ClearArcadeDrops(){}
        }
        private void KillOne(Vector2? position=null)
        {
            var point=position??new Vector2(1,0);
            Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Add(901,new ArcadeEnemyRuntime{Id=901,Health=1,MaxHealth=1,Position=point});
            Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets").Add(902,new ArcadeProjectileRuntime{Id=902,Position=point-Vector2.right,Velocity=new Vector2(20,0),Damage=1,RemainingSeconds=1});Call("AdvanceBullets",.05f);
        }
        [Test] public void ZeroExperienceChanceKeepsKillAndScoreWithoutDrop()
        {
            typeof(SurvivorConfiguration).GetProperty("ExperienceDropChance").SetValue(config,0f);
            KillOne();
            Assert.That(model.Kills,Is.EqualTo(1));Assert.That(model.Score,Is.Zero);
            Assert.That(Get<Dictionary<int,(Vector2 Position,long Experience)>>("drops"),Is.Empty);
            Assert.That(model.State.Experience,Is.Zero);
        }
        [Test] public void KillCreatesExperienceOnGroundWithoutRemoteCollection()
        {
            KillOne();Assert.That(model.Kills,Is.EqualTo(1));Assert.That(model.Score,Is.Zero);Assert.That(model.State.Experience,Is.Zero);Assert.That(Get<Dictionary<int,(Vector2 Position,long Experience)>>("drops").Values.Single().Experience,Is.EqualTo(config.ExperiencePerKill));
        }
        [Test] public void FullDropBudgetMergesExperienceWithoutLoss()
        {
            var drops=Get<Dictionary<int,(Vector2 Position,long Experience)>>("drops");for(int i=0;i<config.MaxDrops;i++)drops.Add(1000+i,(new Vector2(i,0),1));KillOne();Assert.That(drops.Count,Is.EqualTo(config.MaxDrops));Assert.That(drops.Values.Sum(x=>x.Experience),Is.EqualTo(config.MaxDrops+config.ExperiencePerKill));
        }
        [Test] public void DeathSavesIndependentResultAndRetryIsIdempotent()
        {
            Directory.CreateDirectory(Path.Combine(root, "Saves"));
            var legacyPath = Path.Combine(root, "Saves", "arcade-run.json");
            var legacyBytes = new byte[] { 11, 31, 59 };
            File.WriteAllBytes(legacyPath, legacyBytes);
            playerModel.Health = 0;
            model.Kills = 2;
            model.Score = 20;
            Assert.That(system.TryFinish(out var error), Is.True, error);
            Assert.That(system.TryFinish(out error), Is.True, error);
            var store = new SurvivorResultFileStore(1, root);
            Assert.That(store.TryRead(out var result, out error), Is.True, error);
            Assert.That(result.Outcome, Is.EqualTo("failed"));
            Assert.That(result.Kills, Is.EqualTo(2));
            Assert.That(File.ReadAllBytes(legacyPath), Is.EqualTo(legacyBytes));
            Assert.That(Directory.GetFiles(root, "*", SearchOption.AllDirectories).Length, Is.EqualTo(2));
            Assert.That(typeof(SurvivorResultFileStore).Assembly.GetType("Game.ArcadeRunFileStore"), Is.Null,
                "主分支不再提供旧闯关存档读写器");
        }
        /// <summary>自然死亡的首次写入失败当帧记录，下一帧不会重报同一结果。</summary>
        [Test] public void NaturalDeathReportsFailedResultSaveBeforeMenuRetry()
        {
            UIHelper.ResetForTests();
            var app = new AppStateModel();
            architecture.RegisterModel(app);
            app.CurrentState.Value = AppState.Playing;
            Set("navigation", new SurvivorNavigation(30.5f, 30.5f, .5f, Array.Empty<ArcadeObstacleDefinition>()));
            Set("spawnClock", 100f);
            playerModel.Health = 0;
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "Saves"), "blocked");

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"\[SurvivorSystem\] NaturalFinish/SaveResult:"));
            Call("TickFrame", .02f);
            Assert.That(model.State.Finished, Is.True);
            Assert.That(model.ResultSnapshot.Outcome, Is.EqualTo("failed"));
            Assert.That(system.LastError, Is.Not.Empty);
            Call("TickFrame", .02f);

            File.Delete(Path.Combine(root, "Saves"));
            Assert.That(system.TryFinish(out var error), Is.True, error);
            Assert.That(system.LastError, Is.Null);
        }

        [Test] public void QuitSavesAbandonedSurvivorBeforeAllowingApplicationExit()
        {
            int changes=0;architecture.RegisterEvent<SurvivorChangedEvent>(_=>changes++);
            Assert.That(system.TryFinishForApplicationQuit(), Is.True);
            Assert.That(model.ResultSnapshot, Is.Not.Null);
            Assert.That(model.ResultSnapshot.Outcome, Is.EqualTo("abandoned"));
            Assert.That(new SurvivorResultFileStore(1, root).TryRead(out var result, out var error), Is.True, error);
            Assert.That(result, Is.Not.Null);
            Assert.That(changes, Is.Zero, "退出应用只保存结果，不应发布事件让场景流转打开结算界面");
        }
        [Test] public void StopReleasesOwnedViewWithoutWritingResult()
        {
            Set("ownsView",true);system.Stop();system.Stop();Assert.That(view.Ends,Is.EqualTo(1));Assert.That(model.Active,Is.False);Assert.That(Directory.Exists(root),Is.False);
        }
        /// <summary>复用真实配置及敌池，开启可控相机范围供尸潮集成检查。</summary>
        private void PrepareHordeCheck()
        {
            Call("Spawn");Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Clear();
            view.HordeEnabled=true;view.Bounds=new Rect(-4,-4,8,8);view.SpawnHidden=p=>!view.Bounds.Contains(p);
            Set("hordeInitialized",true);Set("hordeWaveClock",1000f);
        }
        [Test] public void HordeExpansionUsesFrameBudgetWithoutLosingPopulation()
        {
            PrepareHordeCheck();var state=Get<SurvivorHordeState>("horde");var kind=Get<SurvivorEnemyRoster>("enemyRoster").Entries[0].EnemyId;
            state.Add(0,kind,view.Bounds.xMax+3,0,0,10000);Call("TickHorde",.01f);
            var active=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");Assert.AreEqual(config.HordeActivationBudget,active.Count);Assert.AreEqual(10000,state.TotalCount+active.Count);
        }
        [Test] public void HordeWakeFailureDoesNotConsumeGroup()
        {
            PrepareHordeCheck();var state=Get<SurvivorHordeState>("horde");var kind=Get<SurvivorEnemyRoster>("enemyRoster").Entries[0].EnemyId;
            state.Add(0,kind,view.Bounds.xMax+3,0,0,7);view.FailWakeAfter=0;Call("TickHorde",.01f);
            Assert.AreEqual(7,state.TotalCount);Assert.IsEmpty(Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies"));Assert.IsTrue(model.Paused);Assert.IsNotEmpty(system.LastError);
        }
        [Test] public void HordePausedFrameDoesNotAdvanceOrExpand()
        {
            PrepareHordeCheck();var state=Get<SurvivorHordeState>("horde");state.Add(0,config.EnemyId,12,0,2,100);model.Paused=true;
            Call("TickFrame",1f);Assert.AreEqual(100,state.TotalCount);Assert.AreEqual(0,view.Wakes);Assert.AreEqual(1000,Get<float>("hordeWaveClock"));
        }
        [Test] public void HordeStopClearsPendingAndActiveEnemies()
        {
            PrepareHordeCheck();Get<SurvivorHordeState>("horde").Add(0,config.EnemyId,12,0,2,100);Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Add(101,new ArcadeEnemyRuntime{Id=101});
            system.Stop();Assert.AreEqual(0,Get<SurvivorHordeState>("horde").TotalCount);Assert.IsEmpty(Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies"));Assert.IsFalse(Get<bool>("hordeInitialized"));
        }
        [Test] public void HordePrewarmIsIncrementalAndDoesNotSpawnAuthority()
        {
            PrepareHordeCheck();bool complete=false;int calls=0;
            while(!complete&&calls<10){int before=view.WarmCalls;Assert.IsTrue(system.TryPrepareHordePresentation(out complete,out var error),error);Assert.LessOrEqual(view.WarmCalls-before,1);calls++;}
            Assert.IsTrue(complete);Assert.IsEmpty(Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies"));Assert.AreEqual(0,Get<SurvivorHordeState>("horde").TotalCount);
        }
        [Test] public void HordePrewarmFailureRemainsAnEntryFailure()
        {
            PrepareHordeCheck();view.WarmFailure=true;Assert.IsFalse(system.TryPrepareHordePresentation(out var complete,out var error));Assert.IsFalse(complete);Assert.IsNotEmpty(error);Assert.AreEqual(0,Get<int>("hordeWarmIndex"));
        }
        [Test] public void ScatterPeripheralAddsOnlyOneAtDifferentPositions()
        {
            PrepareHordeCheck();view.SpawnHidden=p=>true;var state=Get<SurvivorHordeState>("horde");
            Call("SpawnHordeWave");Assert.AreEqual(1,state.TotalCount);
            Call("SpawnHordeWave");Assert.AreEqual(2,state.TotalCount);Assert.AreEqual(2,state.GroupCount);
        }
        [Test] public void PursuitCreatesFarEnemiesWithoutWaitingForCamera()
        {
            PrepareHordeCheck();var state=Get<SurvivorHordeState>("horde");var kind=Get<SurvivorEnemyRoster>("enemyRoster").Entries[0].EnemyId;
            state.Add(0,kind,25,20,2,1);Call("TickHorde",.01f);
            Assert.AreEqual(1,Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Count);Assert.AreEqual(0,state.TotalCount);
        }
        [Test] public void PursuitDoesNotRetireFarDamagedEnemy()
        {
            PrepareHordeCheck();var active=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");var e=new ArcadeEnemyRuntime{Id=901,ConfigId=config.EnemyId,Position=new Vector2(25,20),Health=23,MaxHealth=100,Speed=2};active.Add(e.Id,e);
            Call("TickHorde",.25f);Assert.AreSame(e,active[901]);Assert.AreEqual(0,view.Suspends);Assert.AreEqual(23,e.Health);
        }
        [Test] public void PursuitFarEnemyMovesTowardPlayerImmediately()
        {
            PrepareHordeCheck();Set("player",Vector2.zero);var state=Get<SurvivorHordeState>("horde");var kind=Get<SurvivorEnemyRoster>("enemyRoster").Entries[0].EnemyId;
            state.Add(0,kind,25,20,2,1);Call("TickHorde",.01f);var active=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");Assert.AreEqual(1,active.Count);
            var e=active.Values.Single();float before=e.Position.magnitude;Call("TickEnemies",.25f);Assert.Less(e.Position.magnitude,before);
        }
        [Test] public void PursuitStartsEmptyWithoutPrepopulatedBirthRequests()
        {
            PrepareHordeCheck();Set("hordeInitialized",false);Call("TickHorde",.01f);
            Assert.IsEmpty(Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies"));
            Assert.AreEqual(0,Get<SurvivorHordeState>("horde").TotalCount);Assert.AreEqual(0,view.Wakes);
        }
        [Test] public void PursuitBirthsAccumulateOverTimeWithoutOpeningBurst()
        {
            PrepareHordeCheck();Set("hordeInitialized",false);int previous=0;
            for(int i=0;i<40;i++)
            {
                Call("TickHorde",.05f);int count=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Count;
                Assert.LessOrEqual(count-previous,1);if(i<6)Assert.AreEqual(0,count);previous=count;
            }
            Assert.That(previous,Is.InRange(2,6));Assert.AreEqual(0,Get<SurvivorHordeState>("horde").TotalCount);
        }
        [Test] public void VisibilityFarBirthKeepsLogicWithoutCreatingPresentation()
        {
            PrepareHordeCheck();var state=Get<SurvivorHordeState>("horde");var kind=Get<SurvivorEnemyRoster>("enemyRoster").Entries[0].EnemyId;
            state.Add(0,kind,25,20,2,1);Call("TickHorde",.01f);
            Assert.AreEqual(1,Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Count);
            Assert.AreEqual(0,view.Wakes,"视野外出生只建逻辑，不借用角色实例");
        }
        [Test] public void VisibilitySwitchPreservesIdentityHealthAndPursuit()
        {
            PrepareHordeCheck();var active=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");
            var e=new ArcadeEnemyRuntime{Id=902,ConfigId=config.EnemyId,Position=Vector2.zero,Health=23,MaxHealth=100,Speed=2};active.Add(e.Id,e);
            Call("SyncEnemyPresentations");Assert.AreEqual(1,view.Wakes);
            e.Position=new Vector2(25,20);Call("SyncEnemyPresentations");Call("SyncEnemyPresentations");Assert.AreEqual(1,view.Suspends);
            float before=e.Position.magnitude;Call("TickEnemies",.1f);Assert.Less(e.Position.magnitude,before);
            view.Bounds=new Rect(20,15,10,10);Call("SyncEnemyPresentations");Assert.AreEqual(2,view.Wakes);
            Assert.AreSame(e,active[902]);Assert.AreEqual(23,e.Health);Assert.AreEqual(23,view.LastWakeHealth);
            Assert.AreEqual(0,model.Kills);Assert.AreEqual(0,Get<Dictionary<int,(Vector2 Position,long Experience)>>("drops").Count);
        }
        [Test] public void VisibilityUsesDifferentEnterAndExitBounds()
        {
            PrepareHordeCheck();var e=new ArcadeEnemyRuntime{Id=903,ConfigId=config.EnemyId,Position=Vector2.zero,Health=10,MaxHealth=10};
            Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Add(e.Id,e);Call("SyncEnemyPresentations");
            e.Position=new Vector2(9,0);Call("SyncEnemyPresentations");Assert.AreEqual(0,view.Suspends);
            e.Position=new Vector2(20,0);Call("SyncEnemyPresentations");Assert.AreEqual(1,view.Suspends);
            e.Position=new Vector2(9,0);Call("SyncEnemyPresentations");Assert.AreEqual(1,view.Wakes);
            e.Position=new Vector2(6,0);Call("SyncEnemyPresentations");Assert.AreEqual(2,view.Wakes);
        }
        [Test] public void VisibilityWakeFailureKeepsAuthorityAndStopsPlay()
        {
            PrepareHordeCheck();var e=new ArcadeEnemyRuntime{Id=904,ConfigId=config.EnemyId,Position=Vector2.zero,Health=23,MaxHealth=100};
            var active=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");active.Add(e.Id,e);view.FailWakeAfter=0;
            Call("SyncEnemyPresentations");Assert.IsTrue(model.Paused);Assert.IsNotEmpty(system.LastError);Assert.AreSame(e,active[904]);Assert.AreEqual(23,e.Health);
        }
        [Test] public void VisibilityHiddenEnemyStillTakesProjectileDamageAndDropsExperience()
        {
            // 镜头外但仍在当前攻击亮区内，不能用超出昼夜射程的点检验隐藏表现。
            PrepareHordeCheck();KillOne(new Vector2(12,8));
            Assert.AreEqual(1,model.Kills);Assert.AreEqual(0,view.Wakes);
            Assert.IsEmpty(Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies"));
            Assert.AreEqual(new Vector2(12,8),Get<Dictionary<int,(Vector2 Position,long Experience)>>("drops").Values.Single().Position);
        }
        private sealed class TestView:ISurvivorTestCombatViewPort
        {
            public int PlayerHitCount,EnemyHitCount;
            public Vector2 PlayerHitPush,EnemyHitPush;
            public void PlaySurvivorPlayerHit(Vector2 push){PlayerHitCount++;PlayerHitPush=push;}
            public void PlaySurvivorEnemyHit(int id,Vector2 push){EnemyHitCount++;EnemyHitPush=push;}

            public bool FlameEquipped,FlameEmitting;
            public void SetDroneFlame(bool upgraded,Vector2 position,Vector2 direction,bool emitting,float dt)
            {FlameEquipped=upgraded;FlameEmitting=emitting;}
            public bool MissileActive;
            public Vector2 MissilePoint;
            public float MissileAge;
            public int MissileExplosions;
            public void SetMissileStrike(Vector2 point,float radius,float age,bool active)
            {MissilePoint=point;MissileAge=age;MissileActive=active;}
            public void PlayProjectileExplosion(Vector2 point,float radius){MissileExplosions++;}

            public readonly HashSet<int> MolotovLaunched=new HashSet<int>(),ActiveMolotov=new HashSet<int>(),ActiveFireZones=new HashSet<int>();
            public int MolotovRemovals,FireZoneRemovals;
            public float LastFireZoneRadius;
            public void SetSurvivorMolotov(int id,Vector2 position,float height,float rotation,bool active)
            {if(active){MolotovLaunched.Add(id);ActiveMolotov.Add(id);}else{ActiveMolotov.Remove(id);MolotovRemovals++;}}
            public void SetSurvivorFireZone(int id,Vector2 position,float radius,float age,bool active)
            {LastFireZoneRadius=radius;if(active)ActiveFireZones.Add(id);else{ActiveFireZones.Remove(id);FireZoneRemovals++;}}
            public int ElementStateWrites;
            public bool LastElementFire,LastElementFrost;
            public void SetEnemyElementState(int id,bool fire,bool frost){ElementStateWrites++;LastElementFire=fire;LastElementFrost=frost;}
            public bool HordeEnabled;
            public Rect Bounds;
            public int Wakes,Suspends,LastWakeHealth,FailWakeAfter=int.MaxValue;
            public bool TryGetSurvivorViewBounds(out Rect bounds){bounds=Bounds;return HordeEnabled;}
            public bool TryWakeSurvivorEnemy(int id,string configId,Vector2 position,int health,int maximum,int sequence,out string error)
            {error=Wakes>=FailWakeAfter?"模拟展开失败":null;if(error!=null)return false;Wakes++;LastWakeHealth=health;return true;}
            public void SuspendSurvivorEnemy(int id){Suspends++;}
            public int WarmCalls;
            public bool WarmFailure;
            public bool TryPrewarmSurvivorEnemy(string id,int count,out bool complete,out string error){WarmCalls++;complete=!WarmFailure&&WarmCalls>=2;error=WarmFailure?"模拟预热失败":null;return !WarmFailure;}
            public bool ReloadVisible;
            public bool AmmoVisible;
            public int AmmoCurrent,AmmoCapacity;
            public void SetPlayerAmmo(bool visible,int current,int capacity){AmmoVisible=visible;AmmoCurrent=current;AmmoCapacity=capacity;}
            public float ReloadProgress;
            public void SetPlayerReload(bool active,float progress){ReloadVisible=active;ReloadProgress=progress;}
            public Func<Vector2,bool> SpawnHidden=p=>true;
            public bool IsArenaSpawnHidden(Vector2 position,float radius)=>SpawnHidden(position);
            public bool TargetVisible=true;
            public Func<Vector2,bool> TargetVisibility;
            public bool IsArenaTargetVisible(Vector2 position)=>TargetVisible && (TargetVisibility?.Invoke(position)??true);
            public bool SightVisible = true;
            public bool IsSurvivorPointVisible(Vector2 position) => SightVisible;
            public bool Ready=true;
            public bool IsRoundLayoutReady=>Ready;
            public int PlayerWrites,CombatPoseWrites,Ends,RemovedDrops,GoldFeedbacks;
            public Vector2 LastGoldPosition;
            public void PlaySurvivorGoldPickup(long amount,Vector2 position){GoldFeedbacks++;LastGoldPosition=position;}
            public bool IsActive=>true;
            public void Begin(int n,float w,float h,IReadOnlyList<ArcadeObstacleDefinition> o){}
            public void End(){Ends++;}
            public bool TryScreenToArena(Vector2 s,out Vector2 p){p=default;return false;}
            public void SetPlayer(Vector2 p,Vector2 f,bool v,bool i){PlayerWrites++;}
            public Vector2 LastCombatFacing;
            public void SetPlayerCombatState(Vector2 facing,bool invulnerable){CombatPoseWrites++;LastCombatFacing=facing;}
            public void SetPlayerHealth(int c,int m){}
            public void SetEnemy(int id,string c,Vector2 p,int hp,int max,bool t=false,int seq=0,bool bar=false,Vector2? facing=null){}
            public void RemoveEnemy(int id,bool death=false){}
            public void SetProjectile(int id,bool h,Vector2 p,Vector2 d){}
            public void RemoveProjectile(int id){}
            public void SetDrop(int id,ArcadeDropDefinition d,Vector2 p){}
            public void RemoveDrop(int id){RemovedDrops++;}


            public void TickPlayerFeedback(float d){}
        }
    }
}
