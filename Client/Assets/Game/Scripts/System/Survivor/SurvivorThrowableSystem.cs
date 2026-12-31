using System;
using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>投掷武器，负责处理投掷攻击、范围效果和持续时间。</summary>
    public sealed class SurvivorThrowableSystem : AbstractSystem
    {
        private const int FlightBudget=2,ZoneBudget=4;
        private const float DamageStep=.25f;
        private const string Molotov="Molotov",SlimeBottle="SlimeBottle";
        private SurvivorConfiguration config;
        private IReadOnlyList<ArcadeObstacleDefinition> obstacles=Array.Empty<ArcadeObstacleDefinition>();
        private ISurvivorThrowablePresentationPort view;
        private ISurvivorArenaPresentationPort arenaView;
        private SurvivorThrowableModel Model=>this.GetModel<SurvivorThrowableModel>();
        private SurvivorEnemySystem Enemies=>this.GetSystem<SurvivorEnemySystem>();
        private SurvivorSystem Battle=>this.GetSystem<SurvivorSystem>();
        private SurvivorPlayerSystem Player=>this.GetSystem<SurvivorPlayerSystem>();

        public float MolotovCooldownRemaining=>Model.CooldownRemaining(Molotov);
        public float MolotovCooldownDuration=>Model.CooldownDuration(Molotov);
        public float SlimeBottleCooldownRemaining=>Model.CooldownRemaining(SlimeBottle);
        public float SlimeBottleCooldownDuration=>Model.CooldownDuration(SlimeBottle);

        protected override void OnInit() { }
        protected override void OnDeinit()=>Stop();

        public void Configure(SurvivorConfiguration survivor,IReadOnlyList<ArcadeObstacleDefinition> arenaObstacles,
            ISurvivorThrowablePresentationPort throwablePresentation,ISurvivorArenaPresentationPort arenaPresentation)
        {
            config=survivor??throw new ArgumentNullException(nameof(survivor));
            obstacles=arenaObstacles??Array.Empty<ArcadeObstacleDefinition>();
            view=throwablePresentation??throw new ArgumentNullException(nameof(throwablePresentation));
            arenaView=arenaPresentation??throw new ArgumentNullException(nameof(arenaPresentation));
        }

        public void BeginRun()=>Model.Clear();

        /// <summary>在原燃烧瓶阶段推进燃烧瓶后再推进粘液瓶，保持两类攻击的先后次序。</summary>
        public void Tick(float dt)
        {
            if(config==null||dt<=0||float.IsNaN(dt)||float.IsInfinity(dt))return;
            TickWeapon(Molotov,dt);TickWeapon(SlimeBottle,dt);
        }

        /// <summary>升级卡展示粘液瓶本级与下一级真实减速值。</summary>
        public bool TryGetSlimeUpgradeStrength(int id,out float current,out float next)
        {
            current=next=0;
            if(!Battle.TryGetWeaponUpgrade(id,out var kind,out var level,out _,out _)||kind!=SlimeBottle)return false;
            current=level==0?0:SlimeStrength(level);next=SlimeStrength(level+1);return true;
        }

        /// <summary>向敌人移动系统提供区域效果；粘液减速和投掷冷却分别计算。</summary>
        internal float MovementFraction(int targetId,Vector2 enemyPosition)
        {
            float strength=0;
            if(!Model.Weapons.TryGetValue(SlimeBottle,out var state))return strength;
            foreach(var zone in state.Zones)
                if(zone.Age<zone.Level.AreaDurationSeconds&&
                    (enemyPosition-zone.Position).sqrMagnitude<=zone.Level.AreaRadius*zone.Level.AreaRadius&&
                    !SurvivorCombatGeometryUtility.IsBlocked(zone.Position,enemyPosition,obstacles)&&
                    Enemies.CanAimGroundBody(targetId,zone.Position,.75f))
                    strength=Mathf.Max(strength,zone.SlowFraction);
            return strength;
        }

        public void Stop()
        {
            foreach(var pair in Model.Weapons)
            {
                foreach(var flight in pair.Value.Flights)SetFlight(pair.Key,flight,flight.Target,false);
                foreach(var zone in pair.Value.Zones)SetZone(pair.Key,zone,false);
            }
            Model.Clear();
        }

        private void TickWeapon(string kind,float dt)
        {
            var state=Model.For(kind);state.CooldownRemaining=Mathf.Max(0,state.CooldownRemaining-dt);
            for(int i=state.Zones.Count-1;i>=0;i--)AdvanceZone(kind,state,state.Zones[i],dt);
            for(int i=state.Flights.Count-1;i>=0;i--)
            {
                var flight=state.Flights[i];flight.Age+=dt;float duration=flight.Level.ProjectileLifetimeSeconds;
                if(flight.Age>=duration)
                {
                    SetFlight(kind,flight,flight.Target,false);state.Flights.RemoveAt(i);
                    if(state.Zones.Count<ZoneBudget)
                    {
                        var zone=CreateZone(kind,flight);state.Zones.Add(zone);AdvanceZone(kind,state,zone,flight.Age-duration);
                    }
                }
                else ProjectFlight(kind,flight);
            }
            int levelNumber=Battle.WeaponLevel(kind);
            if(levelNumber<=0||state.CooldownRemaining>0||state.Flights.Count>=FlightBudget||state.Zones.Count+state.Flights.Count>=ZoneBudget)return;
            Enemies.EnsureHordeSpatial();var level=config.WeaponLevel(kind,levelNumber);
            float range=Mathf.Min(Player.CurrentAimRange,level.Range),nearest=range*range;
            SurvivorEnemySnapshot target=default;bool found=false;
            Enemies.QueryTargets(Player.Position,range,state.Candidates);
            foreach(int id in state.Candidates)
            {
                if(!Enemies.TryGetTarget(id,out var enemy)||enemy.Health<=0||!CanSeeTarget(enemy.Position)||
                    SurvivorCombatGeometryUtility.IsBlocked(Player.Position,enemy.Position,obstacles)||
                    !Enemies.CanAimGroundBody(id,Player.Position,.75f))continue;
                float distance=(enemy.Position-Player.Position).sqrMagnitude;
                if(distance>nearest||(distance==nearest&&found&&id>target.Id))continue;
                nearest=distance;target=enemy;found=true;
            }
            if(!found)return;
            var launched=new SurvivorThrowableModel.Flight{Id=Battle.NextEntityId(),Origin=Player.Position,Target=target.Position,Level=level};
            state.Flights.Add(launched);state.CooldownRemaining=state.CooldownDuration=level.FireIntervalSeconds;ProjectFlight(kind,launched);
        }

        private SurvivorThrowableModel.Zone CreateZone(string kind,SurvivorThrowableModel.Flight flight)
        {
            var zone=new SurvivorThrowableModel.Zone{Id=flight.Id,Position=flight.Target,Level=flight.Level};
            if(kind==SlimeBottle)zone.SlowFraction=SlimeStrength(flight.Level.Level);
            return zone;
        }

        private void AdvanceZone(string kind,SurvivorThrowableModel.WeaponState state,SurvivorThrowableModel.Zone zone,float dt)
        {
            zone.Age=Mathf.Min(zone.Level.AreaDurationSeconds,zone.Age+dt);Enemies.EnsureHordeSpatial();
            if(kind==Molotov)
            {
                while(zone.Settled+DamageStep<=zone.Age+.00001f)
                {
                    zone.Settled+=DamageStep;Enemies.QueryTargets(zone.Position,zone.Level.AreaRadius,state.Candidates);
                    foreach(int id in state.Candidates)
                    {
                        if(!Enemies.TryGetTarget(id,out var enemy)||enemy.Health<=0||
                            (enemy.Position-zone.Position).sqrMagnitude>zone.Level.AreaRadius*zone.Level.AreaRadius||
                            SurvivorCombatGeometryUtility.IsBlocked(zone.Position,enemy.Position,obstacles)||
                            !Enemies.CanAimGroundBody(id,zone.Position,.75f))continue;
                        zone.DamageFractions.TryGetValue(id,out float fraction);float amount=fraction+zone.Level.Damage*DamageStep;int damage=(int)amount;
                        Enemies.ApplyDamage(enemy.Id,damage);if(Enemies.ContainsEnemy(id))zone.DamageFractions[id]=amount-damage;else zone.DamageFractions.Remove(id);
                    }
                }
            }
            bool active=zone.Age<zone.Level.AreaDurationSeconds;SetZone(kind,zone,active);
            if(!active)state.Zones.Remove(zone);
        }

        private void ProjectFlight(string kind,SurvivorThrowableModel.Flight flight)
        {
            float t=flight.Age/flight.Level.ProjectileLifetimeSeconds;
            if(kind==Molotov)view.SetSurvivorMolotov(flight.Id,Vector2.Lerp(flight.Origin,flight.Target,t),.8f*(1-t)+4*t*(1-t),t*540,true);
            else view.SetSurvivorSlimeBottle(flight.Id,Vector2.Lerp(flight.Origin,flight.Target,t),Mathf.Lerp(1,.12f,t)+Mathf.Sin(t*Mathf.PI)*1.5f,10+t*400,true);
        }

        private void SetFlight(string kind,SurvivorThrowableModel.Flight flight,Vector2 position,bool active)
        {
            if(kind==Molotov)view?.SetSurvivorMolotov(flight.Id,position,0,0,active);
            else view?.SetSurvivorSlimeBottle(flight.Id,position,0,0,active);
        }

        private void SetZone(string kind,SurvivorThrowableModel.Zone zone,bool active)
        {
            if(kind==Molotov)view?.SetSurvivorFireZone(zone.Id,zone.Position,zone.Level.AreaRadius,zone.Age,active);
            else view?.SetSurvivorSlimeZone(zone.Id,zone.Position,zone.Level.AreaRadius,zone.Age,active);
        }

        private float SlimeStrength(int level)
            =>level<=0?0:config.WeaponLevel(SlimeBottle,level).AreaSlowFraction;

        private bool CanSeeTarget(Vector2 position)=>arenaView.IsArenaTargetVisible(position)&&arenaView.IsSurvivorPointVisible(position);
    }
}
