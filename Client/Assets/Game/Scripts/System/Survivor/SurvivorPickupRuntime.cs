using System;
using System.Collections.Generic;
using System.Linq;
using FirepowerLoop.Arcade;
using UnityEngine;

namespace Game
{
    /// <summary>由战斗系统按既有阶段推进的拾取运行模块；不注册独立逐帧回调。</summary>
    internal sealed class SurvivorPickupRuntime
    {
        /// <summary>经验掉落和金币掉落共享显示预算，但仍分别保存。</summary>
        private readonly Dictionary<int,(Vector2 Position,long Experience)> drops=new();
        private readonly Dictionary<int,Vector2> goldDrops=new();
        /// <summary>快照字典键时复用缓冲区，避免每帧产生数组。</summary>
        private readonly List<int> experienceDropIds=new();
        private readonly List<int> goldDropIds=new();
        /// <summary>两类死亡掉落各自保留随机流，互不改变概率序列。</summary>
        private readonly System.Random experienceRandom=new System.Random();
        private readonly System.Random goldRandom=new System.Random();
        private SurvivorConfiguration config;
        private ArcadeConfigCatalogDefinition catalog;
        /// <summary>全域回收只授予触发时已经存在的金币掉落。</summary>
        private double globalPickupInterval,nextGlobalPickup;
        private int globalGoldThroughId;
        private float goldRetryRemaining;
        private ArcadeDropDefinition goldVisual;

        /// <summary>绑定本局权威规则；同一配置不重复构造表现定义。</summary>
        public void Configure(SurvivorConfiguration configuration,ArcadeConfigCatalogDefinition arcadeCatalog)
        {
            if(ReferenceEquals(config,configuration)&&ReferenceEquals(catalog,arcadeCatalog))return;
            config=configuration;catalog=arcadeCatalog;
            var source=catalog.Drops.Single(d=>d.Id=="arcade.drop.gold.small");
            goldVisual=new ArcadeDropDefinition(source.Id,source.MinArena,source.MaxArena,source.Weight,source.Kind,
                source.ProductId,source.VisualPrefabAddress,1,0,0);
        }

        /// <summary>新局重置金币失败冷却，不替换两个随机流或已分配容器。</summary>
        public void BeginRun()=>goldRetryRemaining=0;

        /// <summary>退出时释放本局掉落和计时，保留容器及其容量。</summary>
        public void Stop()
        {
            drops.Clear();goldDrops.Clear();experienceDropIds.Clear();goldDropIds.Clear();
            globalPickupInterval=nextGlobalPickup=0;globalGoldThroughId=0;goldRetryRemaining=0;
        }

        /// <summary>记录选中全域回收强化时的触发时刻。</summary>
        public void ActivateGlobalPickup(double elapsed,double interval)
        {
            globalPickupInterval=interval;nextGlobalPickup=elapsed+globalPickupInterval;
        }

        /// <summary>推进全域回收时钟，并固定本次可全域回收的金币编号边界。</summary>
        public bool AdvanceGlobalPickup(double elapsed,int currentIdentity)
        {
            bool collectAll=globalPickupInterval>0&&elapsed>=nextGlobalPickup;
            if(collectAll){nextGlobalPickup+=globalPickupInterval;globalGoldThroughId=currentIdentity;}
            return collectAll;
        }

        /// <summary>按独立随机流决定经验掉落，并沿用满预算合并规则。</summary>
        public void TryDropExperience(Vector2 position,ref int identity)
        {
            if(SurvivorCombatRules.ShouldDropExperience(config.ExperienceDropChance,
                Math.Min((float)experienceRandom.NextDouble(),.99999994f)))AddExperienceDrop(position,ref identity);
        }

        /// <summary>敌人强度概率封顶后乘幸存者独立倍率，成功创建一份金币。</summary>
        public void TryDropGold(Vector2 position,int birthHealth,int damage,bool missionMode,ref int identity)
        {
            if(missionMode||goldDrops.Count>=config.MaxDrops)return;
            var rule=catalog.Rule;
            if(goldRandom.NextDouble()>=ArcadeEnemyDropRules.Chance(rule.DropChance,birthHealth,damage,
                rule.EnemyDropHealthUnit,rule.EnemyDropDamageUnit,rule.EnemyDropMaxChance)*config.GoldDropMultiplier)return;
            goldDrops.Add(++identity,position);
        }

        /// <summary>按旧字典顺序复制经验 ID 后拾取，安全处理移除操作。</summary>
        public void TickExperienceDrops(bool collectAll,Vector2 player,double pickupRadius,
            SurvivorRunState state,ISurvivorCombatViewPort view)
        {
            experienceDropIds.Clear();
            foreach(var id in drops.Keys)experienceDropIds.Add(id);
            for(int i=0;i<experienceDropIds.Count;i++)
            {
                int id=experienceDropIds[i];
                if(!drops.TryGetValue(id,out var drop))continue;
                if(!collectAll&&Vector2.Distance(player,drop.Position)>pickupRadius)continue;
                state.AddExperience(drop.Experience);drops.Remove(id);view.RemoveDrop(id);
            }
        }

        /// <summary>保存成功才移除金币；失败保留现场并按原冷却重试。</summary>
        public bool TickGold(float dt,Vector2 player,double pickupRadius,bool missionMode,
            SurvivorEconomySystem economy,ISurvivorCombatViewPort view,out string error)
        {
            error=null;
            if(missionMode)return false;
            bool collected=false;
            goldRetryRemaining=Math.Max(0,goldRetryRemaining-dt);
            goldDropIds.Clear();
            foreach(var id in goldDrops.Keys)goldDropIds.Add(id);
            for(int i=0;i<goldDropIds.Count;i++)
            {
                int id=goldDropIds[i];
                if(!goldDrops.TryGetValue(id,out var position))continue;
                if(view.IsSurvivorPointVisible(position))view.SetDrop(id,goldVisual,position);
                else view.RemoveDrop(id);
                if(goldRetryRemaining>0||(id>globalGoldThroughId&&Vector2.Distance(player,position)>pickupRadius))continue;
                if(!economy.TryCollectRunGold(out _,out error)){goldRetryRemaining=2;return collected;}
                collected=true;goldDrops.Remove(id);view.RemoveDrop(id);view.PlaySurvivorGoldPickup(1,position);
            }
            return collected;
        }

        /// <summary>全域或近距离收集时只移除规则实体，不改变拾取视觉配置。</summary>
        public void AddExperienceDrop(Vector2 position,ref int identity)
        {
            int existing=0;
            // Vector2的==带距离容差，必须使用Equals，不能合并旁边的不同落点。
            foreach(var pair in drops)if(pair.Value.Position.Equals(position)){existing=pair.Key;break;}
            if(existing==0&&drops.Count<config.MaxDrops)
            {
                drops.Add(++identity,(position,config.ExperiencePerKill));return;
            }
            if(existing==0)existing=drops.OrderBy(x=>(x.Value.Position-position).sqrMagnitude).First().Key;
            var drop=drops[existing];
            drops[existing]=(drop.Position,Math.Min(long.MaxValue-config.ExperiencePerKill,drop.Experience)+config.ExperiencePerKill);
        }

        /// <summary>将仍存活的经验实体投影到可见区域。</summary>
        public void PresentExperienceDrops(ISurvivorCombatViewPort view,string visualAddress)
        {
            foreach(var drop in drops)
                if(view.IsSurvivorPointVisible(drop.Value.Position))
                    view.SetExperienceDrop(drop.Key,visualAddress,drop.Value.Position,drop.Value.Experience);
                else view.RemoveDrop(drop.Key);
        }
    }
}
