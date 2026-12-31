using System;
using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>无人机战斗，负责伴随无人机的移动、攻击和强化效果。</summary>
    public sealed class SurvivorDroneSystem : AbstractSystem
    {
        private SurvivorConfiguration config;
        private ArcadeConfigCatalogDefinition catalog;
        private ArcadePowerupDefinition visual;
        private IReadOnlyList<ArcadeObstacleDefinition> obstacles=Array.Empty<ArcadeObstacleDefinition>();
        private ISurvivorSupportWeaponPresentationPort view;
        private ISurvivorArenaPresentationPort arenaView;
        private SurvivorDroneModel Model=>this.GetModel<SurvivorDroneModel>();
        private SurvivorSystem Battle=>this.GetSystem<SurvivorSystem>();
        private SurvivorPlayerSystem Player=>this.GetSystem<SurvivorPlayerSystem>();
        private SurvivorEnemySystem Enemies=>this.GetSystem<SurvivorEnemySystem>();
        private SurvivorWeaponSystem Weapons=>this.GetSystem<SurvivorWeaponSystem>();
        protected override void OnInit() { }
        protected override void OnDeinit()=>Stop();

        public void Configure(SurvivorConfiguration survivor,ArcadeConfigCatalogDefinition arcade,ArcadePowerupDefinition droneVisual,
            IReadOnlyList<ArcadeObstacleDefinition> arenaObstacles,ISurvivorSupportWeaponPresentationPort supportPresentation,
            ISurvivorArenaPresentationPort arenaPresentation)
        {
            config=survivor??throw new ArgumentNullException(nameof(survivor));catalog=arcade??throw new ArgumentNullException(nameof(arcade));
            visual=droneVisual;obstacles=arenaObstacles??Array.Empty<ArcadeObstacleDefinition>();
            view=supportPresentation??throw new ArgumentNullException(nameof(supportPresentation));
            arenaView=arenaPresentation??throw new ArgumentNullException(nameof(arenaPresentation));
        }

        public void BeginRun(Vector2 player,Vector2 facing){Model.Clear();ResetPosition(player,facing);}

        /// <summary>首次获得无人机时让它从玩家身边出现；升级时不重新部署。</summary>
        public void ResetPosition(Vector2 player,Vector2 facing)
        {
            Model.Position=player+new Vector2(catalog.Rule.Drone.OffsetX,catalog.Rule.Drone.OffsetZ);
            Model.Facing=facing.sqrMagnitude>.0001f?facing.normalized:Vector2.up;Model.FireClock=0;
        }

        public void SetFlameUpgrade(SurvivorUpgradeDefinition upgrade)=>Model.FlameUpgrade=upgrade;

        /// <summary>喷火改装升级卡显示无人机当前等级与下一等级的真实每秒伤害。</summary>
        public bool TryGetFlameUpgradeDamage(int id,out float currentDps,out float nextDps)
        {
            currentDps=nextDps=0;
            if(Model.FlameUpgrade==null||!Battle.TryGetWeaponUpgrade(id,out var kind,out _,out var current,out var next)||kind!="Drone"||current==null)return false;
            currentDps=FlameDps(current,Model.FlameUpgrade);nextDps=FlameDps(next,Model.FlameUpgrade);return true;
        }

        /// <summary>按旧战斗阶段推进无人机，再由共享武器系统创建弹丸。</summary>
        public void Tick(float dt)
        {
            int levelNumber=Battle.WeaponLevel("Drone");if(levelNumber<=0)return;
            Enemies.EnsureHordeSpatial();var level=config.WeaponLevel("Drone",levelNumber);Model.FireClock-=dt;
            Model.Position=Vector2.Lerp(Model.Position,Player.Position+new Vector2(catalog.Rule.Drone.OffsetX,catalog.Rule.Drone.OffsetZ),1-Mathf.Exp(-12*dt));
            if(Model.FlameUpgrade!=null)
            {
                TickFlame(dt,level);
                view.SetDrone(1,visual,Model.Position,Model.Facing,(int)ArcadeDronePhase.Following,1);
                view.SetDroneFlame(true,Model.Position,Model.Facing,Model.FlameEmitting,dt);return;
            }
            Enemies.QueryTargets(Model.Position,level.Range,Model.Candidates);
            int targetId=0;float nearest=float.MaxValue;
            foreach(int id in Model.Candidates)
            {
                if(!Enemies.TryGetTarget(id,out var enemy)||enemy.Health<=0||!CanSeeTarget(enemy.Position)||
                    SurvivorCombatGeometryUtility.IsBlocked(Model.Position,enemy.Position,obstacles)||
                    !Enemies.CanAimGroundBody(id,Model.Position,visual.VisualOffset.y))continue;
                float distance=(enemy.Position-Player.Position).sqrMagnitude;
                if(distance<nearest||(distance==nearest&&(targetId==0||id<targetId))){targetId=id;nearest=distance;}
            }
            if(targetId!=0&&Enemies.TryGetTarget(targetId,out var target))
            {
                Model.Facing=(target.Position-Model.Position).normalized;
                if(Model.FireClock<=0&&Weapons.TryShootDrone(Model.Position,Model.Facing,level,out float cooldown))Model.FireClock=cooldown;
            }
            view.SetDrone(1,visual,Model.Position,Model.Facing,(int)ArcadeDronePhase.Following,1);
        }

        public void Stop()
        {
            if(Model.FlameUpgrade!=null)view?.SetDroneFlame(false,Model.Position,Model.Facing,false,0);
            Model.Clear();
        }

        /// <summary>固定采样锥形目标，并在有效区间累计喷火伤害。</summary>
        private void TickFlame(float dt,SurvivorWeaponLevelDefinition drone)
        {
            Model.FlameElapsed+=dt;float interval=Model.FlameUpgrade.ActivationDelaySeconds;
            if(Model.FlameElapsed<interval)return;
            Model.FlameElapsed-=interval;float range=Model.FlameUpgrade.EffectRadius(1),visibleRange=Player.CurrentAimRange;
            Enemies.QueryTargets(Model.Position,range,Model.FlameCandidates);Model.FlameTargets.Clear();
            SurvivorEnemySnapshot target=default;bool found=false;float nearest=float.PositiveInfinity;
            foreach(int id in Model.FlameCandidates)
            {
                if(!Enemies.TryGetTarget(id,out var enemy)||enemy.Health<=0||
                    (enemy.Position-Player.Position).sqrMagnitude>visibleRange*visibleRange||!CanSeeTarget(enemy.Position)||
                    SurvivorCombatGeometryUtility.IsSegmentBlocked(Model.Position,enemy.Position,obstacles)||
                    !Enemies.CanAimGroundBody(id,Model.Position,visual.VisualOffset.y))continue;
                Model.FlameTargets.Add(id);float distance=(enemy.Position-Model.Position).sqrMagnitude;
                if(distance<nearest){nearest=distance;target=enemy;found=true;}
            }
            Model.FlameEmitting=found;
            if(!found){Model.FlameFraction=0;return;}
            if(nearest>0)Model.Facing=(target.Position-Model.Position).normalized;
            float amount=Model.FlameFraction+FlameDps(drone,Model.FlameUpgrade)*interval;
            int damage=Mathf.FloorToInt(amount);Model.FlameFraction=amount-damage;
            float cosine=Mathf.Cos(.5f*Model.FlameUpgrade.EffectAngleDegrees*Mathf.Deg2Rad);
            foreach(int id in Model.FlameTargets)
            {
                if(!Enemies.TryGetTarget(id,out var enemy))continue;
                var offset=enemy.Position-Model.Position;
                if(Vector2.Dot(Model.Facing,offset)>=offset.magnitude*cosine)Enemies.ApplyDamage(enemy.Id,damage,Model.Position);
            }
        }

        private static float FlameDps(SurvivorWeaponLevelDefinition drone,SurvivorUpgradeDefinition upgrade)
            =>drone.Damage*upgrade.EffectDamage(1);

        private bool CanSeeTarget(Vector2 position)=>arenaView.IsArenaTargetVisible(position)&&arenaView.IsSurvivorPointVisible(position);
    }
}
