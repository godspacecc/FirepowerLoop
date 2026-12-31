using System;
using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>敌人技能，负责处理敌人特殊攻击、护盾和投射物。</summary>
    public sealed class SurvivorEnemyAbilitySystem : AbstractSystem
    {
        private const float BlastSeconds=.4f;
        private SurvivorConfiguration config;
        private ArcadeConfigCatalogDefinition catalog;
        private IReadOnlyList<ArcadeObstacleDefinition> obstacles=Array.Empty<ArcadeObstacleDefinition>();
        private ISurvivorEnemyPresentationPort enemyView;
        private SurvivorEnemyAbilityModel Model=>this.GetModel<SurvivorEnemyAbilityModel>();
        private SurvivorEnemySystem Enemies=>this.GetSystem<SurvivorEnemySystem>();
        private SurvivorSystem Battle=>this.GetSystem<SurvivorSystem>();
        private SurvivorPlayerSystem Player=>this.GetSystem<SurvivorPlayerSystem>();

        protected override void OnInit() { }
        protected override void OnDeinit()=>Stop();

        public void Configure(SurvivorConfiguration survivor,ArcadeConfigCatalogDefinition arcade,
            IReadOnlyList<ArcadeObstacleDefinition> arenaObstacles,ISurvivorEnemyPresentationPort enemyPresentation)
        {
            config=survivor??throw new ArgumentNullException(nameof(survivor));catalog=arcade??throw new ArgumentNullException(nameof(arcade));
            obstacles=arenaObstacles??Array.Empty<ArcadeObstacleDefinition>();
            enemyView=enemyPresentation??throw new ArgumentNullException(nameof(enemyPresentation));
        }

        public void BeginRun()=>Model.Clear();

        internal Vector2 Facing(SurvivorEnemySnapshot enemy)
        {
            if(!Enemies.TryGetEnemyShape(enemy.ConfigId,out var shape)||shape.SpecialKind!="Shield")
                return (Player.Position-enemy.Position).normalized;
            return State(enemy.Id,shape).Facing;
        }

        internal bool TickEnemy(SurvivorEnemySnapshot enemy,float dt)
        {
            if(!Enemies.TryGetEnemyShape(enemy.ConfigId,out var shape)||string.IsNullOrEmpty(shape.SpecialKind)||shape.SpecialKind=="StatusAura")return false;
            if(enemy.Health<=0||!Enemies.ContainsEnemy(enemy.Id))return true;
            var state=State(enemy.Id,shape);var delta=Player.Position-enemy.Position;
            if(shape.SpecialKind=="Shield")
            {
                if(delta.sqrMagnitude>0.000001f)
                {
                    float angle=Vector2.SignedAngle(state.Facing,delta.normalized);
                    float turn=Mathf.Clamp(angle,-shape.TurnDegreesPerSecond*dt,shape.TurnDegreesPerSecond*dt)*Mathf.Deg2Rad;
                    state.Facing=new Vector2(state.Facing.x*Mathf.Cos(turn)-state.Facing.y*Mathf.Sin(turn),state.Facing.x*Mathf.Sin(turn)+state.Facing.y*Mathf.Cos(turn));
                }
                return false;
            }
            state.Cooldown=Mathf.Max(0,state.Cooldown-dt);
            if(shape.SpecialKind=="Caster"&&(CasterShotBlocked(enemy.Position,Player.Position)||state.Warning&&CasterShotBlocked(enemy.Position,state.Target)))
            {state.Warning=false;state.Remaining=0;return true;}
            if(state.Warning)
            {
                state.Remaining=Mathf.Max(0,state.Remaining-dt);if(state.Remaining>0)return true;
                state.Warning=false;Enemies.IncrementAttackSequence(enemy.Id);
                if(shape.SpecialKind=="Exploder")
                {
                    if(delta.sqrMagnitude<=shape.BlastRadius*shape.BlastRadius)Player.TryApplyDamage(shape.SpecialDamage,enemy.Position);
                    if(Model.Blasts.Count<config.MaxBlastEffects)
                    {
                        var blast=new SurvivorEnemyAbilityModel.Blast{Id=Battle.NextEntityId(),Position=enemy.Position,Radius=shape.BlastRadius};
                        Model.Blasts.Add(blast);enemyView.SetSurvivorEnemyBlast(blast.Id,blast.Position,blast.Radius,0,config.MaxBlastEffects);
                    }
                    Model.Deaths.Add(enemy.Id);return true;
                }
                var direction=state.Target-enemy.Position;if(direction.sqrMagnitude<=.000001f)direction=state.Facing;
                if(Model.Projectiles.Count<config.MaxProjectiles)
                {
                    var projectile=new ArcadeProjectileRuntime{Id=Battle.NextEntityId(),Position=enemy.Position,
                        Velocity=direction.normalized*shape.ProjectileSpeed,Damage=shape.SpecialDamage,RemainingSeconds=shape.ProjectileLifetime};
                    Model.Projectiles.Add(projectile.Id,projectile);
                }
                state.Cooldown=shape.AttackCooldownSeconds;return true;
            }
            if(delta.sqrMagnitude>shape.TriggerRange*shape.TriggerRange)return true;
            if(state.Cooldown<=0)
            {
                state.Warning=true;state.Remaining=shape.WindupSeconds;state.Target=Player.Position;
                if(delta.sqrMagnitude>0.000001f)state.Facing=delta.normalized;
            }
            return true;
        }

        internal bool ShouldApproach(SurvivorEnemySnapshot enemy)
        {
            if(Model.Deaths.Contains(enemy.Id))return false;
            if(!Enemies.TryGetEnemyShape(enemy.ConfigId,out var shape)||shape==null||!Model.Enemies.TryGetValue(enemy.Id,out var state)||state.Warning)return false;
            return (Player.Position-enemy.Position).sqrMagnitude>shape.TriggerRange*shape.TriggerRange||
                shape.SpecialKind=="Caster"&&CasterShotBlocked(enemy.Position,Player.Position);
        }

        internal bool ApplyShieldDamage(int enemyId,string configId,int damage)
        {
            if(Enemies.TryAbsorbStatusShield(enemyId,damage))return true;
            if(!Enemies.TryGetEnemyShape(configId,out var shape)||shape.SpecialKind!="Shield")return false;
            var state=State(enemyId,shape);if(state.ShieldRemaining<=0)return false;
            state.ShieldRemaining=Math.Max(0,state.ShieldRemaining-damage);enemyView.SetSurvivorEnemyShield(enemyId,state.ShieldRemaining>0);return true;
        }

        internal void ProjectEnemy(SurvivorEnemySnapshot enemy)
        {
            if(!Enemies.TryGetEnemyShape(enemy.ConfigId,out var shape)||shape==null||string.IsNullOrEmpty(shape.SpecialKind)||shape.SpecialKind=="StatusAura")return;
            var state=State(enemy.Id,shape);var direction=state.Facing;
            if(shape.SpecialKind!="Shield"&&!state.Warning&&(Player.Position-enemy.Position).sqrMagnitude>.000001f)
                direction=(Player.Position-enemy.Position).normalized;
            if(shape.SpecialKind=="Shield")enemyView.SetSurvivorEnemyShield(enemy.Id,state.ShieldRemaining>0);
            enemyView.SetSurvivorEnemySpecial(enemy.Id,shape.SpecialKind,direction,state.Warning,
                state.Warning?Mathf.Clamp01(1-state.Remaining/shape.WindupSeconds):0,state.Target,shape.BlastRadius);
        }

        internal void RemoveEnemy(int id)=>Model.Enemies.Remove(id);

        /// <summary>驻守敌人开始回撤时结束正在准备的攻击，保留护盾和冷却。</summary>
        internal void CancelWindup(int id)
        {
            if (!Model.Enemies.TryGetValue(id, out var state)) return;
            state.Warning = false;
            state.Remaining = 0f;
        }

        internal void FlushDeaths()
        {
            foreach(int id in Model.Deaths)Enemies.DestroyWithoutRewards(id);
            Model.Deaths.Clear();
        }

        internal void AdvanceProjectiles(float dt)
        {
            for(int i=Model.Blasts.Count-1;i>=0;i--)
            {
                var blast=Model.Blasts[i];blast.Age+=dt;
                if(blast.Age>=BlastSeconds){enemyView.RemoveSurvivorEnemyBlast(blast.Id);Model.Blasts.RemoveAt(i);}
                else enemyView.SetSurvivorEnemyBlast(blast.Id,blast.Position,blast.Radius,blast.Age/BlastSeconds,config.MaxBlastEffects);
            }
            Model.ExpiredProjectiles.Clear();
            foreach(var projectile in Model.Projectiles.Values)
            {
                var segment=projectile.Velocity*Mathf.Min(dt,Mathf.Max(0,projectile.RemainingSeconds));
                float wall=HostileWallSweep(projectile.Position,segment);
                float hit=PlayerSweep(projectile.Position,segment,Player.Position,catalog.Rule.PlayerRadius);
                if(hit<wall&&hit<=1)
                {Player.TryApplyDamage(projectile.Damage,projectile.Position-projectile.Velocity);Model.ExpiredProjectiles.Add(projectile.Id);continue;}
                projectile.Position+=segment;projectile.RemainingSeconds-=dt;
                if(wall<=1||projectile.RemainingSeconds<=0){Model.ExpiredProjectiles.Add(projectile.Id);continue;}
                enemyView.SetSurvivorHostileProjectile(projectile.Id,projectile.Position,projectile.Velocity.normalized);
            }
            foreach(int id in Model.ExpiredProjectiles){Model.Projectiles.Remove(id);enemyView.RemoveSurvivorHostileProjectile(id);}
        }

        public void Stop()
        {
            foreach(int id in Model.Projectiles.Keys)enemyView?.RemoveSurvivorHostileProjectile(id);
            foreach(var blast in Model.Blasts)enemyView?.RemoveSurvivorEnemyBlast(blast.Id);
            Model.Clear();
        }

        private SurvivorEnemyAbilityModel.EnemyState State(int id,SurvivorEnemyDefinition shape)
            =>Model.For(id,shape?.ShieldDurability??0);

        private bool CasterShotBlocked(Vector2 from,Vector2 target)
            =>HostileWallSweep(from,target-from)<=1;

        private float HostileWallSweep(Vector2 from,Vector2 segment)
        {
            float first=float.PositiveInfinity;
            foreach(var obstacle in obstacles)
            {
                if(!obstacle.BlocksProjectiles)continue;float enter=0,exit=1;bool hit=true;
                for(int axis=0;axis<2;axis++)
                {
                    float origin=from[axis],speed=segment[axis],min=obstacle.Center[axis]-obstacle.HalfExtents[axis],max=obstacle.Center[axis]+obstacle.HalfExtents[axis];
                    if(Mathf.Abs(speed)<.0000001f){if(origin<min||origin>max){hit=false;break;}continue;}
                    float a=(min-origin)/speed,b=(max-origin)/speed;if(a>b){float swap=a;a=b;b=swap;}
                    enter=Mathf.Max(enter,a);exit=Mathf.Min(exit,b);if(enter>exit){hit=false;break;}
                }
                if(hit&&enter>=0&&enter<=1)first=Mathf.Min(first,enter);
            }
            return first;
        }

        private static float PlayerSweep(Vector2 from,Vector2 segment,Vector2 center,float radius)
        {
            var offset=from-center;float c=offset.sqrMagnitude-radius*radius;if(c<=0)return 0;
            float a=segment.sqrMagnitude;if(a<=.0000001f)return float.PositiveInfinity;
            float b=Vector2.Dot(offset,segment),disc=b*b-a*c;if(disc<0)return float.PositiveInfinity;
            float t=(-b-Mathf.Sqrt(disc))/a;return t>=0&&t<=1?t:float.PositiveInfinity;
        }
    }
}
