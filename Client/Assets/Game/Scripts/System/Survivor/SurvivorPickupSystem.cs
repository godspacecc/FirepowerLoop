using System;
using System.Collections.Generic;
using System.Linq;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>掉落物管理，负责生成和更新经验、金币掉落并处理拾取结果。</summary>
    public sealed class SurvivorPickupSystem : AbstractSystem
    {
        /// <summary>两类死亡掉落各自保留随机流，互不改变概率序列。</summary>
        private readonly System.Random experienceRandom=new System.Random();
        private readonly System.Random goldRandom=new System.Random();
        private SurvivorConfiguration config;
        private ArcadeConfigCatalogDefinition catalog;
        /// <summary>全域回收只授予触发时已经存在的金币掉落。</summary>
        private ArcadeDropDefinition goldVisual;

        private SurvivorPickupModel Model=>this.GetModel<SurvivorPickupModel>();
        private SurvivorModel RunModel=>this.GetModel<SurvivorModel>();

        private IUnRegister defeatedEvent;
        protected override void OnInit()=>defeatedEvent=this.RegisterEvent<SurvivorEnemyDefeatedEvent>(OnEnemyDefeated);
        protected override void OnDeinit(){defeatedEvent?.UnRegister();Stop();}

        /// <summary>只根据敌人被击败时的数据生成金币和经验，不直接访问敌人。</summary>
        private void OnEnemyDefeated(SurvivorEnemyDefeatedEvent evt)
        {
            if (this.GetModel<DefenseRunModel>()?.Active == true) return;
            TryDropGold(evt.Position,evt.BirthHealth,evt.Damage);
            TryDropExperience(evt.Position);
        }

        /// <summary>设置本局掉落规则；相同配置不会重复准备掉落显示内容。</summary>
        public void Configure(SurvivorConfiguration configuration,ArcadeConfigCatalogDefinition arcadeCatalog)
        {
            if(ReferenceEquals(config,configuration)&&ReferenceEquals(catalog,arcadeCatalog))return;
            config=configuration;catalog=arcadeCatalog;
            var source=catalog.Drops.Single(d=>d.Id=="arcade.drop.gold.small");
            goldVisual=new ArcadeDropDefinition(source.Id,source.MinArena,source.MaxArena,source.Weight,source.Kind,
                source.ProductId,source.VisualPrefabAddress,1,0,0);
        }

        /// <summary>新局重置金币失败冷却，不替换两个随机流或已分配容器。</summary>
        public void BeginRun()=>Model.GoldRetryRemaining=0;

        /// <summary>退出时释放本局掉落和计时，保留容器及其容量。</summary>
        public void Stop()
        {
            Model.Drops.Clear();Model.GoldDrops.Clear();Model.ExperienceDropIds.Clear();Model.GoldDropIds.Clear();
            Model.GlobalPickupInterval=Model.NextGlobalPickup=0;Model.GlobalGoldThroughId=0;Model.GoldRetryRemaining=0;
        }

        /// <summary>记录选中全域回收强化时的触发时刻。</summary>
        public void ActivateGlobalPickup(double elapsed,double interval)
        {
            Model.GlobalPickupInterval=interval;Model.NextGlobalPickup=elapsed+Model.GlobalPickupInterval;
        }

        /// <summary>推进全域回收时钟，并固定本次可全域回收的金币编号边界。</summary>
        public bool AdvanceGlobalPickup(double elapsed,int currentIdentity)
        {
            bool collectAll=Model.GlobalPickupInterval>0&&elapsed>=Model.NextGlobalPickup;
            if(collectAll){Model.NextGlobalPickup+=Model.GlobalPickupInterval;Model.GlobalGoldThroughId=currentIdentity;}
            return collectAll;
        }

        /// <summary>按独立随机流决定经验掉落，并沿用满预算合并规则。</summary>
        public void TryDropExperience(Vector2 position)
        {
            if(SurvivorCombatRules.ShouldDropExperience(config.ExperienceDropChance,
                Math.Min((float)experienceRandom.NextDouble(),.99999994f)))AddExperienceDrop(position);
        }

        /// <summary>敌人强度概率封顶后乘幸存者独立倍率，成功创建一份金币。</summary>
        public void TryDropGold(Vector2 position,int birthHealth,int damage)
        {
            if(Model.GoldDrops.Count>=config.MaxDrops)return;
            var rule=catalog.Rule;
            if(goldRandom.NextDouble()>=ArcadeEnemyDropRules.Chance(rule.DropChance,birthHealth,damage,
                rule.EnemyDropHealthUnit,rule.EnemyDropDamageUnit,rule.EnemyDropMaxChance)*config.GoldDropMultiplier)return;
            Model.GoldDrops.Add(RunModel.NextEntityId(),position);
        }

        /// <summary>按旧字典顺序复制经验 ID 后拾取，安全处理移除操作。</summary>
        public void TickExperienceDrops(bool collectAll,Vector2 player,double pickupRadius,
            SurvivorRunState state,ISurvivorPickupFeedbackPresentationPort view)
        {
            Model.ExperienceDropIds.Clear();
            foreach(var id in Model.Drops.Keys)Model.ExperienceDropIds.Add(id);
            for(int i=0;i<Model.ExperienceDropIds.Count;i++)
            {
                int id=Model.ExperienceDropIds[i];
                if(!Model.Drops.TryGetValue(id,out var drop))continue;
                if(!collectAll&&Vector2.Distance(player,drop.Position)>pickupRadius)continue;
                state.AddExperience(drop.Experience);Model.Drops.Remove(id);view.RemoveDrop(id);
            }
        }

        /// <summary>金币保存成功后才移除掉落；保存失败时保留金币并稍后重试。</summary>
        public bool TickGold(float dt,Vector2 player,double pickupRadius,
            SurvivorEconomySystem economy,ISurvivorPickupFeedbackPresentationPort view,
            ISurvivorArenaPresentationPort arenaView,out string error)
        {
            error=null;
            bool collected=false;
            Model.GoldRetryRemaining=Math.Max(0,Model.GoldRetryRemaining-dt);
            Model.GoldDropIds.Clear();
            foreach(var id in Model.GoldDrops.Keys)Model.GoldDropIds.Add(id);
            for(int i=0;i<Model.GoldDropIds.Count;i++)
            {
                int id=Model.GoldDropIds[i];
                if(!Model.GoldDrops.TryGetValue(id,out var position))continue;
                if(arenaView.IsSurvivorPointVisible(position))view.SetDrop(id,goldVisual,position);
                else view.RemoveDrop(id);
                if(Model.GoldRetryRemaining>0||(id>Model.GlobalGoldThroughId&&Vector2.Distance(player,position)>pickupRadius))continue;
                if(!economy.TryCollectRunGold(out _,out _,out _)){Model.GoldRetryRemaining=2;return collected;}
                collected=true;Model.GoldDrops.Remove(id);view.RemoveDrop(id);view.PlaySurvivorGoldPickup(1,position);
            }
            return collected;
        }

        /// <summary>全域或近距离收集时只移除规则实体，不改变拾取视觉配置。</summary>
        public void AddExperienceDrop(Vector2 position)
        {
            int existing=0;
            // Vector2的==带距离容差，必须使用Equals，不能合并旁边的不同落点。
            foreach(var pair in Model.Drops)if(pair.Value.Position.Equals(position)){existing=pair.Key;break;}
            if(existing==0&&Model.Drops.Count<config.MaxDrops)
            {
                Model.Drops.Add(RunModel.NextEntityId(),(position,config.ExperiencePerKill));return;
            }
            if(existing==0)existing=Model.Drops.OrderBy(x=>(x.Value.Position-position).sqrMagnitude).First().Key;
            var drop=Model.Drops[existing];
            Model.Drops[existing]=(drop.Position,Math.Min(long.MaxValue-config.ExperiencePerKill,drop.Experience)+config.ExperiencePerKill);
        }

        /// <summary>显示当前还在场上的经验掉落物。</summary>
        public void PresentExperienceDrops(ISurvivorPickupFeedbackPresentationPort view,
            ISurvivorArenaPresentationPort arenaView,string visualAddress)
        {
            foreach(var drop in Model.Drops)
                if(arenaView.IsSurvivorPointVisible(drop.Value.Position))
                    view.SetExperienceDrop(drop.Key,visualAddress,drop.Value.Position,drop.Value.Experience);
                else view.RemoveDrop(drop.Key);
        }
    }
}
