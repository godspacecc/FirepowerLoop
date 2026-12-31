using System;
using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>武器附加效果，负责处理投射物分裂、击退和命中状态。</summary>
    public sealed class SurvivorWeaponModifierSystem : AbstractSystem
    {
        private const float BlastSeconds=.4f;
        private SurvivorConfiguration config;
        private IReadOnlyList<ArcadeObstacleDefinition> obstacles=Array.Empty<ArcadeObstacleDefinition>();
        private ISurvivorProjectilePresentationPort view;
        private SurvivorWeaponModifierModel Model=>this.GetModel<SurvivorWeaponModifierModel>();
        private SurvivorWeaponUpgradeSystem Upgrades=>this.GetSystem<SurvivorWeaponUpgradeSystem>();
        private SurvivorEnemySystem Enemies=>this.GetSystem<SurvivorEnemySystem>();
        private SurvivorSystem Battle=>this.GetSystem<SurvivorSystem>();
        private SurvivorPlayerSystem Player=>this.GetSystem<SurvivorPlayerSystem>();
        private SurvivorWeaponSystem Weapon=>this.GetSystem<SurvivorWeaponSystem>();
        internal IReadOnlyList<ArcadeProjectileRuntime> PendingChildren=>Model.PendingChildren;

        protected override void OnInit() { }
        protected override void OnDeinit()=>Stop();

        public void Configure(SurvivorConfiguration survivor,IReadOnlyList<ArcadeObstacleDefinition> arenaObstacles,ISurvivorProjectilePresentationPort combatView)
        {
            config=survivor??throw new ArgumentNullException(nameof(survivor));
            obstacles=arenaObstacles??Array.Empty<ArcadeObstacleDefinition>();view=combatView??throw new ArgumentNullException(nameof(combatView));
        }

        public void BeginRun()=>Model.Clear();

        internal bool CanChooseModifier(SurvivorUpgradeDefinition definition,int id)
            =>!definition.IsModifier||Upgrades.CanChoose(definition);

        public bool TryGetModifierUpgrade(int id,out SurvivorUpgradeDefinition definition,out int level)
        {
            definition=null;level=0;
            if(config==null||!Battle.IsRunActive||id<1||id>config.Upgrades.Count)return false;
            var value=config.Upgrades[id-1];if(!value.IsModifier)return false;
            definition=value;level=Upgrades.LevelOf(id);return CanChooseModifier(value,id);
        }

        public bool TryGetModifierStatusEffect(int id,out SurvivorEffectApplicationDefinition application,out int level)
        {
            application=null;level=0;if(!TryGetModifierUpgrade(id,out var upgrade,out level))return false;
            application=config.FindEffectApplication("Upgrade",upgrade.Id,"DirectHit");return application!=null;
        }

        /// <summary>弹丸生成时记录当前武器改装；无人机弹不会使用步枪改装。</summary>
        internal void SnapshotProjectile(ArcadeProjectileRuntime bullet,string owner)
        {
            var shot=new SurvivorWeaponModifierModel.Shot();bullet.RemainingHits=1;
            foreach(var upgrade in config.WeaponUpgrades)
            {
                if(!upgrade.IsModifier||upgrade.Weight<=0||upgrade.TargetWeapon!=owner)continue;
                int level=Upgrades.LevelOf(upgrade.CardId);if(level<=0)continue;
                foreach(var application in config.EffectApplications)
                {
                    if(application.SourceKind!="Upgrade"||application.SourceId!=upgrade.Id||application.Trigger!="DirectHit")continue;
                    float magnitude=application.MagnitudeAtLevel(level);
                    if(application.MagnitudeMode=="DamageFraction")magnitude*=bullet.Damage;
                    shot.StatusEffects.Add(new SurvivorStatusEffectPayload(application.Effect.Id,application.DurationAtLevel(level),magnitude));
                }
                switch(upgrade.ModifierKind)
                {
                    case "Pierce":bullet.RemainingHits+=upgrade.EffectCount(level);break;
                    case "Explosion":shot.BlastRadius=upgrade.EffectRadius(level);shot.BlastDamage=ScaledDamage(bullet.Damage,upgrade.EffectDamage(level));break;
                    case "Split":shot.SplitCount=upgrade.EffectCount(level);shot.SplitDamage=ScaledDamage(bullet.Damage,upgrade.EffectDamage(level));break;
                }
            }
            Model.Shots[bullet.Id]=shot;
        }

        internal bool IsSplitProjectile(int id)=>Model.Shots.TryGetValue(id,out var shot)&&shot.Child;

        /// <summary>满额时给核心武器最早的分裂弹编号，由核心统一移除弹丸表现和集合项。</summary>
        internal bool TryGetOldestSplitProjectile(out int id)
        {
            id=int.MaxValue;
            foreach(var pair in Model.Shots)if(pair.Value.Child&&pair.Key<id)id=pair.Key;
            return id!=int.MaxValue;
        }

        internal void OnProjectileRemoved(int id)
        {
            if(Model.Shots.TryGetValue(id,out var shot)&&shot.Child)Model.SplitShotCount--;
            Model.Shots.Remove(id);
        }

        internal void OnProjectileHit(ArcadeProjectileRuntime bullet,int targetId,Vector2 point)
        {
            if(!Model.Shots.TryGetValue(bullet.Id,out var shot)||shot.Child||shot.Triggered)return;
            shot.Triggered=true;ApplyElementHit(targetId,shot);TriggerBlast(point,targetId,shot);QueueChildren(bullet,point,targetId,shot);
        }

        internal void RegisterSplitProjectile(int id)=>Model.Shots[id]=new SurvivorWeaponModifierModel.Shot{Child=true};
        internal void ClearPendingChildren()=>Model.PendingChildren.Clear();

        internal void TickEffects(float dt)
        {
            for(int i=Model.Blasts.Count-1;i>=0;i--)
            {
                var blast=Model.Blasts[i];blast.Age+=dt;
                if(blast.Age>=BlastSeconds){view.RemoveSurvivorBlast(blast.Id);Model.Blasts.RemoveAt(i);}
                else view.SetSurvivorBlast(blast.Id,blast.Position,blast.Radius,blast.Age/BlastSeconds,config.MaxBlastEffects);
            }
        }

        public void Stop()
        {
            foreach(var blast in Model.Blasts)view?.RemoveSurvivorBlast(blast.Id);
            Model.Clear();
        }

        private void ApplyElementHit(int targetId,SurvivorWeaponModifierModel.Shot shot)
        {
            if(shot.Child||shot.StatusEffects.Count==0)return;
            foreach(var payload in shot.StatusEffects)Enemies.ApplyEffectPayload(targetId,payload);
        }

        private void TriggerBlast(Vector2 point,int directTarget,SurvivorWeaponModifierModel.Shot shot)
        {
            if(shot.BlastRadius<=0)return;
            Enemies.QueryTargets(point,shot.BlastRadius+Enemies.MaximumEnemyRadius,Model.BlastCandidates);
            foreach(int id in Model.BlastCandidates)
            {
                if(id==directTarget||!Enemies.TryGetTarget(id,out var enemy))continue;
                if(!Player.IsInsideVisibility(enemy.Position)||Vector2.Distance(point,enemy.Position)>shot.BlastRadius||
                    SurvivorCombatGeometryUtility.IsBlocked(point,enemy.Position,obstacles)||!Enemies.CanAimGroundBody(id,point,.75f))continue;
                Enemies.ApplyDamage(enemy.Id,shot.BlastDamage,point);
            }
            if(Model.Blasts.Count>=config.MaxBlastEffects)return;
            var blast=new SurvivorWeaponModifierModel.Blast{Id=Battle.NextEntityId(),Position=point,Radius=shot.BlastRadius};
            Model.Blasts.Add(blast);view.SetSurvivorBlast(blast.Id,point,blast.Radius,0,config.MaxBlastEffects);
        }

        private void QueueChildren(ArcadeProjectileRuntime parent,Vector2 point,int directTarget,SurvivorWeaponModifierModel.Shot shot)
        {
            if(shot.SplitCount<=0||shot.SplitDamage<=0)return;
            for(int i=0;i<shot.SplitCount;i++)
            {
                if(Model.SplitShotCount+Model.PendingChildren.Count>=config.MaxSplitProjectiles||Weapon.ProjectileCount+Model.PendingChildren.Count>=config.MaxProjectiles)break;
                float degrees=Mathf.Lerp(-30,30,shot.SplitCount==1?.5f:(float)i/(shot.SplitCount-1));float angle=degrees*Mathf.Deg2Rad;var d=parent.Velocity.normalized;
                var direction=new Vector2(d.x*Mathf.Cos(angle)-d.y*Mathf.Sin(angle),d.x*Mathf.Sin(angle)+d.y*Mathf.Cos(angle));
                var child=new ArcadeProjectileRuntime{Id=Battle.NextEntityId(),Position=point,Velocity=direction*parent.Velocity.magnitude,Damage=shot.SplitDamage,
                    RemainingSeconds=Mathf.Max(.01f,parent.RemainingSeconds),SourceWeaponId=parent.SourceWeaponId,RemainingHits=1};
                child.HitEnemyIds.Add(directTarget);Model.PendingChildren.Add(child);
            }
        }

        private static int ScaledDamage(int damage,float ratio)=>(int)Math.Min(int.MaxValue,Math.Floor((double)damage*ratio+0.000001));
    }
}
