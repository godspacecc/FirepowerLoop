using System.Collections.Generic;
using FirepowerLoop.Arcade;
using UnityEngine;

namespace Game
{
    public sealed partial class SurvivorWeaponSystem
    {
        /// <summary>落点预警和垂直下降共用领域时钟，暂停时表现不自行推进。</summary>
        public const float MissileWarningSeconds=.75f, MissileDescentSeconds=.9f;
        private const int MissileSampleBudget=12;

        /// <summary>只在活动战斗帧搜索敌群，成功锁定才进入独立冷却。</summary>
        private void TickSupport(float dt)
        {
            Model.RocketClock=Mathf.Max(0,Model.RocketClock-dt);
            missileRetry-=dt;
            if(armedMissile!=null)
            {
                missileAge+=dt;
                if(missileAge>=MissileWarningSeconds+MissileDescentSeconds)ExplodeMissile();
                else view.SetMissileStrike(missileImpact,armedMissile.AreaRadius,missileAge,true);
            }
            int level=Model.Loadout?.LevelOf("RocketSupport")??0;
            if(level==0 || armedMissile!=null || Model.RocketClock>0 || missileRetry>0)return;
            missileRetry=.2f;
            var definition=config.WeaponLevel("RocketSupport",level);
            if(!TryLockMissile(definition,out var impact))return;
            missileImpact=impact;
            armedMissile=definition;
            missileAge=0;
            Model.RocketClock=Model.RocketInterval=definition.FireIntervalSeconds;
            view.SetMissileStrike(missileImpact,definition.AreaRadius,0,true);
        }

        /// <summary>在可见局部敌群中轮换有限候选，按实际爆炸可波及的身体数评分。</summary>
        private bool TryLockMissile(SurvivorWeaponLevelDefinition definition,out Vector2 impact)
        {
            impact=default;
            EnemyOwner.EnsureHordeSpatial();
            float lockRange=Mathf.Min(CurrentAimRange,definition.Range);
            EnemyOwner.QueryTargets(player,lockRange,missileTargets);
            int bestCount=1,sampled=0;
            float bestDistance=float.PositiveInfinity;
            for(int i=0;i<missileTargets.Count;i++)
            {
                int index=(missileSearchOffset+i)%missileTargets.Count;
                if(!EnemyOwner.TryGetTarget(missileTargets[index],out var candidate) || candidate.Health<=0 ||
                    !CanSeeTarget(candidate.Position) || !EnemyOwner.CanAimGroundBody(candidate.Id,candidate.Position,.75f))continue;
                if(sampled++>=MissileSampleBudget){missileSearchOffset=index;break;}
                var center=candidate.Position;
                EnemyOwner.QueryTargets(center,definition.AreaRadius,missileNeighbors);
                int count=0;
                foreach(int id in missileNeighbors)
                    if(MissileCanHit(id,center,out var neighbor) && (neighbor.Position-player).sqrMagnitude<=lockRange*lockRange &&
                        CanSeeTarget(neighbor.Position))count++;
                float distance=(center-player).sqrMagnitude;
                if(count<2 || count<bestCount || count==bestCount && distance>=bestDistance)continue;
                impact=center;bestCount=count;bestDistance=distance;
            }
            return bestCount>=2;
        }

        /// <summary>爆炸只检查落点到身体的遮挡，玩家与敌群之间的墙不会阻挡垂直空袭。</summary>
        private bool MissileCanHit(int id,Vector2 center,out SurvivorEnemySnapshot enemy)
        {
            return EnemyOwner.TryGetTarget(id,out enemy) && enemy.Health>0 &&
                !ProjectileWallBetween(center,enemy.Position) && EnemyOwner.CanAimGroundBody(id,center,.75f);
        }

        /// <summary>连续线段检测爆炸波与实体墙体的相交，薄墙也能挡住范围伤害。</summary>
        private bool ProjectileWallBetween(Vector2 center,Vector2 target)
        {
            foreach(var obstacle in obstacles)
            {
                if(!obstacle.BlocksProjectiles)continue;
                var wall=new ArcadeLayoutObstacle(obstacle.Center.x,obstacle.Center.y,obstacle.HalfExtents.x,obstacle.HalfExtents.y);
                if(ArcadeOutsideRouteRules.Intersects(center.x,center.y,target.x,target.y,wall,0))return true;
            }
            return false;
        }

        /// <summary>按爆炸瞬间的实际位置结算，离开标记范围的敌人能够避开导弹。</summary>
        private void ExplodeMissile()
        {
            var level=armedMissile;
            armedMissile=null;
            view.SetMissileStrike(missileImpact,level.AreaRadius,MissileWarningSeconds+MissileDescentSeconds,false);
            EnemyOwner.EnsureHordeSpatial();
            EnemyOwner.QueryTargets(missileImpact,level.AreaRadius,missileNeighbors);
            foreach(int id in missileNeighbors)
                if(MissileCanHit(id,missileImpact,out var enemy))EnemyOwner.ApplyDamage(enemy.Id,level.Damage,missileImpact);
            view.PlayProjectileExplosion(missileImpact,level.AreaRadius);
        }

        /// <summary>退出时取消已预警的空袭，清空锁点、搜索轮次及道具冷却。</summary>
        private void ClearSupport()
        {
            if(armedMissile!=null)view?.SetMissileStrike(missileImpact,armedMissile.AreaRadius,missileAge,false);
            armedMissile=null;missileImpact=default;
            missileAge=missileRetry=0;missileSearchOffset=0;
            Model.RocketClock=Model.RocketInterval=0;
        }
    }
}
