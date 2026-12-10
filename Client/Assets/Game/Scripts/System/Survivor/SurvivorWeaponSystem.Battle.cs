using System;
using FirepowerLoop.Arcade;
using UnityEngine;

namespace Game
{
    public sealed partial class SurvivorWeaponSystem
    {
        /// <summary>步枪射线攻击范围随昼夜切换，和玩家照明共用同一规则。</summary>
        private float CurrentAimRange=>SurvivorDayNightRules.Range(config.AimRange,config.NightAimRange,Model.State.ElapsedSeconds);

        /// <summary>唯一战斗帧在既有时钟位置推进步枪冷却。</summary>
        internal void AdvanceFrameClock(float deltaTime)=>fireClock-=deltaTime;

        /// <summary>按原子武器顺序推进，不注册自己的 LifeCycle 更新。</summary>
        internal void Tick(float deltaTime,Vector2 moveInput)
        {
            AdvanceModifierEffects(deltaTime);
            AdvanceRifleReload(deltaTime);
            Fire(moveInput);
            TickDrone(deltaTime);
            TickMolotov(deltaTime);
            TickSlimeBottle(deltaTime);
            TickSupport(deltaTime);
            AdvanceBullets(deltaTime);
        }

        /// <summary>将本帧武器实体投影给表现端口，规则状态继续留在 Weapon Model。</summary>
        internal void PresentProjectiles()
        {
            foreach(var bullet in bullets.Values)
            {
                if(bullet.SourceWeaponId=="survivor.drone")
                    view.SetDroneProjectile(bullet.Id,bullet.Position,bullet.Velocity.normalized,weapon.ProjectileVisualResourceName,droneVisual.VisualOffset.y);
                else view.SetProjectile(bullet.Id,false,bullet.Position,bullet.Velocity.normalized,weapon.ProjectileVisualResourceName,!IsSplitProjectile(bullet.Id));
            }
        }

        /// <summary>计算当前强化总加成，供武器发射时冻结实际数值。</summary>
        private double Bonus(string kind)
        {
            double value=0;
            for(int i=0;i<config.Upgrades.Count;i++)
                if(config.Upgrades[i].Kind==kind)value+=config.Upgrades[i].BonusAtLevel(Model.State.UpgradeLevel(i+1));
            return value;
        }

        /// <summary>敌人可见且无遮挡时步枪才自动发射，沿用最近目标和编号打平规则。</summary>
        private void Fire(Vector2 moveInput)
        {
            if(fireClock>0){UpdateFacingBetweenRifleShots(moveInput);return;}
            var level=config.WeaponLevel("Rifle",Model.Loadout.LevelOf("Rifle"));
            float range=Mathf.Min(CurrentAimRange,level.Range);
            EnemyOwner.QueryTargets(player,range,targetCandidates);
            int target=0;float nearest=range*range;
            foreach(int id in targetCandidates)
            {
                if(!EnemyOwner.TryGetTarget(id,out var enemy)||enemy.Health<=0)continue;
                float distance=(enemy.Position-player).sqrMagnitude;
                if(distance>nearest||!CanSeeTarget(enemy.Position)||Blocked(player,enemy.Position)||!EnemyOwner.CanAimGroundBody(id,player,.75f))continue;
                if(distance==nearest&&target!=0&&id>target)continue;
                target=id;nearest=distance;
            }
            EnsureRifleMagazine();
            if(target==0||Model.RifleReloadRemaining>0||Model.RifleRounds<=0||!CanFirePrimary())
            {FaceMovementWhenNotFiring(moveInput);return;}
            rifleFacingTarget=target;
            if(!EnemyOwner.TryGetTarget(target,out var selected))return;
            var aim=selected.Position-player;
            if(aim.sqrMagnitude>.0001f)facing=aim.normalized;
            fireClock=level.FireIntervalSeconds/(float)(1+Bonus("FireRate"));
            ShootRifleVolley(level);view.SetPlayerFireSequence(++fireSequence,fireClock);
        }

        /// <summary>冷却中只检查上次目标；失效后立即恢复移动朝向。</summary>
        private void UpdateFacingBetweenRifleShots(Vector2 moveInput)
        {
            if(rifleFacingTarget!=0&&Model.RifleReloadRemaining<=0&&Model.RifleRounds>0&&
                EnemyOwner.TryGetTarget(rifleFacingTarget,out var enemy)&&enemy.Health>0)
            {
                float range=Mathf.Min(CurrentAimRange,config.WeaponLevel("Rifle",Model.Loadout.LevelOf("Rifle")).Range);
                var direction=enemy.Position-player;
                if(direction.sqrMagnitude<=range*range&&CanSeeTarget(enemy.Position)&&!Blocked(player,enemy.Position)&&
                    EnemyOwner.CanAimGroundBody(rifleFacingTarget,player,.75f))
                {
                    if(direction.sqrMagnitude>.0001f)facing=direction.normalized;
                    return;
                }
            }
            FaceMovementWhenNotFiring(moveInput);
        }

        /// <summary>无有效射击时跟随移动输入，松开后保留最后朝向。</summary>
        private void FaceMovementWhenNotFiring(Vector2 moveInput)
        {
            rifleFacingTarget=0;
            if(moveInput.sqrMagnitude>.0001f)facing=moveInput.normalized;
        }

        /// <summary>常驻无人机优先保护玩家附近目标；暂停及结算由编排系统冻结调用。</summary>
        private void TickDrone(float dt)
        {
            int levelNumber=Model.Loadout?.LevelOf("Drone")??0;
            if(levelNumber==0)return;
            EnemyOwner.EnsureHordeSpatial();
            var level=config.WeaponLevel("Drone",levelNumber);droneFireClock-=dt;
            dronePosition=Vector2.Lerp(dronePosition,player+new Vector2(catalog.Rule.Drone.OffsetX,catalog.Rule.Drone.OffsetZ),1-Mathf.Exp(-12*dt));
            if(Model.DroneFlameUpgraded)
            {
                TickDroneFlame(dt,level,Model.DroneFlameUpgrade);
                view.SetDrone(1,droneVisual,dronePosition,droneFacing,(int)ArcadeDronePhase.Following,1);
                view.SetDroneFlame(true,dronePosition,droneFacing,droneFlameEmitting,dt);
                return;
            }
            EnemyOwner.QueryTargets(dronePosition,level.Range,targetCandidates);
            int targetId=0;float nearest=float.MaxValue;
            foreach(int id in targetCandidates)
            {
                if(!EnemyOwner.TryGetTarget(id,out var enemy)||enemy.Health<=0||!CanSeeTarget(enemy.Position)||
                    Blocked(dronePosition,enemy.Position)||!EnemyOwner.CanAimGroundBody(id,dronePosition,droneVisual.VisualOffset.y))continue;
                float distance=(enemy.Position-player).sqrMagnitude;
                if(distance<nearest||(distance==nearest&&(targetId==0||id<targetId))){targetId=id;nearest=distance;}
            }
            if(targetId!=0&&EnemyOwner.TryGetTarget(targetId,out var target))
            {
                droneFacing=(target.Position-dronePosition).normalized;
                if(droneFireClock<=0&&CanFirePrimary())
                {Shoot(dronePosition,droneFacing,level,"Drone");droneFireClock=level.FireIntervalSeconds/(float)(1+Bonus("FireRate"));}
            }
            view.SetDrone(1,droneVisual,dronePosition,droneFacing,(int)ArcadeDronePhase.Following,1);
        }

        /// <summary>全部武器共享弹丸预算，伤害、寿命和来源在发射时冻结。</summary>
        private void Shoot(Vector2 origin,Vector2 direction,SurvivorWeaponLevelDefinition level,string kind)
        {
            var bullet=new ArcadeProjectileRuntime
            {
                Id=Model.NextEntityId(),Position=origin,Velocity=direction*level.ProjectileSpeed,
                Damage=(int)Math.Min(int.MaxValue,level.Damage*(1+Bonus("Damage"))),
                RemainingSeconds=level.ProjectileLifetimeSeconds,
                SourceWeaponId=kind=="Drone"?"survivor.drone":config.WeaponId
            };
            bullets.Add(bullet.Id,bullet);SnapshotModifiers(bullet,kind);
        }

        /// <summary>沿用既有逐点扫描与包含端点的墙体阻挡规则。</summary>
        private bool Blocked(Vector2 from,Vector2 to)
        {
            int steps=Math.Max(1,Mathf.CeilToInt(Vector2.Distance(from,to)/.1f));
            var sampledEnd=Vector2.Lerp(from,to,1f);
            float minX=Mathf.Min(from.x,Mathf.Min(to.x,sampledEnd.x));
            float maxX=Mathf.Max(from.x,Mathf.Max(to.x,sampledEnd.x));
            float minY=Mathf.Min(from.y,Mathf.Min(to.y,sampledEnd.y));
            float maxY=Mathf.Max(from.y,Mathf.Max(to.y,sampledEnd.y));
            foreach(var obstacle in obstacles)
            {
                if(!obstacle.BlocksProjectiles)continue;
                if((minX>obstacle.Center.x&&Mathf.Abs(minX-obstacle.Center.x)>obstacle.HalfExtents.x)||
                    (maxX<obstacle.Center.x&&Mathf.Abs(maxX-obstacle.Center.x)>obstacle.HalfExtents.x)||
                    (minY>obstacle.Center.y&&Mathf.Abs(minY-obstacle.Center.y)>obstacle.HalfExtents.y)||
                    (maxY<obstacle.Center.y&&Mathf.Abs(maxY-obstacle.Center.y)>obstacle.HalfExtents.y))continue;
                for(int i=0;i<=steps;i++)
                {
                    var point=Vector2.Lerp(from,to,(float)i/steps);
                    if(Mathf.Abs(point.x-obstacle.Center.x)<=obstacle.HalfExtents.x&&
                        Mathf.Abs(point.y-obstacle.Center.y)<=obstacle.HalfExtents.y)return true;
                }
            }
            return false;
        }

        /// <summary>自动索敌需同时满足视锥与人物视线可达。</summary>
        private bool CanSeeTarget(Vector2 position)=>view.IsArenaTargetVisible(position)&&view.IsSurvivorPointVisible(position);
        /// <summary>敌人和在途弹丸需留在玩家当前亮区。</summary>
        private bool InsidePlayerVisibility(Vector2 position)=>(position-player).sqrMagnitude<=CurrentAimRange*CurrentAimRange;
        /// <summary>弹丸推进延续改装命中事务。</summary>
        private void AdvanceBullets(float dt)=>AdvanceModifierBullets(dt);
    }
}
