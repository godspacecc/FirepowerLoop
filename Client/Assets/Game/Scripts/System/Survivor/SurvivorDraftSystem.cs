using System;
using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;

namespace Game
{
    /// <summary>候选生成、加权抽取、刷新与提交版本；不执行强化效果。</summary>
    public sealed class SurvivorDraftSystem : AbstractSystem
    {
        private SurvivorConfiguration config;
        private int runSeed;
        private SurvivorDraftModel Model=>this.GetModel<SurvivorDraftModel>();
        private SurvivorModel Survivor=>this.GetModel<SurvivorModel>();
        private SurvivorUpgradeSystem PlayerUpgrades=>this.GetSystem<SurvivorUpgradeSystem>();
        private SurvivorWeaponUpgradeSystem WeaponUpgrades=>this.GetSystem<SurvivorWeaponUpgradeSystem>();
        private SurvivorWeaponSystem Weapons=>this.GetSystem<SurvivorWeaponSystem>();

        public SurvivorUpgradeSnapshot Snapshot=>Model.Snapshot;
        public bool HasOffer=>Model.HasOffer;
        public int ChoiceRevision=>Model.ChoiceRevision;
        public int RemainingRefreshes=>Model.RemainingRefreshes;

        protected override void OnInit() { }
        protected override void OnDeinit()=>Stop();

        /// <summary>绑定已校验的抽卡选项集合。</summary>
        public void Configure(SurvivorConfiguration survivorConfiguration)
            =>config=survivorConfiguration??throw new ArgumentNullException(nameof(survivorConfiguration));
        /// <summary>新局固定抽卡种子并设置刷新预算。</summary>
        public void BeginRun(int refreshes,int seed){runSeed=seed;Model.BeginRun(refreshes);}
        /// <summary>离场清空候选和刷新预算。</summary>
        public void Stop()=>Model.Stop();
        /// <summary>结算隐藏候选。</summary>
        public void Finish()=>Model.Finish();

        /// <summary>按领域当前状态抽取合法选项；首轮无人机保底仅生效一次。</summary>
        public bool Offer()
        {
            var state=Survivor.State;
            if(config==null||!Survivor.Active||state==null||state.Finished||state.PendingChoices<=0)return false;
            var ids=EligibleCardIds();var weights=DrawWeights(ids);int preferred=0;
            if(Model.ChoiceRevision==0&&Weapons.WeaponLevel("Drone")==0)
                foreach(int id in ids)if(config.Upgrades[id-1].Kind=="Drone"){preferred=id;break;}
            Model.OfferWeighted(ids,weights,unchecked(runSeed+Model.ChoiceRevision),preferred);
            return Model.HasOffer;
        }

        /// <summary>验证界面当前版本和所选卡；成功后由领域 System 提交效果。</summary>
        public bool TryGetChoice(int revision,int cardId,out SurvivorUpgradeDefinition definition)
        {
            definition=null;var state=Survivor.State;
            if(config==null||!Survivor.Active||state==null||state.Finished||state.PendingChoices<=0||
                cardId<1||cardId>config.Upgrades.Count||Model.ChoiceRevision!=revision||!ContainsOffer(cardId))return false;
            var candidate=config.Upgrades[cardId-1];if(!IsEligible(candidate))return false;
            definition=candidate;return true;
        }

        /// <summary>领域效果成功后关闭当前候选并消费一次待处理选择。</summary>
        public bool CommitChoice(int revision,int cardId)
        {
            if(!Model.Commit(revision,cardId))return false;
            if(!Survivor.State.ConsumePendingChoice())throw new InvalidOperationException("强化提交后待处理升级机会不存在");
            return true;
        }

        /// <summary>检查指定卡槽是否有可替代候选。</summary>
        public bool CanRefresh(int revision,int slot)
        {
            var state=Survivor.State;
            if(config==null||!Survivor.Active||state==null||state.Finished||state.PendingChoices<=0)return false;
            var ids=EligibleCardIds();return Model.CanRefresh(revision,slot,ids,DrawWeights(ids));
        }

        /// <summary>刷新单槽并仅在替换成功时消费刷新次数。</summary>
        public bool Refresh(int revision,int slot)
        {
            var state=Survivor.State;
            if(config==null||!Survivor.Active||state==null||state.Finished||state.PendingChoices<=0)return false;
            var ids=EligibleCardIds();
            return Model.TryRefresh(revision,slot,ids,DrawWeights(ids),unchecked(runSeed+Model.ChoiceRevision+7919));
        }

        /// <summary>领域资格和抽卡互斥组共同决定候选是否有效。</summary>
        private bool IsEligible(SurvivorUpgradeDefinition definition)
        {
            if(definition==null||definition.Weight<=0||!CanChooseRoute(definition))return false;
            if(definition.IsWeapon)return Weapons.CanUpgradeWeapon(definition.Kind);
            return definition.IsPlayerUpgrade?PlayerUpgrades.CanChoose(definition):WeaponUpgrades.CanChoose(definition);
        }

        /// <summary>互斥组属于抽卡策略，等级仍从相应领域 System 查询。</summary>
        private bool CanChooseRoute(SurvivorUpgradeDefinition definition)
        {
            if(string.IsNullOrEmpty(definition.ExclusiveGroup))return true;
            foreach(var other in config.Upgrades)
                if(other.CardId!=definition.CardId&&other.ExclusiveGroup==definition.ExclusiveGroup&&CardLevel(other)>0)return false;
            return true;
        }

        private int CardLevel(SurvivorUpgradeDefinition definition)
            =>definition.IsWeapon?Weapons.WeaponLevel(definition.Kind):
              definition.IsPlayerUpgrade?PlayerUpgrades.LevelOf(definition.CardId):WeaponUpgrades.LevelOf(definition.CardId);

        private int[] EligibleCardIds()
        {
            var ids=new List<int>(config.DraftOptions.Count);
            foreach(var option in config.DraftOptions)
            {
                var definition=config.Upgrades[option.CardId-1];
                if(IsEligible(definition))ids.Add(option.CardId);
            }
            return ids.ToArray();
        }

        private int[] DrawWeights(int[] ids)
        {
            var weights=new int[ids.Length];
            for(int i=0;i<ids.Length;i++)
            {
                int level=CardLevel(config.Upgrades[ids[i]-1]);
                weights[i]=config.Upgrades[ids[i]-1].Weight*(level<2?10:level==2?9:8);
            }
            return weights;
        }

        private bool ContainsOffer(int cardId)
        {foreach(int offered in Model.Choices)if(offered==cardId)return true;return false;}
    }
}
