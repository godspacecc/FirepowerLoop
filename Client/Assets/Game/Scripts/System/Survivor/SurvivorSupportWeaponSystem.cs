using System;
using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>支援武器，负责锁定目标、发起攻击并处理爆炸效果。</summary>
    public sealed class SurvivorSupportWeaponSystem : AbstractSystem
    {
        public const float MissileWarningSeconds=.75f,MissileDescentSeconds=.9f;
        private const int MissileSampleBudget=12;
        private SurvivorConfiguration config;
        private IReadOnlyList<ArcadeObstacleDefinition> obstacles=Array.Empty<ArcadeObstacleDefinition>();
        private ISurvivorSupportWeaponPresentationPort supportView;
        private ISurvivorProjectilePresentationPort projectileView;
        private ISurvivorArenaPresentationPort arenaView;
        private SurvivorSupportWeaponModel Model=>this.GetModel<SurvivorSupportWeaponModel>();
        private SurvivorEnemySystem Enemies=>this.GetSystem<SurvivorEnemySystem>();
        private SurvivorSystem Battle=>this.GetSystem<SurvivorSystem>();
        private SurvivorPlayerSystem Player=>this.GetSystem<SurvivorPlayerSystem>();
        public float CooldownRemaining=>Model.CooldownRemaining;
        public float CooldownDuration=>Model.CooldownDuration;
        protected override void OnInit() { }
        protected override void OnDeinit()=>Stop();

        public void Configure(SurvivorConfiguration survivor,IReadOnlyList<ArcadeObstacleDefinition> arenaObstacles,
            ISurvivorSupportWeaponPresentationPort supportPresentation,ISurvivorProjectilePresentationPort projectilePresentation,
            ISurvivorArenaPresentationPort arenaPresentation)
        {
            config=survivor??throw new ArgumentNullException(nameof(survivor));
            obstacles=arenaObstacles??Array.Empty<ArcadeObstacleDefinition>();
            supportView=supportPresentation??throw new ArgumentNullException(nameof(supportPresentation));
            projectileView=projectilePresentation??throw new ArgumentNullException(nameof(projectilePresentation));
            arenaView=arenaPresentation??throw new ArgumentNullException(nameof(arenaPresentation));
        }
        public void BeginRun()=>Model.Clear();

        /// <summary>在原支援武器阶段推进冷却、空袭预警和自动锁定。</summary>
        public void Tick(float dt)
        {
            if(config==null||dt<=0||float.IsNaN(dt)||float.IsInfinity(dt))return;
            Model.CooldownRemaining=Mathf.Max(0,Model.CooldownRemaining-dt);Model.Retry-=dt;
            if(Model.ArmedMissile!=null)
            {
                Model.Age+=dt;
                if(Model.Age>=MissileWarningSeconds+MissileDescentSeconds)Explode();
                else supportView.SetMissileStrike(Model.Impact,Model.ArmedMissile.AreaRadius,Model.Age,true);
            }
            int level=Battle.WeaponLevel("RocketSupport");
            if(level<=0||Model.ArmedMissile!=null||Model.CooldownRemaining>0||Model.Retry>0)return;
            Model.Retry=.2f;var definition=config.WeaponLevel("RocketSupport",level);
            if(!TryLock(definition,out var impact))return;
            Model.Impact=impact;Model.ArmedMissile=definition;Model.Age=0;
            Model.CooldownRemaining=Model.CooldownDuration=definition.FireIntervalSeconds;
            supportView.SetMissileStrike(Model.Impact,definition.AreaRadius,0,true);
        }

        public void Stop()
        {
            if(Model.ArmedMissile!=null)supportView?.SetMissileStrike(Model.Impact,Model.ArmedMissile.AreaRadius,Model.Age,false);
            Model.Clear();
        }

        private bool TryLock(SurvivorWeaponLevelDefinition definition,out Vector2 impact)
        {
            impact=default;Enemies.EnsureHordeSpatial();float lockRange=Mathf.Min(Player.CurrentAimRange,definition.Range);
            Enemies.QueryTargets(Player.Position,lockRange,Model.Targets);
            int bestCount=1,sampled=0;float bestDistance=float.PositiveInfinity;
            for(int i=0;i<Model.Targets.Count;i++)
            {
                int index=(Model.SearchOffset+i)%Model.Targets.Count;
                if(!Enemies.TryGetTarget(Model.Targets[index],out var candidate)||candidate.Health<=0||
                    !CanSeeTarget(candidate.Position)||!Enemies.CanAimGroundBody(candidate.Id,candidate.Position,.75f))continue;
                if(sampled++>=MissileSampleBudget){Model.SearchOffset=index;break;}
                var center=candidate.Position;Enemies.QueryTargets(center,definition.AreaRadius,Model.Neighbors);int count=0;
                foreach(int id in Model.Neighbors)
                    if(CanHit(id,center,out var neighbor)&&(neighbor.Position-Player.Position).sqrMagnitude<=lockRange*lockRange&&CanSeeTarget(neighbor.Position))count++;
                float distance=(center-Player.Position).sqrMagnitude;
                if(count<2||count<bestCount||count==bestCount&&distance>=bestDistance)continue;
                impact=center;bestCount=count;bestDistance=distance;
            }
            return bestCount>=2;
        }

        private bool CanHit(int id,Vector2 center,out SurvivorEnemySnapshot enemy)
            =>Enemies.TryGetTarget(id,out enemy)&&enemy.Health>0&&
                !SurvivorCombatGeometryUtility.IsSegmentBlocked(center,enemy.Position,obstacles)&&
                Enemies.CanAimGroundBody(id,center,.75f);

        private void Explode()
        {
            var level=Model.ArmedMissile;Model.ArmedMissile=null;
            supportView.SetMissileStrike(Model.Impact,level.AreaRadius,MissileWarningSeconds+MissileDescentSeconds,false);
            Enemies.EnsureHordeSpatial();Enemies.QueryTargets(Model.Impact,level.AreaRadius,Model.Neighbors);
            foreach(int id in Model.Neighbors)if(CanHit(id,Model.Impact,out var enemy))Enemies.ApplyDamage(enemy.Id,level.Damage,Model.Impact);
            projectileView.PlayProjectileExplosion(Model.Impact,level.AreaRadius);
        }

        private bool CanSeeTarget(Vector2 position)=>arenaView.IsArenaTargetVisible(position)&&arenaView.IsSurvivorPointVisible(position);
    }
}
