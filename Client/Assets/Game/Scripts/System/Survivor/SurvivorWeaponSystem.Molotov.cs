using System;
using System.Collections.Generic;
using FirepowerLoop.Arcade;
using UnityEngine;
using MolotovFlight=Game.SurvivorWeaponModel.MolotovFlight;
using MolotovZone=Game.SurvivorWeaponModel.MolotovZone;
namespace Game
{
    public sealed partial class SurvivorWeaponSystem
    {
        /// <summary>本局燃烧弹及火区独立预算；不占步枪弹丸预算。</summary>
        private const int MolotovFlightBudget=2, MolotovZoneBudget=4;
        /// <summary>每秒四次范围结算，余数按火区与敌人保存，避免低伤害截断。</summary>
        private const float MolotovDamageStep=.25f;
        /// <summary>暂停由主Tick入口阻断；冷却固定，不继承步枪射速、弹头或弹夹。</summary>
        private void TickMolotov(float dt)
        {
            molotovClock=Mathf.Max(0,molotovClock-dt);
            Model.MolotovCooldownRemaining=molotovClock;
            for(int i=molotovZones.Count-1;i>=0;i--)AdvanceMolotovZone(molotovZones[i],dt);
            for(int i=molotovFlights.Count-1;i>=0;i--)
            {
                var f=molotovFlights[i];f.Age+=dt;float duration=f.Level.ProjectileLifetimeSeconds;
                if(f.Age>=duration)
                {
                    view.SetSurvivorMolotov(f.Id,f.Target,0,0,false);molotovFlights.RemoveAt(i);
                    if(molotovZones.Count<MolotovZoneBudget){var z=new MolotovZone{Id=f.Id,Position=f.Target,Level=f.Level};molotovZones.Add(z);AdvanceMolotovZone(z,f.Age-duration);}
                }
                else ProjectMolotov(f);
            }
            int number=Model.Loadout?.LevelOf("Molotov")??0;
            if(number==0||molotovClock>0||molotovFlights.Count>=MolotovFlightBudget||molotovZones.Count+molotovFlights.Count>=MolotovZoneBudget)return;
            EnemyOwner.EnsureHordeSpatial();var level=config.WeaponLevel("Molotov",number);
            float range=Mathf.Min(CurrentAimRange,level.Range),nearest=range*range;SurvivorEnemySnapshot target=default;bool found=false;
            EnemyOwner.QueryTargets(player,range,molotovCandidates);
            foreach(int id in molotovCandidates)
            {
                if(!EnemyOwner.TryGetTarget(id,out var e)||e.Health<=0||!CanSeeTarget(e.Position)||Blocked(player,e.Position)||!EnemyOwner.CanAimGroundBody(id,player,.75f))continue;
                float distance=(e.Position-player).sqrMagnitude;
                if(distance>nearest||(distance==nearest&&found&&id>target.Id))continue;
                nearest=distance;target=e;found=true;
            }
            if(!found)return;
            var flight=new MolotovFlight{Id=Model.NextEntityId(),Origin=player,Target=target.Position,Level=level};molotovFlights.Add(flight);molotovClock=level.FireIntervalSeconds;
            Model.MolotovCooldownRemaining=Model.MolotovCooldownDuration=molotovClock;ProjectMolotov(flight);
        }
        /// <summary>抛物线只投影显示，落点由领域冻结，不产生物理碰撞伤害。</summary>
        private void ProjectMolotov(MolotovFlight f)
        {float t=f.Age/f.Level.ProjectileLifetimeSeconds;view.SetSurvivorMolotov(f.Id,Vector2.Lerp(f.Origin,f.Target,t),.8f*(1-t)+4*t*(1-t),t*540,true);}
        /// <summary>只查询火区邻近网格，所有击杀统一走既有死亡事务。</summary>
        private void AdvanceMolotovZone(MolotovZone z,float dt)
        {
            z.Age=Mathf.Min(z.Level.AreaDurationSeconds,z.Age+dt);
            EnemyOwner.EnsureHordeSpatial();
            while(z.Settled+MolotovDamageStep<=z.Age+.00001f)
            {
                z.Settled+=MolotovDamageStep;EnemyOwner.QueryTargets(z.Position,z.Level.AreaRadius,molotovCandidates);
                foreach(int id in molotovCandidates)
                {
                    if(!EnemyOwner.TryGetTarget(id,out var e)||e.Health<=0||(e.Position-z.Position).sqrMagnitude>z.Level.AreaRadius*z.Level.AreaRadius||Blocked(z.Position,e.Position)||!EnemyOwner.CanAimGroundBody(id,z.Position,.75f))continue;
                    z.Fractions.TryGetValue(id,out float fraction);float amount=fraction+z.Level.Damage*MolotovDamageStep;int damage=(int)amount;
                    EnemyOwner.ApplyDamage(e.Id,damage);if(EnemyOwner.ContainsEnemy(id))z.Fractions[id]=amount-damage;else z.Fractions.Remove(id);
                }
            }
            bool active=z.Age<z.Level.AreaDurationSeconds;
            view.SetSurvivorFireZone(z.Id,z.Position,z.Level.AreaRadius,z.Age,active);
            if(!active)molotovZones.Remove(z);
        }
        /// <summary>退出、重开和销毁明确回收在途瓶子与火区。</summary>
        private void ClearMolotov()
        {
            foreach(var f in molotovFlights)view?.SetSurvivorMolotov(f.Id,f.Target,0,0,false);
            foreach(var z in molotovZones)view?.SetSurvivorFireZone(z.Id,z.Position,z.Level.AreaRadius,z.Age,false);
            molotovFlights.Clear();molotovZones.Clear();molotovClock=0;
            Model.MolotovCooldownRemaining=Model.MolotovCooldownDuration=0;
        }
    }
}
