using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FirepowerLoop.Arcade;
using Luban;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>状态效果系统独立持有计时与堆叠，只通过伤害端口回到战斗死亡结算。</summary>
    public sealed class SurvivorStatusEffectSystemTests
    {
        private SurvivorStatusEffectSystem status;
        private SurvivorEnemyAuraSystem aura;
        private SurvivorConfiguration config;
        private DamageSink sink;

        private void AddDefinition(SurvivorStatusEffectDefinition definition)
        {
            var field=typeof(SurvivorStatusEffectSystem).GetField("definitions",BindingFlags.Instance|BindingFlags.NonPublic);
            ((Dictionary<string,SurvivorStatusEffectDefinition>)field.GetValue(status)).Add(definition.Id,definition);
        }

        [SetUp] public void Setup()
        {
            var architecture=new Game();
            architecture.RegisterModel(new SurvivorEnemyAuraModel());
            status=new SurvivorStatusEffectSystem();architecture.RegisterSystem(status);
            aura=new SurvivorEnemyAuraSystem();architecture.RegisterSystem(aura);
            var tables=new Tables(name=>new ByteBuf(File.ReadAllBytes(Path.Combine(Application.dataPath,"Game/Config",name+".bytes"))));
            config=SurvivorConfiguration.FromTables(tables);
            status.Configure(config);sink=new DamageSink{Status=status};
        }
        [TearDown] public void Cleanup(){status.EndRun();aura.Stop();}

        [Test] public void ConfigBindsWeaponAndAuraSourcesToReusableEffects()
        {
            var fire=config.FindEffectApplication("Upgrade","survivor.rifle.fire","DirectHit");
            var frost=config.FindEffectApplication("Upgrade","survivor.rifle.frost","DirectHit");
            var health=config.FindEffectApplication("EnemyAura","enchant.health","AuraPulse");
            Assert.That(fire.Effect.Operation,Is.EqualTo("DamageOverTime"));
            Assert.That(frost.Effect.Operation,Is.EqualTo("MovementSlow"));
            Assert.That(health.Effect.Operation,Is.EqualTo("MaxHealthPerStack"));
            Assert.That(config.FindEffectApplication("EnemyAura","enchant.shield","AuraPulse").Effect.ValueCap,Is.EqualTo(100));
        }

        [Test] public void EffectApplicationRejectsMissingEffectAndInvalidTrigger()
        {
            Assert.Throws<ArgumentException>(()=>new SurvivorEffectApplicationDefinition(
                "missing","Upgrade","survivor.rifle.fire","DirectHit",null,3,3,0,.2f,.1f,"DamageFraction","Fire","Fire","F07538",
                "title","detail","stat","trigger","note","route"));
            var burn=config.StatusEffects[0];
            Assert.Throws<ArgumentException>(()=>new SurvivorEffectApplicationDefinition(
                "bad_trigger","Upgrade","survivor.rifle.fire","OnReload",burn,3,3,0,.2f,.1f,"DamageFraction","Fire","Fire","F07538",
                "title","detail","stat","trigger","note","route"));
            Assert.Throws<ArgumentException>(()=>new SurvivorEffectApplicationDefinition(
                "bad_aura_fraction","EnemyAura","enchant.health","AuraPulse",burn,1,3,0,.2f,0,"DamageFraction","Fire","","",
                "","","","","",""));
            Assert.Throws<ArgumentException>(()=>new SurvivorStatusEffectDefinition("unknown","Freeze","RefreshStrongest",1,1,"Refresh"));
        }

        [Test] public void BurnRefreshKeepsStrongestValueAndFractionalDamage()
        {
            var fire=config.FindEffectApplication("Upgrade","survivor.rifle.fire","DirectHit");
            status.TrackTarget(7,100,2);
            Assert.That(status.Apply(7,new SurvivorStatusEffectPayload(fire.Effect.Id,3,1.5f),100,2),Is.True);
            status.Tick(.5f,sink);
            Assert.That(sink.TotalDamage,Is.Zero);
            Assert.That(status.Apply(7,new SurvivorStatusEffectPayload(fire.Effect.Id,3,1f),100,2),Is.True);
            status.Tick(.2f,sink);
            Assert.That(sink.TotalDamage,Is.EqualTo(1));
            Assert.That(status.TryGetSnapshot(7,out var snapshot),Is.True);
            Assert.That(snapshot.BurnDamagePerSecond,Is.EqualTo(1.5).Within(.00001));
            Assert.That(snapshot.BurnFraction,Is.EqualTo(.05).Within(.00001));
            Assert.That(snapshot.BurnRemaining,Is.EqualTo(2.8f).Within(.00001));
        }

        [Test] public void FrostExpiresDuringMovementAndCombinesWithAreaSlowByMaximum()
        {
            var frost=config.FindEffectApplication("Upgrade","survivor.rifle.frost","DirectHit");
            status.TrackTarget(8,100,2);
            status.Apply(8,new SurvivorStatusEffectPayload(frost.Effect.Id,2,.4f),100,2);
            float first=status.MovementSeconds(8,1.5f,.2f);
            float second=status.MovementSeconds(8,1f,.2f);
            Assert.That(first,Is.EqualTo(.9f).Within(.00001));
            Assert.That(second,Is.EqualTo(.7f).Within(.00001));
            Assert.That(status.TryGetSnapshot(8,out var snapshot),Is.True);
            Assert.That(snapshot.FrostRemaining,Is.Zero);
        }

        [Test] public void HealthSpeedAndShieldApplyTheirConfiguredCaps()
        {
            var health=config.FindEffectApplication("EnemyAura","enchant.health","AuraPulse");
            var speed=config.FindEffectApplication("EnemyAura","enchant.speed","AuraPulse");
            var shield=config.FindEffectApplication("EnemyAura","enchant.shield","AuraPulse");
            status.TrackTarget(9,100,2);
            for(int i=0;i<7;i++)status.Apply(9,new SurvivorStatusEffectPayload(health.Effect.Id,0,.2f),100,2);
            for(int i=0;i<7;i++)status.Apply(9,new SurvivorStatusEffectPayload(speed.Effect.Id,0,.1f),100,2);
            status.Apply(9,new SurvivorStatusEffectPayload(shield.Effect.Id,0,20,9),100,2);
            Assert.That(status.TryGetSnapshot(9,out var snapshot),Is.True);
            Assert.That(snapshot.MaxHealth,Is.EqualTo(200));
            Assert.That(snapshot.Speed,Is.EqualTo(3).Within(.00001));
            Assert.That(snapshot.ShieldRemaining,Is.EqualTo(100));
            Assert.That(status.TryAbsorbShield(9,200,out snapshot),Is.True);
            Assert.That(snapshot.ShieldRemaining,Is.Zero);
            Assert.That(status.TryAbsorbShield(9,1,out _),Is.False);
        }

        [Test] public void DistinctMovementEffectsUseStrongestSlowUntilEachExpires()
        {
            var frost=config.FindEffectApplication("Upgrade","survivor.rifle.frost","DirectHit");
            var secondSlow=new SurvivorStatusEffectDefinition("secondary_slow","MovementSlow","RefreshStrongest",1,1,"Refresh");AddDefinition(secondSlow);
            status.TrackTarget(14,100,2);
            Assert.That(status.Apply(14,new SurvivorStatusEffectPayload(frost.Effect.Id,1,.5f),100,2),Is.True);
            Assert.That(status.Apply(14,new SurvivorStatusEffectPayload(secondSlow.Id,2,.25f),100,2),Is.True);
            Assert.That(status.MovementSeconds(14,1.5f,.1f),Is.EqualTo(.875f).Within(.00001));
        }

        [Test] public void SnapshotsAggregateDistinctEffectsOfEachOperation()
        {
            var burn=config.StatusEffects.Single(x=>x.Operation=="DamageOverTime");
            var health=config.StatusEffects.Single(x=>x.Operation=="MaxHealthPerStack");
            var speed=config.StatusEffects.Single(x=>x.Operation=="MoveSpeedPerStack");
            var shield=config.StatusEffects.Single(x=>x.Operation=="ShieldPool");
            var poison=new SurvivorStatusEffectDefinition("poison","DamageOverTime","RefreshStrongest",1,0,"Refresh");
            var moreHealth=new SurvivorStatusEffectDefinition("more_health","MaxHealthPerStack","CappedStacks",3,0,"Permanent");
            var moreSpeed=new SurvivorStatusEffectDefinition("more_speed","MoveSpeedPerStack","CappedStacks",3,0,"Permanent");
            var moreShield=new SurvivorStatusEffectDefinition("more_shield","ShieldPool","CappedPool",1,50,"Permanent");
            AddDefinition(poison);AddDefinition(moreHealth);AddDefinition(moreSpeed);AddDefinition(moreShield);status.TrackTarget(15,100,2);
            Assert.That(status.Apply(15,new SurvivorStatusEffectPayload(burn.Id,2,2),100,2),Is.True);
            Assert.That(status.Apply(15,new SurvivorStatusEffectPayload(poison.Id,1,3),100,2),Is.True);
            Assert.That(status.Apply(15,new SurvivorStatusEffectPayload(health.Id,0,.2f),100,2),Is.True);
            Assert.That(status.Apply(15,new SurvivorStatusEffectPayload(moreHealth.Id,0,.1f,2),100,2),Is.True);
            Assert.That(status.Apply(15,new SurvivorStatusEffectPayload(speed.Id,0,.1f),100,2),Is.True);
            Assert.That(status.Apply(15,new SurvivorStatusEffectPayload(moreSpeed.Id,0,.05f,2),100,2),Is.True);
            Assert.That(status.Apply(15,new SurvivorStatusEffectPayload(shield.Id,0,20),100,2),Is.True);
            Assert.That(status.Apply(15,new SurvivorStatusEffectPayload(moreShield.Id,0,40),100,2),Is.True);
            Assert.That(status.TryGetSnapshot(15,out var beforeTick),Is.True);Assert.That(beforeTick.BurnDamagePerSecond,Is.EqualTo(5));
            status.Tick(1,sink);Assert.That(sink.TotalDamage,Is.EqualTo(5));
            Assert.That(status.TryGetSnapshot(15,out var snapshot),Is.True);
            Assert.That(snapshot.BurnDamagePerSecond,Is.EqualTo(2));Assert.That(snapshot.BurnRemaining,Is.EqualTo(1));
            Assert.That(snapshot.HealthStacks,Is.EqualTo(3));Assert.That(snapshot.MaxHealth,Is.EqualTo(140));
            Assert.That(snapshot.SpeedStacks,Is.EqualTo(3));Assert.That(snapshot.Speed,Is.EqualTo(2.4f).Within(.00001));
            Assert.That(snapshot.ShieldRemaining,Is.EqualTo(55));
            Assert.That(status.TryAbsorbShield(15,30,out snapshot),Is.True);Assert.That(snapshot.ShieldRemaining,Is.EqualTo(25));
        }

        [Test] public void AuraClockAndTargetResetDoNotLeakAcrossReusedIds()
        {
            status.TrackTarget(10,100,2);
            Assert.That(aura.AdvancePulse(10,3.9f,4),Is.Zero);
            Assert.That(aura.AdvancePulse(10,.2f,4),Is.EqualTo(1));
            Assert.That(aura.AdvancePulse(10,8.1f,4),Is.EqualTo(2));
            var fire=config.FindEffectApplication("Upgrade","survivor.rifle.fire","DirectHit");
            status.Apply(10,new SurvivorStatusEffectPayload(fire.Effect.Id,3,1),100,2);
            status.RemoveTarget(10);status.TrackTarget(10,100,2);aura.RemoveSource(10);
            Assert.That(status.TryGetSnapshot(10,out var snapshot),Is.True);
            Assert.That(snapshot.BurnRemaining,Is.Zero);
            status.BeginRun();aura.Stop();Assert.That(status.TryGetSnapshot(10,out _),Is.False);
        }

        private sealed class DamageSink:ISurvivorStatusEffectDamageSink
        {
            public int TotalDamage;
            public SurvivorStatusEffectSystem Status;
            public void ApplyStatusEffectDamage(int targetId,int damage){TotalDamage+=damage;Status?.TryAbsorbShield(targetId,damage,out _);}
        }
    }
}
