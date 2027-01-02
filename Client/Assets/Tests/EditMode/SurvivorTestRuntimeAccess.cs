using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FirepowerLoop.Arcade;
using Game;
using QFramework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>测试替身组合所有窄表现端口，便于各领域夹具共用同一行为替身。</summary>
    internal interface ISurvivorTestCombatViewPort : ISurvivorCombatViewPort,
        ISurvivorArenaPresentationPort,ISurvivorPlayerPresentationPort,ISurvivorEnemyPresentationPort,
        ISurvivorProjectilePresentationPort,ISurvivorThrowablePresentationPort,
        ISurvivorSupportWeaponPresentationPort,ISurvivorPickupFeedbackPresentationPort { }

    /// <summary>旧测试夹具通过反射访问的战斗成员统一解析到当前所属系统或模型。</summary>
    internal static class SurvivorTestRuntimeAccess
    {
        private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;

        /// <summary>为独立夹具注册完整战斗依赖，避免测试继续依赖系统内的聚合运行时。</summary>
        public static void EnsureCombatArchitecture(Game architecture)
        {
            EnsureModel(architecture,()=>new SurvivorModel());
            EnsureModel(architecture,()=>new SurvivorPlayerModel());
            EnsureModel(architecture,()=>new SurvivorRecoveryModel());
            EnsureModel(architecture,()=>new SurvivorWeaponModel());
            EnsureModel(architecture,()=>new SurvivorMagazineModel());
            EnsureModel(architecture,()=>new SurvivorWeaponUpgradeModel());
            EnsureModel(architecture,()=>new SurvivorWeaponModifierModel());
            EnsureModel(architecture,()=>new SurvivorEnemyModel());
            EnsureModel(architecture,()=>new SurvivorEnemyEntryModel());
            EnsureModel(architecture,()=>new SurvivorEnemyAuraModel());
            EnsureModel(architecture,()=>new SurvivorEnemyAbilityModel());
            EnsureModel(architecture,()=>new SurvivorHordeModel());
            EnsureModel(architecture,()=>new SurvivorPickupModel());
            EnsureModel(architecture,()=>new SurvivorStatusEffectModel());
            EnsureModel(architecture,()=>new SurvivorThrowableModel());
            EnsureModel(architecture,()=>new SurvivorDroneModel());
            EnsureModel(architecture,()=>new SurvivorSupportWeaponModel());
            EnsureModel(architecture,()=>new SurvivorUpgradeModel());
            EnsureModel(architecture,()=>new SurvivorDraftModel());

            EnsureSystem(architecture,()=>new SurvivorStatusEffectSystem());
            EnsureSystem(architecture,()=>new SurvivorPlayerSystem());
            EnsureSystem(architecture,()=>new SurvivorEnemyEntrySystem());
            EnsureSystem(architecture,()=>new SurvivorEnemyAuraSystem());
            EnsureSystem(architecture,()=>new SurvivorEnemyAbilitySystem());
            EnsureSystem(architecture,()=>new SurvivorHordeSystem());
            EnsureSystem(architecture,()=>new SurvivorEnemySystem());
            EnsureSystem(architecture,()=>new SurvivorMagazineSystem());
            EnsureSystem(architecture,()=>new SurvivorWeaponUpgradeSystem());
            EnsureSystem(architecture,()=>new SurvivorWeaponModifierSystem());
            EnsureSystem(architecture,()=>new SurvivorWeaponSystem());
            EnsureSystem(architecture,()=>new SurvivorAutoAttackSystem());
            EnsureSystem(architecture,()=>new SurvivorManualAttackSystem());
            EnsureSystem(architecture,()=>new SurvivorPickupSystem());
            EnsureSystem(architecture,()=>new SurvivorThrowableSystem());
            EnsureSystem(architecture,()=>new SurvivorDroneSystem());
            EnsureSystem(architecture,()=>new SurvivorSupportWeaponSystem());
            EnsureSystem(architecture,()=>new SurvivorUpgradeSystem());
            EnsureSystem(architecture,()=>new SurvivorRecoverySystem());
            EnsureSystem(architecture,()=>new SurvivorDraftSystem());
        }

        public static void ConfigureEnemyFeatures(Game architecture,SurvivorConfiguration config,
            ArcadeConfigCatalogDefinition catalog,ISurvivorTestCombatViewPort view,ArcadeObstacleDefinition[] obstacles,
            SurvivorModel model)
        {
            var upgrades=architecture.GetSystem<SurvivorUpgradeSystem>();upgrades.Configure(config);upgrades.BeginRun();
            var player=architecture.GetSystem<SurvivorPlayerSystem>();
            player.Configure(config,catalog,config.Layout,obstacles,view);
            player.BeginRun(new Vector2(config.Layout.SpawnX,config.Layout.SpawnY),config.PlayerMaxHealth);
            var recovery=architecture.GetSystem<SurvivorRecoverySystem>();recovery.Configure(config);recovery.BeginRun();
            var status=architecture.GetSystem<SurvivorStatusEffectSystem>();status.Configure(config);
            architecture.GetSystem<SurvivorEnemyAbilitySystem>().Configure(config,catalog,obstacles,view);
            architecture.GetSystem<SurvivorEnemyAuraSystem>().Configure(config);
            architecture.GetSystem<SurvivorHordeSystem>().Configure(config);
            var enemies=architecture.GetSystem<SurvivorEnemySystem>();
            if(!enemies.Configure(config,catalog,config.Layout,obstacles,view,view,(_,__)=>0,_=>{ },out var error))
                throw new InvalidOperationException(error);
            enemies.BeginRun();
            architecture.GetSystem<SurvivorEnemyAbilitySystem>().BeginRun();
            architecture.GetSystem<SurvivorHordeSystem>().BeginRun();
        }

        public static void ConfigureWeaponFeatures(Game architecture,SurvivorConfiguration config,
            ArcadeConfigCatalogDefinition catalog,ISurvivorTestCombatViewPort view,ArcadeObstacleDefinition[] obstacles)
        {
            var support=catalog.SupportVisuals.Single(x=>x.ProductId=="arcade.support.drone");
            var droneVisual=new ArcadePowerupDefinition("survivor.drone",global::ArcadePowerupBehavior.Drone,
                support.ActiveVisualPrefabAddress,false,new UnityEngine.Vector3(0,1.6f,0),0,0,0,0,0,0);
            var upgrades=architecture.GetSystem<SurvivorWeaponUpgradeSystem>();upgrades.Configure(config);upgrades.BeginRun();
            var magazine=architecture.GetSystem<SurvivorMagazineSystem>();magazine.Configure(config);magazine.BeginRun();
            var modifiers=architecture.GetSystem<SurvivorWeaponModifierSystem>();modifiers.Configure(config,obstacles,view);modifiers.BeginRun();
            var weapon=architecture.GetSystem<SurvivorWeaponSystem>();
            weapon.Configure(config,catalog,catalog.Weapons.Single(x=>x.Id==config.WeaponId),droneVisual,obstacles,view,view,view);
            weapon.BeginRun(config.WeaponSlots);
            var throwable=architecture.GetSystem<SurvivorThrowableSystem>();throwable.Configure(config,obstacles,view,view);throwable.BeginRun();
            var drone=architecture.GetSystem<SurvivorDroneSystem>();drone.Configure(config,catalog,droneVisual,obstacles,view,view);drone.BeginRun(UnityEngine.Vector2.zero,UnityEngine.Vector2.up);
            var supportWeapons=architecture.GetSystem<SurvivorSupportWeaponSystem>();supportWeapons.Configure(config,obstacles,view,view,view);supportWeapons.BeginRun();
            architecture.GetSystem<SurvivorPickupSystem>().Configure(config,catalog);
            architecture.GetSystem<SurvivorUpgradeSystem>().Configure(config);architecture.GetSystem<SurvivorUpgradeSystem>().BeginRun();
            architecture.GetSystem<SurvivorDraftSystem>().Configure(config);
        }

        private static void EnsureModel<T>(Game architecture,Func<T> create) where T:class,IModel
        {if(TryGet(()=>architecture.GetModel<T>())==null)architecture.RegisterModel(create());}

        private static void EnsureSystem<T>(Game architecture,Func<T> create) where T:class,ISystem
        {if(TryGet(()=>architecture.GetSystem<T>())==null)architecture.RegisterSystem(create());}

        public static T Get<T>(SurvivorSystem system,string name)
        {
            if(name=="player")return (T)(object)((IBelongToArchitecture)system).GetArchitecture().GetModel<SurvivorPlayerModel>().Position;
            if(name=="facing")return (T)(object)((IBelongToArchitecture)system).GetArchitecture().GetModel<SurvivorPlayerModel>().Facing;
            if(name=="hurtClock")return (T)(object)((IBelongToArchitecture)system).GetArchitecture().GetModel<SurvivorPlayerModel>().HurtClock;
            if (name == "obstacles" && typeof(T) == typeof(ArcadeObstacleDefinition[]))
                return (T)(object)Get<List<ArcadeObstacleDefinition>>(system, name).ToArray();
            var (owner,field,property)=FindMember(system,name);
            if(field!=null)return (T)field.GetValue(owner);
            if(property!=null)return (T)property.GetValue(owner);
            throw new MissingMemberException($"Survivor runtime member not found: {name}");
        }

        public static void Set(SurvivorSystem system,string name,object value)
        {
            var architecture=((IBelongToArchitecture)system).GetArchitecture();
            var player=architecture.GetModel<SurvivorPlayerModel>();
            if(name=="player"){player.Position=(Vector2)value;return;}
            if(name=="facing"){player.Facing=(Vector2)value;return;}
            if(name=="hurtClock"){player.HurtClock=(float)value;return;}
            var owners=Owners(system);
            if (name == "obstacles")
            {
                // 正式运行就地更新共享障碍列表，测试也保留同一列表实例。
                var entries = ((IEnumerable<ArcadeObstacleDefinition>)value).ToArray();
                var obstacles = Get<List<ArcadeObstacleDefinition>>(system, name);
                obstacles.Clear();
                obstacles.AddRange(entries);
                foreach (var owner in owners.Where(owner => !ReferenceEquals(owner, system)))
                    owner.GetType().GetField(name, Flags)?.SetValue(owner, obstacles);
                return;
            }
            if(name=="view")
            {
                foreach(var owner in owners)
                {
                    var ownerField=owner.GetType().GetField(name,Flags);
                    if(ownerField!=null)ownerField.SetValue(owner,value);
                    if(name=="view")
                    {
                        foreach(var fieldName in new[]{"arenaView","playerView","enemyView","projectileView","throwableView","supportView","pickupView"})
                        {
                            var portField=owner.GetType().GetField(fieldName,Flags);
                            if(portField!=null&&portField.FieldType.IsInstanceOfType(value))portField.SetValue(owner,value);
                        }
                    }
                }
            }
            var (target,field,property)=FindMember(system,name);
            if(field!=null){field.SetValue(target,value);return;}
            if(property?.GetSetMethod(true)!=null){property.SetValue(target,value);return;}
            throw new MissingMemberException($"Survivor runtime member not writable: {name}");
        }

        public static object Call(SurvivorSystem system,string name,params object[] args)
        {
            var architecture=((IBelongToArchitecture)system).GetArchitecture();
            var enemies=TryGet(()=>architecture.GetSystem<SurvivorEnemySystem>());
            var abilities=TryGet(()=>architecture.GetSystem<SurvivorEnemyAbilitySystem>());
            var player=TryGet(()=>architecture.GetSystem<SurvivorPlayerSystem>());
            var recovery=TryGet(()=>architecture.GetSystem<SurvivorRecoverySystem>());
            var status=TryGet(()=>architecture.GetSystem<SurvivorStatusEffectSystem>());
            if(name=="Fire")
            {
                var input=Get<PlayerInputCtrl>(system,"input");
                architecture.GetSystem<SurvivorAutoAttackSystem>().Tick(input.MoveInput);
                return null;
            }

            switch(name)
            {
                case "Spawn":
                    if(enemies.TrySpawnEnemy(out var spawnError))return true;
                    throw new InvalidOperationException(spawnError);
                case "TickSpecialEnemy":
                {
                    var enemy=(ArcadeEnemyRuntime)args[0];
                    if(!enemies.TryGetTarget(enemy.Id,out var snapshot))return false;
                    return abilities.TickEnemy(snapshot,(float)args[1]);
                }
                case "ProjectSpecialEnemy":
                {
                    var enemy=(ArcadeEnemyRuntime)args[0];
                    if(enemies.TryGetTarget(enemy.Id,out var snapshot))abilities.ProjectEnemy(snapshot);
                    return null;
                }
                case "SpecialState":
                    return Get<Dictionary<int,SurvivorEnemyAbilityModel.EnemyState>>(system,"specialEnemies")[( (ArcadeEnemyRuntime)args[0]).Id];
                case "FlushSpecialDeaths":
                    abilities.FlushDeaths();return null;
                case "AdvanceHostileProjectiles":
                    abilities.AdvanceProjectiles((float)args[0]);return null;
                case "DamageSurvivor":
                    return Invoke(player,"ApplyDamage",new object[]{args[0],args.Length>1?args[1]:null});
                case "AdvanceRecovery":
                    recovery.Advance((float)args[0],(bool)args[1]);return null;
                case "AdvanceStatusEffects":
                    status.Tick((float)args[0],enemies);return null;
                case "TickMolotov":
                case "TickSlimeBottle":
                    architecture.GetSystem<SurvivorThrowableSystem>().Tick((float)args[0]);return null;
                case "ApplyModifierDamage":
                    return enemies.ApplyDamage(((ArcadeEnemyRuntime)args[0]).Id,(int)args[1],(Vector2?)args[2]);
                case "PrepareEnemyRoster":
                    return Invoke(enemies,"PrepareEnemyRoster",args);
                case "EnemyRadius":
                case "TickMeleeEnemy":
                    return Invoke(enemies,name,args);
            }

            foreach(var owner in Owners(system))
            {
                var method=FindMethod(owner,name,args.Length);
                if(method!=null)return method.Invoke(owner,args);
            }
            throw new MissingMethodException($"Survivor runtime method not found: {name}");
        }

        private static (object owner,FieldInfo field,PropertyInfo property) FindMember(SurvivorSystem system,string name)
        {
            var owners=Owners(system);
            if(name=="hostileProjectiles")name="Projectiles";
            else if(name=="specialEnemies")name="Enemies";
            else if(name=="horde")name="Horde";
            else if(name=="hordeInitialized")name="Initialized";
            else if(name=="hordeWaveClock")name="WaveClock";
            else if(name=="drops")name="Drops";
            else if(name=="goldDrops")name="GoldDrops";
            else if(name=="experienceDropIds")name="ExperienceDropIds";
            else if(name=="goldDropIds")name="GoldDropIds";
            else if(name=="goldRetryRemaining")name="GoldRetryRemaining";
            else if(name=="globalPickupInterval")name="GlobalPickupInterval";
            else if(name=="globalGoldThroughId")name="GlobalGoldThroughId";
            foreach(var owner in owners)
            {
                var field=owner.GetType().GetField(name,Flags);
                if(field!=null)return (owner,field,null);
                var property=owner.GetType().GetProperty(name,Flags);
                if(property!=null)return (owner,null,property);
            }
            return (null,null,null);
        }

        private static object[] Owners(SurvivorSystem system)
        {
            var architecture=((IBelongToArchitecture)system).GetArchitecture();
            var values=new List<object>{system};
            Add(()=>architecture.GetSystem<SurvivorEnemySystem>());
            Add(()=>architecture.GetModel<SurvivorEnemyModel>());
            Add(()=>architecture.GetSystem<SurvivorEnemyEntrySystem>());
            Add(()=>architecture.GetModel<SurvivorEnemyEntryModel>());
            Add(()=>architecture.GetSystem<SurvivorEnemyAuraSystem>());
            Add(()=>architecture.GetModel<SurvivorEnemyAuraModel>());
            Add(()=>architecture.GetSystem<SurvivorEnemyAbilitySystem>());
            Add(()=>architecture.GetModel<SurvivorEnemyAbilityModel>());
            Add(()=>architecture.GetSystem<SurvivorHordeSystem>());
            Add(()=>architecture.GetModel<SurvivorHordeModel>());
            Add(()=>architecture.GetSystem<SurvivorWeaponSystem>());
            Add(()=>architecture.GetModel<SurvivorWeaponModel>());
            Add(()=>architecture.GetSystem<SurvivorPickupSystem>());
            Add(()=>architecture.GetModel<SurvivorPickupModel>());
            Add(()=>architecture.GetSystem<SurvivorThrowableSystem>());
            Add(()=>architecture.GetModel<SurvivorThrowableModel>());
            Add(()=>architecture.GetSystem<SurvivorWeaponModifierSystem>());
            Add(()=>architecture.GetModel<SurvivorWeaponModifierModel>());
            Add(()=>architecture.GetSystem<SurvivorDroneSystem>());
            Add(()=>architecture.GetModel<SurvivorDroneModel>());
            Add(()=>architecture.GetSystem<SurvivorSupportWeaponSystem>());
            Add(()=>architecture.GetModel<SurvivorSupportWeaponModel>());
            Add(()=>architecture.GetSystem<SurvivorStatusEffectSystem>());
            Add(()=>architecture.GetModel<SurvivorStatusEffectModel>());
            Add(()=>architecture.GetSystem<SurvivorPlayerSystem>());
            Add(()=>architecture.GetModel<SurvivorPlayerModel>());
            Add(()=>architecture.GetSystem<SurvivorRecoverySystem>());
            Add(()=>architecture.GetModel<SurvivorRecoveryModel>());
            return values.ToArray();

            void Add<T>(Func<T> resolve) where T:class
            {
                var value=TryGet(resolve);
                if(value!=null&&!values.Contains(value))values.Add(value);
            }
        }

        private static T TryGet<T>(Func<T> resolve) where T:class
        {try{return resolve();}catch{return null;}}

        private static MethodInfo FindMethod(object owner,string name,int argumentCount)
        {
            foreach(var method in owner.GetType().GetMethods(Flags))
                if(method.Name==name&&method.GetParameters().Length==argumentCount)return method;
            return null;
        }

        private static object Invoke(object owner,string name,object[] args)
        {
            var method=FindMethod(owner,name,args.Length);
            if(method==null)throw new MissingMethodException(owner.GetType().Name,name);
            return method.Invoke(owner,args);
        }
    }
}
