using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using FirepowerLoop.Arcade;
using FirepowerLoop.MapData;
using Luban;
using NUnit.Framework;
using QFramework;
using UnityEngine;
namespace Game.Tests
{
    /// <summary>真实配置与真实幸存者战斗规则；替换显示端，不运行场景或访问正式存档。</summary>
    public sealed class SurvivorEnemyCombatTests
    {
        private SurvivorSystem system;
        private Game architecture;
        private SurvivorModel model;
        private SurvivorPlayerModel playerModel;
        private SurvivorWeaponSystem weaponSystem;
        private SurvivorConfiguration config;
        private IRuntimeConfigProvider provider;
        private PlayerInputCtrl input;
        private readonly BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        private void Set(string n,object v)=>SurvivorTestRuntimeAccess.Set(system,n,v);
        private T Get<T>(string n)=>SurvivorTestRuntimeAccess.Get<T>(system,n);
        private object Call(string n,params object[] v)=>SurvivorTestRuntimeAccess.Call(system,n,v);
        [SetUp] public void Setup()
        {
            architecture=new Game();model=new SurvivorModel();architecture.RegisterModel(model);architecture.RegisterModel(new SurvivorWeaponModel());
            SurvivorTestRuntimeAccess.EnsureCombatArchitecture(architecture);
            playerModel=architecture.GetModel<SurvivorPlayerModel>();
            provider=new LubanRuntimeConfigProvider(()=>new Tables(n=>new ByteBuf(File.ReadAllBytes(Path.Combine(Application.dataPath,"Game/Config",n+".bytes")))));
            architecture.RegisterUtility<IRuntimeConfigProvider>(provider);
            Assert.That(provider.TryGetSurvivor(out config,out var error),Is.True,error);
            Assert.That(provider.TryGetArcadeCatalog(out var catalog,out error),Is.True,error);
            weaponSystem=architecture.GetSystem<SurvivorWeaponSystem>();
            system=new SurvivorSystem();((ICanSetArchitecture)system).SetArchitecture(architecture);input=new PlayerInputCtrl();
            Set("input",input);Set("view",new View());Set("config",config);Set("catalog",catalog);
            Set("layout",config.Layout);
            model.State=new SurvivorRunState(10,5);model.Active=true;playerModel.Health=playerModel.MaximumHealth=100;
            SurvivorTestRuntimeAccess.ConfigureWeaponFeatures(architecture,config,catalog,Get<ISurvivorTestCombatViewPort>("view"),Array.Empty<ArcadeObstacleDefinition>());
            SurvivorTestRuntimeAccess.ConfigureEnemyFeatures(architecture,config,catalog,Get<ISurvivorTestCombatViewPort>("view"),Array.Empty<ArcadeObstacleDefinition>(),model);
        }
        [TearDown] public void Cleanup(){system.Stop();input.Dispose();}
        private void Prepare()
        {
            var obstacles = Get<List<ArcadeObstacleDefinition>>("obstacles").ToArray();
            SurvivorTestRuntimeAccess.ConfigureWeaponFeatures(architecture,config,Get<ArcadeConfigCatalogDefinition>("catalog"),Get<ISurvivorTestCombatViewPort>("view"),obstacles);
            SurvivorTestRuntimeAccess.ConfigureEnemyFeatures(architecture,config,Get<ArcadeConfigCatalogDefinition>("catalog"),Get<ISurvivorTestCombatViewPort>("view"),obstacles,model);
        }
        [Test]
        public void SpawnSwitchPausesBothSpawnPathsAndExistingEnemiesKeepMoving()
        {
            Prepare();
            var app = new AppStateModel();
            app.CurrentState.Value = AppState.Playing;
            ((IBelongToArchitecture)system).GetArchitecture().RegisterModel(app);
            var catalog = Get<ArcadeConfigCatalogDefinition>("catalog");
            Set("weapon", catalog.Weapons.Single(x => x.Id == config.WeaponId));
            Set("battlePrepared", true);
            var port = new View { Visible = false, HasBounds = true };
            Set("view", port);
            weaponSystem.BeginRun(config.WeaponSlots);
            const string enemyId = "enemy.arcade.zombie.shambler";
            var existing = new ArcadeEnemyRuntime { Id = 100, ConfigId = enemyId, Health = 100, Speed = 2f, Position = new Vector2(4f, 0f) };
            var enemies = Get<Dictionary<int, ArcadeEnemyRuntime>>("enemies");
            enemies.Add(existing.Id, existing);
            var horde = Get<SurvivorHordeState>("horde");
            horde.Add(0, enemyId, 10f, 0f, 2f, 1);
            Set("hordeInitialized", true);
            Set("hordeWaveClock", 1f);
            Set("spawnClock", 0.02f);
            Assert.That(Call("TrySetSpawningForTests", false, null), Is.True);
            Call("TickFrame", 0.05f);

            Assert.That(enemies.Count, Is.EqualTo(1));
            Assert.That(existing.Position.x, Is.LessThan(4f));
            Assert.That(horde.TotalCount, Is.EqualTo(1));
            Assert.That(Get<float>("hordeWaveClock"), Is.EqualTo(1f));
            Assert.That(Get<float>("spawnClock"), Is.EqualTo(0.02f));

            Assert.That(Call("TrySetSpawningForTests", true, null), Is.True);
            Call("TickFrame", 0.05f);
            Assert.That(horde.TotalCount, Is.Zero);
            Assert.That(enemies.Count, Is.EqualTo(2));
            port.HasBounds = false;
            Set("hordeInitialized", false);
            Set("spawnClock", 0f);
            Call("TickFrame", 0.05f);
            Assert.That(enemies.Count, Is.EqualTo(3));

            Assert.That(Call("TrySetSpawningForTests", false, null), Is.True);
            system.Stop();
            Assert.That(Get<bool>("spawningEnabled"), Is.True);
        }

        /// <summary>同一敌种在4分钟与60分钟出生时，生命、伤害和移速均不增长。</summary>
        [TestCase(0d,0d)] [TestCase(.7d,.35d)] [TestCase(.999d,.999d)]
        public void SpawnStatsStayFixedOverSurvivalTime(double sample,double lateSample)
        {
            Prepare();Set("enemyRandom",new SampleRandom(sample));model.State.Advance(240,false);Call("Spawn");
            var enemies=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");var early=enemies.Values.Single();
            // 后期抽取比例改变，使用同一敌种在对应概率区间中的样本比较属性。
            model.State.Advance(3360,false);Set("enemyRandom",new SampleRandom(lateSample));Call("Spawn");var late=enemies.Values.Single(e=>e.Id!=early.Id);
            Assert.That(late.ConfigId,Is.EqualTo(early.ConfigId));
            Assert.That(late.MaxHealth,Is.EqualTo(early.MaxHealth));
            Assert.That(late.Damage,Is.EqualTo(early.Damage));
            Assert.That(late.Speed,Is.EqualTo(early.Speed).Within(.00001f));
        }
        /// <summary>固定抽样使各个时间点选择同一敌种。</summary>
        private sealed class SampleRandom:System.Random
        {
            private readonly double sample;
            public SampleRandom(double sample){this.sample=sample;}
            public override double NextDouble()=>sample;
        }
        /// <summary>同一随机位置后期可选到进阶敌人，但不能改写已存活的普通丧尸。</summary>
        [Test] public void NewPhaseOnlyChangesNewSpawns()
        {
            Prepare();Set("enemyRandom",new SampleRandom(.35d));Call("Spawn");
            var enemies=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");var old=enemies.Values.Single();
            var before=(old.ConfigId,old.MaxHealth,old.Damage,old.Speed);
            Assert.That(old.ConfigId,Is.EqualTo("enemy.arcade.zombie.shambler"));
            model.State.Advance(600,false);Call("Spawn");
            var added=enemies.Values.Single(e=>e.Id!=old.Id);
            Assert.That(added.ConfigId,Is.EqualTo("enemy.arcade.zombie.gaunt"));
            Assert.That((old.ConfigId,old.MaxHealth,old.Damage,old.Speed),Is.EqualTo(before));
        }
        [Test] public void SpawnUsesUnlockedRosterAndPerModeStats()
        {
            Prepare();Set("enemyRandom",new FixedRandom());model.State.Advance(120,false);Call("Spawn");
            var e=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Values.Single();
            Assert.That(e.ConfigId,Is.EqualTo("enemy.arcade.zombie.gaunt"));Assert.That(e.MaxHealth,Is.EqualTo(90));
            Assert.That(e.Speed,Is.EqualTo(1.8f*1.7f).Within(.001));Assert.That(e.Damage,Is.EqualTo(12));
        }
        /// <summary>爬出不依赖隐藏出生点；幸存者敌人不受已退役的总量配置限制。</summary>
        [Test] public void GroundSpawnIgnoresHiddenLaneAndFormerAliveLimit()
        {
            Prepare();Set("view",new View{Hidden=false});Call("Spawn");
            var enemies=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies");Assert.That(enemies.Count,Is.EqualTo(1));enemies.Clear();
            Set("view",new View());for(int i=0;i<60;i++)enemies.Add(1000+i,new ArcadeEnemyRuntime());
            Call("Spawn");Assert.That(enemies.Count,Is.EqualTo(61));
        }
        [Test] public void ZombieGrabDamagesAfterWindupAndCancelsOutOfRange()
        {
            Prepare();
            Set("player", Vector2.zero);
            var e=new ArcadeEnemyRuntime{Id=11,ConfigId="enemy.arcade.zombie.shambler",Position=new Vector2(.7f,0),Damage=10};
            Call("TickMeleeEnemy",e,.1f);Assert.That(playerModel.Health,Is.EqualTo(100));Assert.That(e.MeleeWindupRemaining,Is.GreaterThan(0));
            e.Position=new Vector2(3,0);Call("TickMeleeEnemy",e,1f);Assert.That(playerModel.Health,Is.EqualTo(100));Assert.That(e.MeleeWindupActive,Is.False);
            e.Position=new Vector2(.7f,0);Call("TickMeleeEnemy",e,.1f);Call("TickMeleeEnemy",e,.5f);Assert.That(playerModel.Health,Is.EqualTo(90));
            Assert.That(e.MeleeRecoveryRemaining,Is.GreaterThan(0));
        }
        [Test] public void ApproachingExactMeleeBoundaryStillStartsAndHits()
        {
            Prepare();Set("player",new Vector2(4,0));
            var navigation=new SurvivorNavigation(40,40,.3f,Array.Empty<ArcadeObstacleDefinition>());navigation.SetTarget(new Vector2(4,0));Set("navigation",navigation);
            var e=new ArcadeEnemyRuntime{Id=11,ConfigId="enemy.arcade.zombie.shambler",Position=new Vector2(4.9f,0),Damage=10,Speed=2.2f};
            Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Add(e.Id,e);
            Call("TickEnemies",.05f);Assert.That(e.MeleeWindupActive,Is.True,"浮点边界不能让敌人永久站住");
            for(int i=0;i<10;i++)Call("TickEnemies",.05f);
            Assert.That(playerModel.Health,Is.EqualTo(90));
        }

        /// <summary>同一帧的模型与近战朝向使用实际扣血目标，路障拦截后前摇也继续指向路障。</summary>
        [Test]
        public void DefenseEnemyFacesTheBarricadeBaseAndPlayerItDamages()
        {
            var view = new View();
            Set("view", view);
            Prepare();
            var run = new DefenseRunModel();
            var facilities = new DefenseFacilityModel();
            var facilitySystem = new DefenseFacilitySystem();
            var targets = new DefenseEnemyTargetSystem();
            architecture.RegisterModel(run);
            architecture.RegisterModel(facilities);
            architecture.RegisterSystem(new DefenseRunSystem());
            architecture.RegisterSystem(facilitySystem);
            architecture.RegisterSystem(targets);
            run.Active = true;
            run.BaseHealth = 100;

            var basePosition = new Vector2(3.5f, 0f);
            var playerPosition = new Vector2(5f, -4f);
            var barricadePosition = new Vector2(1.3f, .05f);
            Set("player", playerPosition);
            targets.BeginRun(basePosition, playerPosition);
            var barricade = new DefenseFacilityState
            {
                InstanceId = "test-barricade", FacilityId = "barricade",
                Position = barricadePosition, Health = 20, MaxHealth = 20
            };
            facilities.Facilities.Add(barricade.InstanceId, barricade);

            var enemies = architecture.GetSystem<SurvivorEnemySystem>();
            var enemy = new ArcadeEnemyRuntime
            {
                Id = 11, ConfigId = "enemy.arcade.zombie.shambler", Health = 100, MaxHealth = 100, Damage = 10, Speed = 2.2f
            };
            Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Add(enemy.Id, enemy);
            Assert.That(targets.TryGetNearestTarget(enemy.Position, out var nearest), Is.True);
            Assert.That(nearest.Kind, Is.EqualTo(DefenseTargetKind.Facility));
            enemies.TickEnemies(.2f);
            var blockedTarget = new DefenseTargetState(DefenseTargetKind.Facility, barricade.InstanceId, barricadePosition);
            AssertFacing(facilitySystem.GetAttackPoint(blockedTarget, enemy.Position));
            Assert.That(enemy.MeleeWindupActive, Is.True);
            enemies.TickEnemies(.5f);
            Assert.That(barricade.Health, Is.EqualTo(10));
            Assert.That(run.BaseHealth, Is.EqualTo(100));
            Assert.That(playerModel.Health, Is.EqualTo(100));
            AssertFacing(facilitySystem.GetAttackPoint(blockedTarget, enemy.Position));

            Assert.That(facilitySystem.TryApplyDamage(barricade.InstanceId, 10), Is.True);
            for (int frame = 0; frame < 40 && run.BaseHealth == 100; frame++) enemies.TickEnemies(.05f);
            Assert.That(run.BaseHealth, Is.EqualTo(90));
            AssertFacing(facilitySystem.GetAttackPoint(
                new DefenseTargetState(DefenseTargetKind.Base, "base", basePosition), enemy.Position));

            playerPosition = enemy.Position + Vector2.down * .5f;
            Set("player", playerPosition);
            for (int frame = 0; frame < 40 && playerModel.Health == 100; frame++) enemies.TickEnemies(.05f);
            Assert.That(playerModel.Health, Is.EqualTo(90));
            Assert.That(run.BaseHealth, Is.EqualTo(90));
            AssertFacing(playerPosition);

            void AssertFacing(Vector2 attackPoint)
            {
                Assert.That(enemies.SyncEnemyPresentations(), Is.True);
                var expected = attackPoint - enemy.Position;
                Assert.That(view.Facing, Is.EqualTo(expected));
                Assert.That(view.MeleeFacing, Is.EqualTo(expected));
            }
        }

        /// <summary>所有完工建筑截停敌人，施工和拆除后的占地可通行。</summary>
        [Test]
        public void DefenseBuildingsBlockEnemiesAfterConstruction()
        {
            var run = new DefenseRunModel { BaseHealth = 100 };
            var facilities = new DefenseFacilityModel();
            var facilitySystem = new DefenseFacilitySystem();
            architecture.RegisterModel(run);
            architecture.RegisterModel(facilities);
            architecture.RegisterSystem(facilitySystem);

            var origin = new Vector2(-4f, .2f);
            var destination = new Vector2(4f, .2f);
            const float radius = .3f;
            AssertBlocked(DefenseTargetKind.Base, DefenseFacilitySystem.BaseHalfExtents.x);
            run.BaseHealth = 0;
            Assert.That(facilitySystem.TryBlockMovement(origin, destination, radius, out _, out _), Is.False);

            foreach (var id in new[] { "barricade", "turret", DefenseFacilitySystem.MedicalStationId })
            {
                var facility = new DefenseFacilityState
                {
                    InstanceId = id, FacilityId = id, QuarterTurns = 1, Health = 100, BuildRemainingSeconds = .05f
                };
                facilities.Facilities.Add(id, facility);
                Assert.That(facilitySystem.TryBlockMovement(origin, destination, radius, out _, out _), Is.False);
                facility.BuildRemainingSeconds = 0f;
                AssertBlocked(DefenseTargetKind.Facility, DefenseFacilitySystem.GetHalfExtents(id, 1).x);
                Assert.That(facilitySystem.Destroy(id), Is.True);
                Assert.That(facilitySystem.TryBlockMovement(origin, destination, radius, out _, out _), Is.False);
            }

            var enemy = new ArcadeEnemyRuntime { Id = 11, Health = 100 };
            Get<Dictionary<int, ArcadeEnemyRuntime>>("enemies").Add(enemy.Id, enemy);
            var footprint = DefenseFacilitySystem.BaseHalfExtents;
            Assert.That(facilitySystem.AdvanceConstruction(.05f, .05f, Vector2.zero, footprint), Is.EqualTo(.05f));
            enemy.Position = destination;
            Assert.That(facilitySystem.AdvanceConstruction(.05f, .05f, Vector2.zero, footprint), Is.Zero);

            void AssertBlocked(DefenseTargetKind kind, float halfWidth)
            {
                Assert.That(facilitySystem.TryBlockMovement(origin, destination, radius, out var stopped, out var blocker), Is.True);
                Assert.That(blocker.Kind, Is.EqualTo(kind));
                Assert.That(stopped.x, Is.EqualTo(-halfWidth - radius - .001f).Within(.0001f));
                Assert.That(facilitySystem.GetAttackPoint(blocker, stopped), Is.EqualTo(new Vector2(-halfWidth, origin.y)));
            }
        }

        /// <summary>同一个波次刷新点允许敌人生成，并且会挡住玩家和建筑。</summary>
        [Test]
        public void DefenseWaveSpawnPointBlocksOnlyPlayerAndConstruction()
        {
            var catalog = Get<ArcadeConfigCatalogDefinition>("catalog");
            var view = Get<ISurvivorTestCombatViewPort>("view");
            var player = architecture.GetSystem<SurvivorPlayerSystem>();
            var enemies = architecture.GetSystem<SurvivorEnemySystem>();
            var spawn = new Vector2(config.MinimumSpawnDistance + 3f, 0f);
            var halfSize = Vector2.one * (spawn.x + 10f);
            var points = new[] { spawn };
            var obstacles = Array.Empty<ArcadeObstacleDefinition>();
            player.Configure(config, catalog, config.Layout, obstacles, view, halfSize);
            Assert.That(enemies.Configure(config, catalog, config.Layout, obstacles, view, view,
                (_, _) => 0f, _ => { }, out var error, halfSize, points), Is.True, error);
            player.AddWaveSpawnObstacles(points, enemies.MaximumBodyRadius);
            player.BeginRun(Vector2.zero, config.PlayerMaxHealth);
            Assert.That(enemies.TrySpawnEnemyForMode("shambler", out error), Is.True, error);
            Assert.That(Get<Dictionary<int, ArcadeEnemyRuntime>>("enemies").Values.Single().Position, Is.EqualTo(spawn));

            float edge = spawn.x - enemies.MaximumBodyRadius - catalog.Rule.PlayerRadius;
            playerModel.Position = new Vector2(edge - .1f, 0f);
            player.Advance(.2f / config.PlayerMoveSpeed, Vector2.right, 1f);
            Assert.That(player.Position.x, Is.EqualTo(edge).Within(.0001f));
            playerModel.Position = Vector2.zero;
            Assert.That(player.HasBuildingClearance(spawn, DefenseFacilitySystem.BaseHalfExtents), Is.False);

            player.Configure(config, catalog, config.Layout, obstacles, view, halfSize);
            Assert.That(player.HasBuildingClearance(spawn, DefenseFacilitySystem.BaseHalfExtents), Is.True);
        }

        /// <summary>驻守怪开局可见、依视线追击、回到出生点后逐步回血，且独立于波次。</summary>
        [Test]
        public void DefenseGuardChasesReturnsAndRecoversOverFiveSeconds()
        {
            var catalog = Get<ArcadeConfigCatalogDefinition>("catalog");
            var view = Get<ISurvivorTestCombatViewPort>("view");
            var enemies = architecture.GetSystem<SurvivorEnemySystem>();
            var walls = new[] { new ArcadeObstacleDefinition(3f, 0f, .5f, 1f) };
            Assert.That(enemies.Configure(config, catalog, config.Layout, walls, view, view,
                (_, _) => 0f, _ => { }, out var error, Vector2.one * 32f), Is.True, error);
            enemies.BeginRun();
            var point = new MapGuardSpawnPoint(Vector2.zero, "enemy.arcade.zombie.shambler");
            Assert.That(enemies.TryValidateGuardPoints(new[] { point }, out error), Is.True, error);
            enemies.SpawnGuards(new[] { point });
            var enemy = Get<Dictionary<int, ArcadeEnemyRuntime>>("enemies").Values.Single();
            Assert.That(enemy.Position, Is.EqualTo(point.Position));
            Assert.That(enemies.ActiveWaveEnemyCount, Is.Zero);

            playerModel.Position = new Vector2(6f, 0f);
            enemies.TickEnemies(.1f);
            Assert.That(enemy.GuardPhase, Is.EqualTo(DefenseGuardPhase.Waiting));
            playerModel.Position = new Vector2(0f, -6f);
            enemies.TickEnemies(.1f);
            Assert.That(enemy.GuardPhase, Is.EqualTo(DefenseGuardPhase.Chasing));
            Assert.That(enemy.Position.y, Is.LessThan(0f));

            int damage = enemy.MaxHealth / 2;
            enemies.ApplyDamage(enemy.Id, damage);
            int injuredHealth = enemy.Health;
            enemy.Position = new Vector2(0f, -15f);
            playerModel.Position = new Vector2(0f, -26f);
            enemies.TickEnemies(.1f);
            Assert.That(enemy.GuardPhase, Is.EqualTo(DefenseGuardPhase.Returning));
            Assert.That(enemy.Position.y, Is.GreaterThan(-15f));
            enemy.Position = new Vector2(0f, -.01f);
            enemies.TickEnemies(.1f);
            Assert.That(enemy.GuardPhase, Is.EqualTo(DefenseGuardPhase.Recovering));
            Assert.That(enemy.Position, Is.EqualTo(point.Position));
            Assert.That(enemy.Health, Is.EqualTo(injuredHealth));

            enemies.TickEnemies(2.5f);
            Assert.That(enemy.Health, Is.EqualTo(injuredHealth + damage / 2));
            enemies.TickEnemies(2.5f);
            Assert.That(enemy.Health, Is.EqualTo(enemy.MaxHealth));
            Assert.That(enemy.GuardPhase, Is.EqualTo(DefenseGuardPhase.Waiting));

            enemy.GuardPhase = DefenseGuardPhase.Recovering;
            enemies.ApplyDamage(enemy.Id, 1);
            Assert.That(enemy.GuardPhase, Is.EqualTo(DefenseGuardPhase.Chasing));
            enemies.ApplyDamage(enemy.Id, enemy.Health);
            Assert.That(enemies.ActiveEnemyCount, Is.Zero);
        }

        /// <summary>据点空手开局，武器依次补齐快捷槽和背包，满包时留在地上。</summary>
        [Test]
        public void DefenseStartsUnarmedAndEquipsOnlyTheFirstPickupBeforeSlotsFill()
        {
            Assert.That(provider.TryGetDefenseMap("map_example", out var map, out var defense, out var error), Is.True, error);
            Assert.That(provider.TryGetMapSpawns(map.MapId, out var spawns, out error), Is.True, error);
            var spawn = spawns.Single(value => value.ObjectType == MapSpawnObjectType.Player);
            Assert.That(provider.TryGetPlayer(spawn.ConfigId, out var fighter, out error), Is.True, error);
            var view = Get<ISurvivorTestCombatViewPort>("view");
            weaponSystem.Configure(config, Get<ArcadeConfigCatalogDefinition>("catalog"), weaponSystem.PrimaryWeapon,
                default, Array.Empty<ArcadeObstacleDefinition>(), view, view, view, fighter);
            architecture.RegisterModel(new DefenseRunModel { Phase = DefenseRunPhase.Playing });
            var inventory = new DefenseGroundWeaponModel();
            architecture.RegisterModel(inventory);
            architecture.RegisterModel(new DefenseBackpackModel());
            var backpack = new DefenseBackpackSystem();
            architecture.RegisterSystem(backpack);
            backpack.Begin(defense.BackpackCapacity);
            var app = new AppStateModel();
            app.CurrentState.Value = AppState.Playing;
            architecture.RegisterModel(app);
            architecture.RegisterSystem(system);
            var groundWeapons = new DefenseGroundWeaponSystem();
            architecture.RegisterSystem(groundWeapons);
            weaponSystem.EquipStartingWeapon();
            groundWeapons.Begin(defense, map.MapId);

            var sword = defense.GroundWeapons.Single(x => x.WeaponId == "weapon.short-sword");
            var greatsword = defense.GroundWeapons.Single(x => x.WeaponId == "weapon.greatsword");
            Assert.That(inventory.Pickups.Values.Select(pickup => pickup.WeaponId),
                Is.EquivalentTo(new[] { sword.WeaponId, greatsword.WeaponId, "weapon.bow", "weapon.crossbow" }));
            Assert.That(groundWeapons.WeaponInSlot(0), Is.Null);
            Assert.That(groundWeapons.WeaponInSlot(1), Is.Null);
            Assert.That(groundWeapons.TrySelectSlot(0), Is.False);
            Assert.That(groundWeapons.TrySelectSlot(1), Is.False);
            Assert.That(groundWeapons.TryToggleFists(), Is.False);
            float leftmostPickup = inventory.Pickups.Values.Min(pickup => pickup.Position.x);
            playerModel.Position = new Vector2(leftmostPickup - 5f, sword.Position.y);
            Assert.That(groundWeapons.TryGetNearby(out _), Is.False);
            playerModel.Position = sword.Position;
            Assert.That(groundWeapons.TryGetNearby(out var nearby), Is.True);
            Assert.That(nearby.WeaponId, Is.EqualTo(sword.WeaponId));
            Assert.That(groundWeapons.ActiveSlot, Is.EqualTo(DefenseGroundWeaponSystem.FistSlot));
            Assert.That(weaponSystem.HasRifleEquipped, Is.False);
            Assert.That(weaponSystem.EquippedPrimary.Damage, Is.EqualTo(fighter.UnarmedAttackDamage));
            Assert.That(weaponSystem.EquippedPrimary.MeleeRange, Is.EqualTo(fighter.UnarmedAttackRange));
            Assert.That(weaponSystem.EquippedPrimary.FireIntervalSeconds, Is.EqualTo(fighter.UnarmedAttackCooldownSeconds));
            Assert.That(weaponSystem.EquippedPrimary.MeleeArcDegrees, Is.EqualTo(fighter.UnarmedMeleeArcDegrees));
            var enemies = Get<Dictionary<int, ArcadeEnemyRuntime>>("enemies");
            var aimed = new ArcadeEnemyRuntime
            {
                Id = 100, Health = 100, Position = playerModel.Position + Vector2.right * (fighter.UnarmedAttackRange * .75f)
            };
            enemies.Add(aimed.Id, aimed);
            architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, aimed.Position, true);
            architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, aimed.Position, true);
            Assert.That(aimed.Health, Is.EqualTo(100 - fighter.UnarmedAttackDamage));
            enemies.Remove(aimed.Id);
            Assert.That(groundWeapons.TryPickup(nearby.Id), Is.True);
            Assert.That(groundWeapons.ActiveSlot, Is.EqualTo(0));
            Assert.That(groundWeapons.WeaponInSlot(0), Is.EqualTo(sword.WeaponId));
            Assert.That(groundWeapons.WeaponInSlot(1), Is.Null);
            Assert.That(weaponSystem.EquippedPrimary.Id, Is.EqualTo(sword.WeaponId));
            Assert.That(groundWeapons.TryGetNearby(out _), Is.False);

            playerModel.Position = greatsword.Position;
            Assert.That(groundWeapons.TryToggleFists(), Is.True);
            Assert.That(groundWeapons.TryGetNearby(out var second), Is.True);
            Assert.That(groundWeapons.TryPickup(second.Id), Is.True);
            Assert.That(groundWeapons.ActiveSlot, Is.EqualTo(DefenseGroundWeaponSystem.FistSlot));
            Assert.That(groundWeapons.WeaponInSlot(1), Is.EqualTo(greatsword.WeaponId));
            Assert.That(groundWeapons.TryToggleFists(), Is.True);
            Assert.That(weaponSystem.EquippedPrimary.Id, Is.EqualTo(sword.WeaponId));
            Assert.That(groundWeapons.TrySelectSlot(1), Is.True);

            const string dropId = "enemy.101";
            inventory.Pickups.Add(dropId, new DefenseGroundWeaponPickup(dropId, new DefenseWeaponInstance(sword.WeaponId, 100), greatsword.Position));
            Assert.That(groundWeapons.TrySelectFists(), Is.True);
            Assert.That(groundWeapons.TryPickup(dropId), Is.True);
            Assert.That(groundWeapons.ActiveSlot, Is.EqualTo(DefenseGroundWeaponSystem.FistSlot));
            Assert.That(inventory.Pickups.ContainsKey(dropId), Is.False);
            Assert.That(backpack.WeaponInSlot(0), Is.EqualTo(sword.WeaponId));
            Assert.That(groundWeapons.WeaponInSlot(1), Is.EqualTo(greatsword.WeaponId));

            Assert.That(groundWeapons.TryToggleFists(), Is.True);
            Assert.That(groundWeapons.TrySwapBackpackWeapon(0, 1), Is.True);
            Assert.That(groundWeapons.ActiveSlot, Is.EqualTo(1));
            Assert.That(weaponSystem.EquippedPrimary.Id, Is.EqualTo(sword.WeaponId));
            Assert.That(groundWeapons.WeaponInSlot(0), Is.EqualTo(sword.WeaponId));
            Assert.That(backpack.WeaponInSlot(0), Is.EqualTo(greatsword.WeaponId));

            for (int slot = 1; slot < backpack.Capacity; slot++)
                Assert.That(backpack.TryAdd(new DefenseWeaponInstance(sword.WeaponId, 100)), Is.True);
            inventory.Pickups.Add(dropId, new DefenseGroundWeaponPickup(dropId, new DefenseWeaponInstance(greatsword.WeaponId, 100), greatsword.Position));
            Assert.That(groundWeapons.TryPickup(dropId), Is.False);
            Assert.That(groundWeapons.TryGetNearby(out var dropped), Is.True);
            Assert.That(dropped.Id, Is.EqualTo(dropId));

            Assert.That(groundWeapons.TryDropBackpackWeapon(0), Is.True);
            Assert.That(backpack.WeaponInSlot(0), Is.Null);
            Assert.That(inventory.Pickups.Values.Any(item => item.Id != dropId &&
                item.WeaponId == greatsword.WeaponId && item.Position == greatsword.Position), Is.True);
            backpack.Stop();
            groundWeapons.Stop();
        }

        /// <summary>武器在出生时确定，死亡时只掉落敌人实际携带的武器。</summary>
        [Test]
        public void DefenseEnemyDropsOnlyItsCarriedWeapon()
        {
            Assert.That(provider.TryGetDefenseMap("map_example", out var map, out var defense, out var error), Is.True, error);
            architecture.RegisterModel(new DefenseRunModel { Phase = DefenseRunPhase.Playing });
            var inventory = new DefenseGroundWeaponModel();
            architecture.RegisterModel(inventory);
            var groundWeapons = new DefenseGroundWeaponSystem();
            architecture.RegisterSystem(groundWeapons);
            groundWeapons.Begin(defense, map.MapId);

            const string enemyConfigId = "enemy.arcade.zombie.shambler";
            var sword = groundWeapons.SelectCarriedWeapon(enemyConfigId, .04f);
            var greatsword = groundWeapons.SelectCarriedWeapon(enemyConfigId, .09f);
            Assert.That(sword, Is.EqualTo("weapon.short-sword"));
            Assert.That(greatsword, Is.EqualTo("weapon.greatsword"));
            Assert.That(groundWeapons.SelectCarriedWeapon(enemyConfigId, .12f), Is.Null);
            Assert.That(groundWeapons.SelectCarriedWeapon("enemy.arcade.zombie.gaunt", .01f), Is.Null);

            var enemySystem = architecture.GetSystem<SurvivorEnemySystem>();
            var enemies = Get<Dictionary<int, ArcadeEnemyRuntime>>("enemies");
            var position = new Vector2(4f, 3f);
            enemies.Add(100, new ArcadeEnemyRuntime
            {
                Id = 100, ConfigId = enemyConfigId, Position = position, Health = 10, MaxHealth = 10,
                DefenseCarriedWeaponId = greatsword
            });
            enemies.Add(101, new ArcadeEnemyRuntime
            {
                Id = 101, ConfigId = enemyConfigId, Position = position, Health = 10, MaxHealth = 10
            });
            ((ICanInit)groundWeapons).Init();
            try
            {
                enemySystem.ApplyDamage(100, 10);
                enemySystem.ApplyDamage(100, 10);
                enemySystem.ApplyDamage(101, 10);

                var drops = inventory.Pickups.Values.Where(pickup => pickup.Id.StartsWith("enemy.", StringComparison.Ordinal)).ToArray();
                Assert.That(drops, Has.Length.EqualTo(1));
                Assert.That(drops[0].Id, Is.EqualTo("enemy.100"));
                Assert.That(drops[0].WeaponId, Is.EqualTo(greatsword));
                Assert.That(drops[0].Position, Is.EqualTo(position));
            }
            finally
            {
                groundWeapons.Deinit();
            }
        }

        /// <summary>据点持械敌人使用武器表的伤害和距离，近战时序仍取敌种。</summary>
        [Test]
        public void DefenseArmedEnemiesUseSharedWeaponDamageAndReach()
        {
            Assert.That(provider.TryGetDefenseMap("map_example", out var map, out var defense, out var error), Is.True, error);
            var run = new DefenseRunModel { Active = true, Phase = DefenseRunPhase.Playing };
            var facilities = new DefenseFacilityModel();
            var targets = new DefenseEnemyTargetSystem();
            var groundWeapons = new DefenseGroundWeaponSystem();
            architecture.RegisterModel(run);
            architecture.RegisterModel(facilities);
            architecture.RegisterModel(new DefenseGroundWeaponModel());
            architecture.RegisterSystem(new DefenseFacilitySystem());
            architecture.RegisterSystem(new DefenseRunSystem());
            architecture.RegisterSystem(targets);
            architecture.RegisterSystem(groundWeapons);

            var catalog = Get<ArcadeConfigCatalogDefinition>("catalog");
            var view = Get<ISurvivorTestCombatViewPort>("view");
            var enemySystem = architecture.GetSystem<SurvivorEnemySystem>();
            var enemies = architecture.GetModel<SurvivorEnemyModel>().enemies;
            var spawn = new Vector2(config.MinimumSpawnDistance + 3f, 0f);
            var halfSize = Vector2.one * (spawn.x + 10f);
            Assert.That(enemySystem.Configure(config, catalog, config.Layout, Array.Empty<ArcadeObstacleDefinition>(),
                view, view, (_, _) => 0f, _ => { }, out error, halfSize, new[] { spawn }), Is.True, error);
            enemySystem.BeginRun();
            const string shambler = "enemy.arcade.zombie.shambler";
            Assert.That(provider.TryGetEnemy(shambler, out var claws, out error), Is.True, error);
            var randomState = UnityEngine.Random.state;
            UnityEngine.Random.InitState(29);
            try
            {
                var sword = SetSpawnWeapon("weapon.short-sword");
                var wave = SpawnWaveEnemy();
                playerModel.Position = spawn - Vector2.right * (sword.MeleeRange - .1f);
                targets.BeginRun(Vector2.zero, playerModel.Position);
                enemySystem.TickEnemies(.05f);
                Assert.That(wave.Position, Is.EqualTo(spawn));
                Assert.That(wave.MeleeWindupRemaining, Is.EqualTo(claws.TelegraphSeconds));
                enemySystem.TickEnemies(claws.TelegraphSeconds + .01f);
                Assert.That(playerModel.Health, Is.EqualTo(config.PlayerMaxHealth - sword.Damage));
                Assert.That(wave.AttackCooldown, Is.EqualTo(claws.AttackCooldownSeconds));
                enemySystem.ClearWaveEnemies();

                var greatsword = SetSpawnWeapon("weapon.greatsword");
                var guardPoint = Vector2.zero;
                enemySystem.SpawnGuards(new[] { new MapGuardSpawnPoint(guardPoint, shambler) });
                enemySystem.EquipDefenseGuards(groundWeapons);
                var guard = enemies.Values.Single();
                Assert.That(guard.Damage, Is.EqualTo(greatsword.Damage));
                Assert.That(guard.AttackRange, Is.EqualTo(greatsword.MeleeRange));

                wave = SpawnWaveEnemy();
                playerModel.Position = spawn + Vector2.right * 7f;
                var barricade = new DefenseFacilityState
                {
                    InstanceId = "sword-test-barricade", FacilityId = "barricade",
                    Position = spawn + Vector2.right * (greatsword.MeleeRange - .15f), Health = 100, MaxHealth = 100
                };
                facilities.Facilities.Add(barricade.InstanceId, barricade);
                run.BaseHealth = 100;
                targets.BeginRun(spawn + Vector2.right * 9f, playerModel.Position);
                enemySystem.TickEnemies(.05f);
                enemySystem.TickEnemies(claws.TelegraphSeconds + .01f);
                Assert.That(barricade.Health, Is.EqualTo(100 - greatsword.Damage));
                Assert.That(run.BaseHealth, Is.EqualTo(100));
                facilities.Facilities.Clear();
                targets.BeginRun(spawn + Vector2.right * (greatsword.MeleeRange + .25f), playerModel.Position);
                for (int frame = 0; frame < 40 && run.BaseHealth == 100; frame++) enemySystem.TickEnemies(.05f);
                Assert.That(run.BaseHealth, Is.EqualTo(100 - greatsword.Damage));
                Assert.That(wave.AttackRange, Is.EqualTo(greatsword.MeleeRange));
            }
            finally
            {
                UnityEngine.Random.state = randomState;
                groundWeapons.Stop();
            }

            ArcadeWeaponDefinition SetSpawnWeapon(string weaponId)
            {
                defense.GroundWeapons = new[] { new DefenseGroundWeaponDefinition
                {
                    MapId = map.MapId, WeaponId = weaponId, EnemyId = "shambler", DropChance = 1f
                } };
                groundWeapons.Begin(defense, map.MapId);
                return catalog.Weapons.Single(weapon => weapon.Id == weaponId);
            }

            ArcadeEnemyRuntime SpawnWaveEnemy()
            {
                playerModel.Position = Vector2.zero;
                Assert.That(enemySystem.TrySpawnEnemyForMode("shambler", out var spawnError), Is.True, spawnError);
                return enemies.Values.Single(enemy => enemy.GuardPhase == DefenseGuardPhase.None);
            }
        }

        /// <summary>据点步枪需要按住攻击，且可向没有目标的方向射击。</summary>
        [Test]
        public void DefenseRifleRequiresHeldAttackAndFiresTowardPointer()
        {
            playerModel.Position = Vector2.zero;
            var magazine = architecture.GetSystem<SurvivorMagazineSystem>();
            int initialRounds = magazine.Snapshot.Rounds;
            var bullets = Get<Dictionary<int, ArcadeProjectileRuntime>>("bullets");

            architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, Vector2.right, false);
            Assert.That(playerModel.Facing, Is.EqualTo(Vector2.right));
            Assert.That(bullets, Is.Empty);

            architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, Vector2.right, true);
            Assert.That(bullets.Values.Single().Velocity.normalized, Is.EqualTo(Vector2.right));
            Assert.That(magazine.Snapshot.Rounds, Is.EqualTo(initialRounds - 1));

            architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, Vector2.up, true);
            Assert.That(bullets.Count, Is.EqualTo(1));
            weaponSystem.AdvanceFrameClock(1f);
            architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, Vector2.up, false);
            Assert.That(bullets.Count, Is.EqualTo(1));
            architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, Vector2.up, true);
            Assert.That(bullets.Count, Is.EqualTo(2));
            Assert.That(bullets.Values.Any(projectile => projectile.Velocity.normalized == Vector2.up), Is.True);
        }

        /// <summary>据点弓箭沿瞄准方向发射，换装前后都不消耗步枪弹药。</summary>
        [Test]
        public void DefenseBowFiresConfiguredArrowWithoutConsumingRifleAmmo()
        {
            playerModel.Position = Vector2.zero;
            var equipped = TrackDefenseWeapon("weapon.bow");
            Assert.That(weaponSystem.TryEquipDefenseWeapon("weapon.bow"), Is.True);
            var bow = weaponSystem.EquippedPrimary;
            var magazine = architecture.GetSystem<SurvivorMagazineSystem>();
            int rounds = magazine.Snapshot.Rounds;
            var bullets = Get<Dictionary<int, ArcadeProjectileRuntime>>("bullets");

            architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, Vector2.up, false);
            Assert.That(bullets, Is.Empty);
            architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, Vector2.up, true);
            architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, Vector2.right, true);

            var arrow = bullets.Values.Single();
            Assert.That(arrow.Velocity, Is.EqualTo(Vector2.up * bow.ProjectileSpeed));
            Assert.That(arrow.Damage, Is.EqualTo(bow.Damage));
            Assert.That(arrow.RemainingSeconds, Is.EqualTo(bow.ProjectileLifetimeSeconds));
            Assert.That(weaponSystem.TryEquipDefenseWeapon("weapon.short-sword"), Is.True);
            Assert.That(equipped.Durability, Is.EqualTo(99));
            Assert.That(arrow.SourceWeaponId, Is.EqualTo(bow.Id));
            Assert.That(arrow.ProjectileVisualResourceName, Is.EqualTo(bow.ProjectileVisualResourceName));
            Assert.That(magazine.Snapshot.Rounds, Is.EqualTo(rounds));
        }

        /// <summary>弩发射后要完成装填，切换武器时收起装填表现。</summary>
        [Test]
        public void DefenseCrossbowUsesLongerCycleAndStopsShowingReloadAfterSwap()
        {
            playerModel.Position = Vector2.zero;
            Assert.That(weaponSystem.TryEquipDefenseWeapon("weapon.bow"), Is.True);
            var bow = weaponSystem.EquippedPrimary;
            Assert.That(weaponSystem.TryEquipDefenseWeapon("weapon.crossbow"), Is.True);
            var crossbow = weaponSystem.EquippedPrimary;
            Assert.That(crossbow.Damage, Is.GreaterThan(bow.Damage));
            Assert.That(crossbow.FireIntervalSeconds, Is.GreaterThan(bow.FireIntervalSeconds));
            var bullets = Get<Dictionary<int, ArcadeProjectileRuntime>>("bullets");

            architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, Vector2.right, true);
            Assert.That(weaponSystem.TryGetCrossbowReloadProgress(out _), Is.False);
            weaponSystem.AdvanceFrameClock(bow.FireIntervalSeconds);
            Assert.That(weaponSystem.TryGetCrossbowReloadProgress(out var progress), Is.True);
            Assert.That(progress, Is.InRange(0f, 1f));
            architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, Vector2.right, true);
            Assert.That(bullets.Values.Single().Damage, Is.EqualTo(crossbow.Damage));
            weaponSystem.AdvanceFrameClock(crossbow.FireIntervalSeconds);
            architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, Vector2.right, true);
            Assert.That(bullets.Count, Is.EqualTo(2));

            Assert.That(weaponSystem.TryEquipDefenseWeapon("weapon.bow"), Is.True);
            Assert.That(weaponSystem.TryGetCrossbowReloadProgress(out _), Is.False);
        }

        /// <summary>自动攻击接入据点装备时，走同一套弓箭与耐久规则。</summary>
        [Test]
        public void AutoAttackUsesEquippedDefenseBowAndWearsIt()
        {
            playerModel.Position = Vector2.zero;
            var equipped = TrackDefenseWeapon("weapon.bow");
            Assert.That(weaponSystem.TryEquipDefenseWeapon("weapon.bow"), Is.True);
            var enemy = new ArcadeEnemyRuntime { Id = 100, Health = 100, Position = new Vector2(0, 2) };
            Get<Dictionary<int, ArcadeEnemyRuntime>>("enemies").Add(enemy.Id, enemy);

            architecture.GetSystem<SurvivorAutoAttackSystem>().Tick(Vector2.zero);

            var arrow = Get<Dictionary<int, ArcadeProjectileRuntime>>("bullets").Values.Single();
            Assert.That(arrow.SourceWeaponId, Is.EqualTo("weapon.bow"));
            Assert.That(arrow.Velocity, Is.EqualTo(Vector2.up * weaponSystem.EquippedPrimary.ProjectileSpeed));
            Assert.That(equipped.Durability, Is.EqualTo(99));
        }

        /// <summary>据点近战使用鼠标扇形，背后更近的敌人也不会吸引挥击。</summary>
        [Test]
        public void DefenseMeleeHitsOnlyInManualAimArc()
        {
            playerModel.Position = Vector2.zero;
            var equipped = TrackDefenseWeapon("weapon.short-sword");
            Assert.That(weaponSystem.TryEquipDefenseWeapon("weapon.short-sword"), Is.True);
            var blade = weaponSystem.EquippedPrimary;
            var aimed = new ArcadeEnemyRuntime { Id = 100, Health = 1000, Position = Vector2.right * blade.MeleeRange * .75f };
            var behind = new ArcadeEnemyRuntime { Id = 101, Health = 1000, Position = Vector2.left * blade.MeleeRange * .5f };
            var enemies = Get<Dictionary<int, ArcadeEnemyRuntime>>("enemies");
            enemies.Add(aimed.Id, aimed);
            enemies.Add(behind.Id, behind);

            architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, Vector2.right, false);
            Assert.That(aimed.Health, Is.EqualTo(1000));
            architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, Vector2.right, true);
            Assert.That(aimed.Health, Is.EqualTo(1000 - blade.Damage));
            Assert.That(behind.Health, Is.EqualTo(1000));
            Assert.That(equipped.Durability, Is.EqualTo(99));

            weaponSystem.AdvanceFrameClock(blade.FireIntervalSeconds);
            architecture.GetSystem<SurvivorManualAttackSystem>().TickInput(Vector2.zero, Vector2.up, true);
            Assert.That(equipped.Durability, Is.EqualTo(99));
        }

        private DefenseWeaponInstance TrackDefenseWeapon(string id)
        {
            var inventory = new DefenseGroundWeaponModel();
            architecture.RegisterModel(inventory);
            architecture.RegisterSystem(new DefenseGroundWeaponSystem());
            return inventory.Slots[0] = new DefenseWeaponInstance(id, 100);
        }

        [Test]
        public void DefenseBuildingsBlockPlayerAndRepairOverTime()
        {
            Assert.That(provider.TryGetDefense(out var catalog, out var error), Is.True, error);
            var run = new DefenseRunModel();
            var facilities = new DefenseFacilityModel();
            architecture.RegisterModel(run);
            architecture.RegisterModel(facilities);
            architecture.RegisterModel(new DefenseWaveModel());
            architecture.RegisterModel(new DefenseSupplyModel());
            architecture.RegisterModel(new DefenseResearchModel());
            var runSystem = new DefenseRunSystem();
            var facilitySystem = new DefenseFacilitySystem();
            var supplies = new DefenseSupplySystem();
            architecture.RegisterSystem(runSystem);
            architecture.RegisterSystem(facilitySystem);
            architecture.RegisterSystem(supplies);
            architecture.RegisterSystem(new DefenseEnemyTargetSystem());
            architecture.RegisterSystem(new DefenseWaveSystem());
            architecture.RegisterSystem(new DefenseResearchSystem());
            Assert.That(runSystem.StartNew("repair", 1, catalog, out error), Is.True, error);

            run.BasePosition = new Vector2(0f, 4f);
            run.BaseHealth = run.BaseMaxHealth / 2;
            var barricade = new DefenseFacilityState
            {
                InstanceId = "barricade-test", FacilityId = "barricade", Level = 2,
                Position = Vector2.zero, Health = 200, MaxHealth = 400
            };
            facilities.Facilities.Add(barricade.InstanceId, barricade);
            var origin = new Vector2(-2f, 0f);
            var destination = new Vector2(2f, 0f);
            Assert.That(facilitySystem.ResolvePlayerMovement(origin, destination, .3f).x, Is.LessThan(-.7f));
            Assert.That(facilitySystem.ResolvePlayerMovement(Vector2.zero, destination, .3f), Is.EqualTo(destination));
            Assert.That(facilitySystem.TryBlockMovement(origin, destination, .3f, out _, out var blocker), Is.True);
            Assert.That(blocker.Id, Is.EqualTo(barricade.InstanceId));
            var baseCrossing = facilitySystem.ResolvePlayerMovement(origin + run.BasePosition, destination + run.BasePosition, .3f);
            Assert.That(baseCrossing.x, Is.LessThan(-1.45f));
            barricade.BuildRemainingSeconds = 1f;
            Assert.That(facilitySystem.ResolvePlayerMovement(origin, destination, .3f), Is.EqualTo(destination));
            barricade.BuildRemainingSeconds = 0f;

            const string material = DefenseSupplySystem.BuildingMaterialId;
            playerModel.Position = origin;
            Assert.That(facilitySystem.TryGetRepairQuote(barricade.InstanceId, out int cost, out float seconds), Is.True);
            Assert.That(cost, Is.EqualTo(13));
            Assert.That(seconds, Is.EqualTo(1.5f));
            Assert.That(facilitySystem.TryRepair(barricade.InstanceId), Is.False);
            supplies.Add(material, 50);
            Assert.That(facilitySystem.TryRepair(barricade.InstanceId), Is.True);
            Assert.That(facilitySystem.TryRepair(barricade.InstanceId), Is.False);
            Assert.That(supplies.Count(material), Is.EqualTo(37));
            facilitySystem.TickWork(.5f);
            Assert.That(barricade.Health, Is.EqualTo(200));
            Assert.That(facilitySystem.TryApplyDamage(barricade.InstanceId, 10), Is.True);

            playerModel.Position = run.BasePosition;
            Assert.That(runSystem.TryRepairBase(), Is.True);
            Assert.That(run.BaseRepairRemainingSeconds, Is.EqualTo(catalog.Rule.BaseBuildSeconds * .5f));
            var capture = typeof(DefenseRunSystem).GetMethod("CaptureRestCheckpoint", flags);
            var checkpoint = (DefenseRunSaveData)capture.Invoke(runSystem, new object[] { 10f });
            runSystem.Stop();
            Assert.That(runSystem.TryRestore(checkpoint, catalog, out error), Is.True, error);
            var restored = facilities.Facilities[barricade.InstanceId];
            Assert.That(restored.RepairRemainingSeconds, Is.EqualTo(1f));
            runSystem.Tick(1f);
            Assert.That(restored.Health, Is.EqualTo(390));
            Assert.That(run.BaseHealth, Is.EqualTo(run.BaseMaxHealth / 2));
            Assert.That(runSystem.TryApplyBaseDamage(run.BaseHealth), Is.True);
            Assert.That(run.BaseRepairRemainingSeconds, Is.Zero);
        }

        /// <summary>主动拆除按耐久返料，敌人仍可追击主角，主据点完工后重新成为目标。</summary>
        [Test]
        public void DefenseDemolitionKeepsWaveRunningAndOnlyRefundsOnce()
        {
            Assert.That(provider.TryGetDefense(out var catalog, out var configError), Is.True, configError);
            var run = new DefenseRunModel();
            var wave = new DefenseWaveModel();
            var facilities = new DefenseFacilityModel();
            architecture.RegisterModel(run);
            architecture.RegisterModel(wave);
            architecture.RegisterModel(facilities);
            architecture.RegisterModel(new DefenseSupplyModel());
            architecture.RegisterModel(new DefenseResearchModel());
            var runSystem = new DefenseRunSystem();
            var facilitySystem = new DefenseFacilitySystem();
            var targets = new DefenseEnemyTargetSystem();
            var supplies = new DefenseSupplySystem();
            architecture.RegisterSystem(runSystem);
            architecture.RegisterSystem(facilitySystem);
            architecture.RegisterSystem(targets);
            architecture.RegisterSystem(supplies);
            var waves = new DefenseWaveSystem();
            architecture.RegisterSystem(waves);
            architecture.RegisterSystem(new DefenseResearchSystem());
            Assert.That(runSystem.StartNew("demolition", 1, catalog, out var runError), Is.True, runError);
            playerModel.Position = new Vector2(1f, 0f);
            targets.SetPlayerPosition(playerModel.Position);

            const string material = DefenseSupplySystem.BuildingMaterialId;
            var firstBasePosition = new Vector2(1f, -2f);
            Assert.That(run.BaseHealth, Is.Zero);
            Assert.That(supplies.Count(material), Is.Zero);
            Assert.That(runSystem.TryRebuildBaseAt(firstBasePosition), Is.False);
            Assert.That(targets.TryGetNearestTarget(Vector2.zero, out var openingTarget), Is.True);
            Assert.That(openingTarget.Kind, Is.EqualTo(DefenseTargetKind.Player));
            Assert.That(supplies.TryCollectPickup("map_material_02"), Is.True);
            Assert.That(runSystem.TryRebuildBaseAt(firstBasePosition), Is.True);
            Assert.That(supplies.Count(material), Is.Zero);
            Assert.That(runSystem.CanEvacuate, Is.False);
            runSystem.Tick(catalog.Rule.BaseBuildSeconds);
            Assert.That(run.BaseHealth, Is.EqualTo(run.BaseMaxHealth));
            Assert.That(runSystem.CanEvacuate, Is.True);

            facilities.Facilities.Add("barricade-test", new DefenseFacilityState
            {
                InstanceId = "barricade-test", FacilityId = "barricade",
                Level = 2, Health = 320, MaxHealth = 400, UpgradeRemainingSeconds = 1f
            });
            var initialMaterials = supplies.Count(material);
            Assert.That(facilitySystem.TryDemolish("barricade-test"), Is.True);
            Assert.That(facilitySystem.TryDemolish("barricade-test"), Is.False);
            Assert.That(facilities.Facilities.ContainsKey("barricade-test"), Is.False);
            Assert.That(supplies.Count(material) - initialMaterials, Is.EqualTo(20));

            var wallPosition = new Vector2(1.6f, 2f);
            var refundBalance = supplies.Count(material);
            Assert.That(facilitySystem.TryBuildAt("turret", wallPosition), Is.False);
            Assert.That(facilitySystem.TryBuildAt("barricade", playerModel.Position), Is.False);
            Assert.That(facilitySystem.TryBuildAt("barricade", playerModel.Position + Vector2.right * 4f), Is.False);
            Assert.That(supplies.Count(material), Is.EqualTo(refundBalance));
            Assert.That(facilitySystem.TryBuildAt("barricade", wallPosition), Is.True);
            var wall = facilities.Facilities.Values.Single();
            Assert.That(wall.Position, Is.EqualTo(wallPosition));
            Assert.That(wall.Health, Is.Zero);
            facilitySystem.TickWork(wall.BuildRemainingSeconds);
            Assert.That(wall.Health, Is.GreaterThan(0));
            Assert.That(facilitySystem.TryDemolish(wall.InstanceId), Is.True);
            Assert.That(supplies.Count(material), Is.EqualTo(refundBalance));

            Assert.That(runSystem.TryApplyBaseDamage(run.BaseMaxHealth / 2), Is.True);
            Assert.That(runSystem.TryDemolishBase(), Is.True);
            Assert.That(runSystem.TryDemolishBase(), Is.False);
            Assert.That(supplies.Count(material) - initialMaterials, Is.EqualTo(20 + catalog.Rule.BaseBuildCost / 2));
            Assert.That(run.Phase, Is.EqualTo(DefenseRunPhase.Playing));
            Assert.That(targets.TryGetNearestTarget(Vector2.zero, out var nearest), Is.True);
            Assert.That(nearest.Kind, Is.EqualTo(DefenseTargetKind.Player));

            var timeBefore = wave.PhaseRemainingSeconds;
            runSystem.Tick(.25f);
            Assert.That(wave.PhaseRemainingSeconds, Is.EqualTo(timeBefore - .25f));
            supplies.Add(material, catalog.Rule.BaseBuildCost);
            var newBasePosition = new Vector2(1f, 2f);
            Assert.That(runSystem.TryRebuildBaseAt(playerModel.Position), Is.False);
            Assert.That(runSystem.TryRebuildBaseAt(newBasePosition), Is.True);
            Assert.That(runSystem.TryRebuildBaseAt(newBasePosition), Is.False);
            Assert.That(run.BaseHealth, Is.Zero);

            var capture = typeof(DefenseRunSystem).GetMethod("CaptureRestCheckpoint", flags);
            var checkpoint = (DefenseRunSaveData)capture.Invoke(runSystem, new object[] { wave.PhaseRemainingSeconds });
            runSystem.Stop();
            Assert.That(runSystem.TryRestore(checkpoint, catalog, out var restoreError), Is.True, restoreError);
            Assert.That(run.BasePosition, Is.EqualTo(newBasePosition));
            Assert.That(run.BaseBuildRemainingSeconds, Is.EqualTo(catalog.Rule.BaseBuildSeconds));

            runSystem.Tick(catalog.Rule.BaseBuildSeconds);
            Assert.That(run.BaseHealth, Is.EqualTo(run.BaseMaxHealth));
            Assert.That(targets.TryGetNearestTarget(newBasePosition, out nearest), Is.True);
            Assert.That(nearest.Kind, Is.EqualTo(DefenseTargetKind.Base));
            Assert.That(nearest.Position, Is.EqualTo(newBasePosition));
            Assert.That(runSystem.TryApplyBaseDamage(run.BaseMaxHealth), Is.True);
            Assert.That(run.BaseHealth, Is.Zero);
            Assert.That(run.Phase, Is.EqualTo(DefenseRunPhase.Playing));
            Assert.That(runSystem.TryEvacuate(), Is.False);

            wave.WaveIndex = catalog.Rule.TotalWaves;
            wave.Phase = DefenseWavePhase.Assault;
            wave.SpawnedCount = catalog.Waves.Single(entry => entry.WaveIndex == wave.WaveIndex).EnemyCount;
            runSystem.Tick(.25f);
            Assert.That(wave.WaveIndex, Is.EqualTo(6));
            Assert.That(wave.Phase, Is.EqualTo(DefenseWavePhase.Rest));
            Assert.That(wave.PhaseRemainingSeconds, Is.EqualTo(20f));
            Assert.That(DefenseWaveSystem.TryGetWave(catalog, 6, out var sixthWave), Is.True);
            Assert.That(sixthWave.EnemyCount, Is.EqualTo(35));
            Assert.That(sixthWave.SpawnIntervalSeconds, Is.EqualTo(1.5f));
            Assert.That(DefenseWaveSystem.TryGetWave(catalog, 12, out var cappedWave), Is.True);
            Assert.That(cappedWave.EnemyCount, Is.EqualTo(60));
            var endlessCheckpoint = (DefenseRunSaveData)capture.Invoke(runSystem, new object[] { wave.PhaseRemainingSeconds });
            runSystem.Stop();
            Assert.That(runSystem.TryRestore(endlessCheckpoint, catalog, out restoreError), Is.True, restoreError);
            Assert.That(wave.WaveIndex, Is.EqualTo(6));
            Assert.That(waves.Tick(20f, 0), Is.True);
            Assert.That(wave.Phase, Is.EqualTo(DefenseWavePhase.Assault));
            wave.SpawnedCount = 34;
            Assert.That(waves.TryConsumeSpawn(1.5f, out var enemyId), Is.True);
            Assert.That(enemyId, Is.EqualTo("shambler"));
            waves.ConfirmSpawn();
            Assert.That(waves.Tick(.25f, 1), Is.False);
            Assert.That(waves.Tick(.25f, 0), Is.True);
            Assert.That(wave.WaveIndex, Is.EqualTo(7));
            Assert.That(run.Phase, Is.EqualTo(DefenseRunPhase.Playing));

            supplies.Add(material, catalog.Rule.BaseBuildCost);
            Assert.That(runSystem.TryRebuildBaseAt(newBasePosition), Is.True);
            runSystem.Tick(catalog.Rule.BaseBuildSeconds);
            playerModel.Position = newBasePosition + Vector2.right * 10f;
            Assert.That(runSystem.TryEvacuate(), Is.False);
            playerModel.Position = newBasePosition;
            Assert.That(runSystem.CanEvacuate, Is.True);
            wave.Phase = DefenseWavePhase.Assault;
            Assert.That(runSystem.TryEvacuate(), Is.True);
            Assert.That(run.Phase, Is.EqualTo(DefenseRunPhase.Evacuated));
            Assert.That(runSystem.TryEvacuate(), Is.False);

            checkpoint.SaveVersion = 3;
            checkpoint.BasePosition = null;
            checkpoint.BaseBuildRemainingSeconds = 0f;
            checkpoint.BaseHealth = catalog.Rule.BaseMaxHealth;
            var oldPoint = catalog.BuildPoints[0];
            checkpoint.Facility.Facilities.Add(new DefenseFacilitySaveEntry
            {
                InstanceId = "legacy-turret", FacilityId = "turret", PointId = oldPoint.Id,
                Health = 150, MaxHealth = 150, Level = 1
            });
            runSystem.Stop();
            Assert.That(runSystem.TryRestore(checkpoint, catalog, out restoreError), Is.True, restoreError);
            Assert.That(run.BasePosition, Is.EqualTo(Vector2.zero));
            Assert.That(facilities.Facilities["legacy-turret"].Position, Is.EqualTo(new Vector2(0f, 4f)));

            // 医疗站完工后就地治疗，远离、满血及被摧毁时不消耗建材。
            var stationPosition = new Vector2(1f, -2f);
            supplies.Add(material, 40);
            Assert.That(facilitySystem.TryBuildAt(DefenseFacilitySystem.MedicalStationId, stationPosition), Is.True);
            var station = facilities.Facilities.Values.Single(item => item.FacilityId == DefenseFacilitySystem.MedicalStationId);
            playerModel.Health = 50;
            int beforeTreatment = supplies.Count(material);
            Assert.That(facilitySystem.TryTreatPlayer(station.InstanceId), Is.False);
            facilitySystem.TickWork(station.BuildRemainingSeconds);
            playerModel.Position = stationPosition + Vector2.right * 4f;
            Assert.That(facilitySystem.TryTreatPlayer(station.InstanceId), Is.False);
            Assert.That(supplies.Count(material), Is.EqualTo(beforeTreatment));
            playerModel.Position = stationPosition + Vector2.right * 2f;
            Assert.That(facilitySystem.TryTreatPlayer(station.InstanceId), Is.True);
            Assert.That(playerModel.Health, Is.EqualTo(75));
            Assert.That(supplies.Count(material), Is.EqualTo(beforeTreatment - 10));
            playerModel.Health = playerModel.MaximumHealth;
            Assert.That(facilitySystem.TryTreatPlayer(station.InstanceId), Is.False);
            Assert.That(facilitySystem.TryApplyDamage(station.InstanceId, station.Health), Is.True);
            playerModel.Health = 50;
            Assert.That(facilitySystem.TryTreatPlayer(station.InstanceId), Is.False);
            Assert.That(supplies.Count(material), Is.EqualTo(beforeTreatment - 10));

            playerModel.Health = 0;
            Assert.That(runSystem.TryEvacuate(), Is.False);
            runSystem.Tick(.25f);
            Assert.That(run.Phase, Is.EqualTo(DefenseRunPhase.Failed));
        }

        private sealed class FixedRandom:System.Random {public override double NextDouble()=>.85;}
        /// <summary>三类丧尸在本模式均为1秒冷却，不修改闯关瘦削原有的2秒配置。</summary>
        [TestCase("enemy.arcade.zombie.shambler")]
        [TestCase("enemy.arcade.zombie.gaunt")]
        [TestCase("enemy.arcade.zombie.bloated")]
        public void ApprovedModeCooldownIsOneSecond(string id)
        {
            Prepare();var e=new ArcadeEnemyRuntime{Id=11,ConfigId=id,Position=new Vector2(.7f,0),Damage=10};
            Assert.That(provider.TryGetEnemy(id,out var shared,out var error),Is.True,error);
            Assert.That(shared.AttackCooldownSeconds,Is.EqualTo(id=="enemy.arcade.zombie.gaunt"?2f:1f),"闯关原值保持");
            Call("TickMeleeEnemy",e,.01f);Call("TickMeleeEnemy",e,.5f);
            Assert.That(e.AttackCooldown,Is.EqualTo(1f));
        }
        [Test] public void HeavySpawnUsesHighHealthSlowSpeedAndLargeBody()
        {
            Prepare();Set("enemyRandom",new FixedRandom());model.State.Advance(240,false);Call("Spawn");
            var e=Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Values.Single();
            Assert.That(e.ConfigId,Is.EqualTo("enemy.arcade.zombie.bloated"));
            Assert.That(e.Damage,Is.EqualTo(15));Assert.That(e.MaxHealth,Is.EqualTo(300));Assert.That(e.Speed,Is.EqualTo(1.98f).Within(.001));
            Assert.That(Call("EnemyRadius",e),Is.EqualTo(Get<ArcadeConfigCatalogDefinition>("catalog").Rule.EnemyContactRadius*1.5f));
        }
        [Test] public void RealFrameProjectsHeavyScaleAndChecksFullSpawnBody()
        {
            Prepare();var app=new AppStateModel();app.CurrentState.Value=AppState.Playing;
            ((IBelongToArchitecture)system).GetArchitecture().RegisterModel(app);
            var catalog=Get<ArcadeConfigCatalogDefinition>("catalog");Set("weapon",catalog.Weapons.Single(x=>x.Id==config.WeaponId));
            Set("navigation",new SurvivorNavigation(40,40,catalog.Rule.EnemyContactRadius,Array.Empty<ArcadeObstacleDefinition>()));
            weaponSystem.BeginRun(config.WeaponSlots);model.State.Advance(240,false);Set("enemyRandom",new FixedRandom());
            var port=new View{Visible=false};Set("view",port);Call("TickFrame",.01f);
            Assert.That(port.Scale,Is.EqualTo(new Vector3(1.5f,1.2f,1.4f)),"正式帧必须投影采用体型");
            Assert.That(port.GroundStarted,Is.True,"正式帧必须提交爬出状态");
            Assert.That(Call("EnemyRadius",Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Values.Single()),Is.EqualTo(catalog.Rule.EnemyContactRadius*1.5f));
        }
        [Test] public void ProjectileHitsEnlargedBodyBeyondOrdinaryRadius()
        {
            Prepare();float radius=Get<ArcadeConfigCatalogDefinition>("catalog").Rule.EnemyContactRadius;
            var enemy=new ArcadeEnemyRuntime{Id=100,ConfigId="enemy.arcade.zombie.bloated",Position=new Vector2(1,0),Health=100,MaxHealth=100};
            Get<Dictionary<int,ArcadeEnemyRuntime>>("enemies").Add(enemy.Id,enemy);
            Get<Dictionary<int,ArcadeProjectileRuntime>>("bullets").Add(101,new ArcadeProjectileRuntime{Id=101,Position=new Vector2(0,radius*1.2f),Velocity=new Vector2(40,0),Damage=10,RemainingSeconds=1});
            Call("AdvanceBullets",.05f);Assert.That(enemy.Health,Is.EqualTo(90));
        }
        [Test] public void LargeBodyCannotUseNarrowGapThatSmallBodyCanTraverse()
        {
            Prepare();var obstacles=new[]{new ArcadeObstacleDefinition(0,2.5f,1.5f,1.5f,true),new ArcadeObstacleDefinition(0,-2.5f,1.5f,1.5f,true)};
            float radius=Get<ArcadeConfigCatalogDefinition>("catalog").Rule.EnemyContactRadius;
            var small=new SurvivorNavigation(8,4,radius*.9f,obstacles);var large=new SurvivorNavigation(8,4,radius*1.5f,obstacles);
            var target=new Vector2(5,0);small.SetTarget(target);large.SetTarget(target);var a=new Vector2(-5,0);var b=a;
            for(int i=0;i<200;i++){a=small.Move(a,target,.1f);b=large.Move(b,target,.1f);}
            Assert.That(a.x,Is.GreaterThan(4));Assert.That(b.x,Is.LessThan(-1.5f));
        }
        private sealed class View:ISurvivorTestCombatViewPort
        {
            public bool Hidden=true,Visible=true,HasBounds;
            public bool TryGetSurvivorViewBounds(out Rect bounds){bounds=new Rect(-20f,-20f,40f,40f);return HasBounds;}
            public bool TryWakeSurvivorEnemy(int id,string configId,Vector2 position,int health,int maximum,int sequence,out string error){error=null;return true;}
            public float SpawnRadius;public Vector3 Scale;
            public Vector2? Facing;
            public Vector2 MeleeFacing;
            public void SetEnemyMelee(int id,float duration,float remaining,float recovery,Vector2 direction){MeleeFacing=direction;}
            public bool GroundStarted;
            public void SetEnemyGroundEntry(int id,SurvivorGroundEntryState state){GroundStarted=state.Started;}
            public bool IsArenaSpawnHidden(Vector2 p,float r){SpawnRadius=r;return Hidden;}
            public void SetEnemyScale(int id,Vector3 scale){Scale=scale;}
            public bool IsArenaTargetVisible(Vector2 p)=>Visible;
            public bool IsActive=>true;
            public bool IsRoundLayoutReady=>true;
            public void Begin(int n,float w,float h,IReadOnlyList<ArcadeObstacleDefinition> o){}
            public void End(){}
            public bool TryScreenToArena(Vector2 s,out Vector2 p){p=default;return false;}
            public void SetPlayer(Vector2 p,Vector2 f,bool v,bool i){}
            public void SetPlayerHealth(int c,int m){}
            public void SetEnemy(int id,string c,Vector2 p,int hp,int max,bool t=false,int seq=0,bool bar=false,Vector2? facing=null){Facing=facing;}
            public void RemoveEnemy(int id,bool death=false){}
            public void SetProjectile(int id,bool h,Vector2 p,Vector2 d){}
            public void RemoveProjectile(int id){}
            public void SetDrop(int id,ArcadeDropDefinition d,Vector2 p){}
            public void RemoveDrop(int id){}


            public void TickPlayerFeedback(float d){}
        }
    }
}
