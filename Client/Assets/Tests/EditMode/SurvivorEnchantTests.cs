using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using FirepowerLoop.Arcade;
using Luban;
using NUnit.Framework;
using QFramework;
using UnityEngine;
namespace Game.Tests
{
    /// <summary>真实配置与真实幸存者战斗规则；替换显示端，不运行场景或访问正式存档。</summary>
    public sealed class SurvivorEnchantTests
    {
        private Game architecture;
        private SurvivorSystem system;
        private SurvivorEnemySystem enemySystem;
        private SurvivorEnemyEntrySystem entrySystem;
        private SurvivorEnemyAuraSystem auraSystem;
        private SurvivorEnemyAbilitySystem abilitySystem;
        private SurvivorModel model;
        private SurvivorConfiguration config;
        private ArcadeConfigCatalogDefinition catalog;
        private IRuntimeConfigProvider provider;
        private PlayerInputCtrl input;
        private readonly BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        private void Set(string n,object v)=>SurvivorTestRuntimeAccess.Set(system,n,v);
        private T Get<T>(string n)=>SurvivorTestRuntimeAccess.Get<T>(system,n);
        private object Call(string n,params object[] v)=>SurvivorTestRuntimeAccess.Call(system,n,v);
        [SetUp] public void Setup()
        {
            architecture=new Game();model=new SurvivorModel();architecture.RegisterModel(model);
            SurvivorTestRuntimeAccess.EnsureCombatArchitecture(architecture);
            provider=new LubanRuntimeConfigProvider(()=>new Tables(n=>new ByteBuf(File.ReadAllBytes(Path.Combine(Application.dataPath,"Game/Config",n+".bytes")))));
            architecture.RegisterUtility<IRuntimeConfigProvider>(provider);
            entrySystem=architecture.GetSystem<SurvivorEnemyEntrySystem>();
            auraSystem=architecture.GetSystem<SurvivorEnemyAuraSystem>();
            abilitySystem=architecture.GetSystem<SurvivorEnemyAbilitySystem>();
            enemySystem=architecture.GetSystem<SurvivorEnemySystem>();
            Assert.That(provider.TryGetSurvivor(out config,out var error),Is.True,error);
            Assert.That(provider.TryGetArcadeCatalog(out catalog,out error),Is.True,error);
            system=new SurvivorSystem();((ICanSetArchitecture)system).SetArchitecture(architecture);input=new PlayerInputCtrl();
            Set("input",input);Set("view",new View());Set("config",config);Set("catalog",catalog);
            Set("layout",config.Layout);Set("obstacles",Array.Empty<ArcadeObstacleDefinition>());
            model.State=new SurvivorRunState(10,5);model.Active=true;model.Health=model.MaximumHealth=100;
        }
        [TearDown] public void Cleanup(){auraSystem.Stop();enemySystem.Stop();input.Dispose();}
        private void Prepare()
        {
            abilitySystem.Configure(config,catalog,Array.Empty<ArcadeObstacleDefinition>(),new View());
            Assert.That(enemySystem.Configure(config,catalog,config.Layout,Array.Empty<ArcadeObstacleDefinition>(),new View(),
                (damage,source)=>{},(id,position)=>0,error=>{},out var error),Is.True,error);
            auraSystem.Configure(config);
        }
        private ArcadeEnemyRuntime Add(int id,string kind="shambler",float x=0,int hp=100,float speed=2)
        { var e=new ArcadeEnemyRuntime{Id=id,ConfigId="enemy.arcade.zombie."+kind,Health=hp,MaxHealth=hp,Speed=speed,Position=new Vector2(x,0)};architecture.GetModel<SurvivorEnemyModel>().enemies.Add(id,e);enemySystem.TrackStatusTarget(e);return e; }
        private void Tick(float dt)=>auraSystem.Tick(dt);
        private void SetGround(ArcadeEnemyRuntime enemy,SurvivorGroundEntryState state)=>entrySystem.Track(enemy.Id,state);
        [Test] public void FirstPulseWaitsFourSecondsAndExcludesSelf()
        {Prepare();var source=Add(1,"enchant.health");var target=Add(2);Tick(3.99f);Assert.That(target.MaxHealth,Is.EqualTo(100));Tick(.02f);Assert.That(target.MaxHealth,Is.EqualTo(120));Assert.That(source.MaxHealth,Is.EqualTo(100));}
        [Test] public void InjuredHealthAddsOnlyIncrementAndNeverHealsAtCap()
        {Prepare();Add(1,"enchant.health");var e=Add(2);e.Health=10;for(int i=0;i<5;i++)Tick(4);Assert.That(e.MaxHealth,Is.EqualTo(200));Assert.That(e.Health,Is.EqualTo(110));e.Health=1;Tick(4);Assert.That(e.Health,Is.EqualTo(1));}
        [Test] public void AllThreeKindsCoexistAndSpeedIsLinear()
        {Prepare();Add(1,"enchant.health");Add(2,"enchant.speed");Add(3,"enchant.shield");var e=Add(4);for(int i=0;i<6;i++)Tick(4);Assert.That(e.MaxHealth,Is.EqualTo(200));Assert.That(e.Speed,Is.EqualTo(3).Within(.001));enemySystem.ApplyDamage(e.Id,1000);Assert.That(e.Health,Is.EqualTo(200));}
        [Test] public void MultipleSourcesCapInSameFrame()
        {Prepare();for(int i=1;i<=8;i++)Add(i,"enchant.health");var e=Add(20);Tick(4);Assert.That(e.MaxHealth,Is.EqualTo(200));}
        [Test] public void RadiusBoundaryGroundEntryAndOtherSupporters()
        {Prepare();Add(1,"enchant.health");var edge=Add(2,"enchant.speed",6);var outside=Add(3,x:6.01f);var ground=Add(4);SetGround(ground,new SurvivorGroundEntryState{Started=true,ForwardZ=1});Tick(4);Assert.That(edge.MaxHealth,Is.EqualTo(120));Assert.That(outside.MaxHealth,Is.EqualTo(100));Assert.That(ground.MaxHealth,Is.EqualTo(100));}
        [Test] public void DeadSourceStopsAndGrantedEffectSurvivesDistance()
        {Prepare();var source=Add(1,"enchant.health");var e=Add(2);Tick(4);source.Health=0;e.Position=Vector2.one*50;Tick(20);Assert.That(e.MaxHealth,Is.EqualTo(120));}
        [Test] public void EnchantedShieldRefillsWithoutRestoringBrokenNativeShield()
        {Prepare();Add(1,"enchant.shield");var e=Add(2,"shield",hp:200);Tick(4);enemySystem.ApplyDamage(e.Id,int.MaxValue);Assert.That(e.Health,Is.EqualTo(200));enemySystem.ApplyDamage(e.Id,int.MaxValue);Assert.That(e.Health,Is.EqualTo(200));Tick(4);enemySystem.ApplyDamage(e.Id,999);Assert.That(e.Health,Is.EqualTo(200));enemySystem.ApplyDamage(e.Id,10);Assert.That(e.Health,Is.EqualTo(190));}
        [Test] public void PauseFreezesPulseAndStopClearsForReusedIdentity()
        {Prepare();var app=new AppStateModel();app.CurrentState.Value=AppState.Playing;((IBelongToArchitecture)system).GetArchitecture().RegisterModel(app);Add(1,"enchant.health");var e=Add(2);Tick(3);model.Paused=true;Call("TickFrame",10f);Assert.That(e.MaxHealth,Is.EqualTo(100));Tick(1);Assert.That(e.MaxHealth,Is.EqualTo(120));system.Stop();Prepare();Add(1,"enchant.health");e=Add(2);Tick(3);Assert.That(e.MaxHealth,Is.EqualTo(100));Tick(1);Assert.That(e.MaxHealth,Is.EqualTo(120));}
        [Test] public void DeadTargetStateIsRemovedAndDoesNotLeakToReusedIdentity()
        {Prepare();Add(1,"enchant.health");var e=Add(2);Tick(4);enemySystem.ApplyDamage(e.Id,10000);e=Add(2);Tick(4);Assert.That(e.MaxHealth,Is.EqualTo(120));}
        [Test] public void ExtremeHealthSaturatesWithoutOverflow()
        {Prepare();Add(1,"enchant.health");var e=Add(2,hp:int.MaxValue-10);Tick(4);Assert.That(e.MaxHealth,Is.EqualTo(int.MaxValue));Assert.That(e.Health,Is.EqualTo(int.MaxValue));}
        [Test] public void SpeedKeepsFrostTimeReduction()
        {Prepare();Add(1,"enchant.speed");var e=Add(2);Tick(4);var application=config.FindEffectApplication("Upgrade","survivor.rifle.frost","DirectHit");enemySystem.ApplyEffectPayload(e.Id,new SurvivorStatusEffectPayload(application.Effect.Id,3f,.5f));Assert.That(architecture.GetSystem<SurvivorStatusEffectSystem>().MovementSeconds(e.Id,1f,0),Is.LessThan(1));Assert.That(e.Speed,Is.EqualTo(2.2f).Within(.001));}
        [Test] public void EnchantedShieldCapsAndCanBeRefilledRepeatedly()
        {Prepare();Add(1,"enchant.shield");var e=Add(2);for(int i=0;i<6;i++)Tick(4);Assert.That(enemySystem.TryGetEnchantSnapshot(e.Id,out var snapshot),Is.True);Assert.That(snapshot.ShieldRemaining,Is.EqualTo(100));for(int i=0;i<9;i++){enemySystem.ApplyDamage(e.Id,200);Tick(4);Assert.That(enemySystem.TryGetEnchantSnapshot(e.Id,out snapshot),Is.True);Assert.That(snapshot.ShieldRemaining,Is.EqualTo(20));}Assert.That(e.Health,Is.EqualTo(100));}
        [Test] public void GroundSourceDoesNotAccumulatePulseTime()
        {Prepare();var source=Add(1,"enchant.health");SetGround(source,new SurvivorGroundEntryState{Started=true,ForwardZ=1});var e=Add(2);Tick(10);entrySystem.Remove(source.Id);Tick(3);Assert.That(e.MaxHealth,Is.EqualTo(100));Tick(1);Assert.That(e.MaxHealth,Is.EqualTo(120));}
        [Test] public void BirthHealthForGoldRemainsUnchanged()
        {Prepare();Add(1,"enchant.health");var e=Add(2);Tick(20);Assert.That(enemySystem.EnchantBirthHealth(e),Is.EqualTo(100));Assert.That(e.MaxHealth,Is.EqualTo(200));}
        [TestCase(float.NaN)] [TestCase(float.PositiveInfinity)] [TestCase(-1f)] [TestCase(0f)]
        public void BadPulseConfigurationIsRejected(float interval)
        {Assert.Throws<ArgumentException>(()=>new SurvivorEnemyDefinition("a","b",0,120,new[]{100},1,1,1,Vector3.one,1,specialKind:"StatusAura",enchantInterval:interval,enchantRadius:6));}
        private sealed class View:ISurvivorCombatViewPort
        {
            public bool Hidden=true,Visible=true;
            public bool ShieldIntact;
            public void SetSurvivorEnemyShield(int id,bool intact){ShieldIntact=intact;}
            public float SpawnRadius;public Vector3 Scale;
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
            public void SetEnemy(int id,string c,Vector2 p,int hp,int max,bool t=false,int seq=0,bool bar=false){}
            public void RemoveEnemy(int id,bool death=false){}
            public void SetProjectile(int id,bool h,Vector2 p,Vector2 d){}
            public void RemoveProjectile(int id){}
            public void SetDrop(int id,ArcadeDropDefinition d,Vector2 p){}
            public void RemoveDrop(int id){}


            public void TickPlayerFeedback(float d){}
        }
    }
}

