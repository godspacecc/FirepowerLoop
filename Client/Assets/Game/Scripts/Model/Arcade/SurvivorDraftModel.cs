using System;
using System.Collections.Generic;
using System.Linq;
using QFramework;

namespace Game
{
    /// <summary>供强化界面读取的候选卡和剩余刷新次数。</summary>
    public readonly struct SurvivorUpgradeSnapshot
    {
        private readonly int[] choices;
        public int ChoiceRevision { get; }
        public int RemainingRefreshes { get; }
        public int[] Choices=>choices==null?Array.Empty<int>():(int[])choices.Clone();
        public SurvivorUpgradeSnapshot(int[] cardIds,int revision,int refreshes)
        {choices=cardIds==null?Array.Empty<int>():(int[])cardIds.Clone();ChoiceRevision=revision;RemainingRefreshes=refreshes;}
    }

    /// <summary>幸存者抽取模型，负责保存候选强化卡、版本和刷新次数。</summary>
    public sealed class SurvivorDraftModel : AbstractModel
    {
        private int[] offer=Array.Empty<int>();
        /// <summary>候选卡每次变化都会递增，用来识别过期的选择。</summary>
        public int ChoiceRevision { get; private set; }
        /// <summary>本局还可以刷新候选卡的次数。</summary>
        public int RemainingRefreshes { get; private set; }
        /// <summary>当前提供给玩家选择的强化卡编号。</summary>
        public int[] Choices=>(int[])offer.Clone();
        public bool HasOffer=>offer.Length>0;
        public SurvivorUpgradeSnapshot Snapshot=>new SurvivorUpgradeSnapshot(offer,ChoiceRevision,RemainingRefreshes);

        /// <summary>新局清空旧候选并设置共享刷新次数。</summary>
        internal void BeginRun(int refreshes)
        {
            if(refreshes<0)throw new ArgumentOutOfRangeException(nameof(refreshes));
            offer=Array.Empty<int>();ChoiceRevision=0;RemainingRefreshes=refreshes;
        }
        /// <summary>离场时清空候选与刷新预算。</summary>
        internal void Stop(){offer=Array.Empty<int>();ChoiceRevision=0;RemainingRefreshes=0;}
        /// <summary>结算后清除当前候选；结果界面仍可读取剩余刷新次数。</summary>
        internal void Finish()=>offer=Array.Empty<int>();

        /// <summary>按权重随机抽取最多三张不同的候选卡；已有候选不会被替换。</summary>
        internal int[] OfferWeighted(int[] eligibleIds,int[] weights,int seed,int preferredId)
        {
            if(offer.Length>0)return Choices;
            if(eligibleIds==null||weights==null||eligibleIds.Length!=weights.Length)throw new ArgumentException("候选与权重必须对应");
            var candidates=new List<(int Id,int Weight)>();var seen=new HashSet<int>();
            for(int i=0;i<eligibleIds.Length;i++)
            {
                if(eligibleIds[i]<=0||weights[i]<=0||!seen.Add(eligibleIds[i]))throw new ArgumentException("候选编号和权重必须为正且不重复");
                candidates.Add((eligibleIds[i],weights[i]));
            }
            if(candidates.Count==0)return Array.Empty<int>();
            int count=Math.Min(3,candidates.Count);var chosen=new List<int>(count);var random=new Random(seed);
            int preferred=candidates.FindIndex(x=>x.Id==preferredId);
            if(preferred>=0){chosen.Add(preferredId);candidates.RemoveAt(preferred);}
            while(chosen.Count<count)
            {
                long total=candidates.Sum(x=>(long)x.Weight);double roll=random.NextDouble()*total;int index=0;
                while(index<candidates.Count-1&&roll>=candidates[index].Weight){roll-=candidates[index].Weight;index++;}
                chosen.Add(candidates[index].Id);candidates.RemoveAt(index);
            }
            offer=chosen.ToArray();return Choices;
        }

        /// <summary>检查单槽是否有未展示的替代卡，不消费刷新次数。</summary>
        internal bool CanRefresh(int revision,int slot,int[] eligibleIds,int[] weights)
            =>RefreshCandidates(revision,slot,eligibleIds,weights).Length>0;

        /// <summary>替换一张卡后消费一次刷新并递增版本。</summary>
        internal bool TryRefresh(int revision,int slot,int[] eligibleIds,int[] weights,int seed)
        {
            var candidates=RefreshCandidates(revision,slot,eligibleIds,weights);
            if(candidates.Length==0)return false;
            double roll=new Random(seed).NextDouble()*candidates.Sum(i=>(long)weights[i]);int selected=candidates[0];
            foreach(int index in candidates){selected=index;if(roll<weights[index])break;roll-=weights[index];}
            offer[slot]=eligibleIds[selected];RemainingRefreshes--;ChoiceRevision++;return true;
        }

        /// <summary>强化成功后清除当前候选，等待强化系统完成本次选择。</summary>
        internal bool Commit(int revision,int cardId)
        {
            if(revision!=ChoiceRevision||!offer.Contains(cardId))return false;
            offer=Array.Empty<int>();ChoiceRevision++;return true;
        }

        private int[] RefreshCandidates(int revision,int slot,int[] ids,int[] weights)
        {
            if(RemainingRefreshes<=0||revision!=ChoiceRevision||slot<0||slot>=offer.Length||ids==null||weights==null||ids.Length!=weights.Length)
                return Array.Empty<int>();
            var seen=new HashSet<int>();
            return Enumerable.Range(0,ids.Length).Where(i=>ids[i]>0&&weights[i]>0&&!offer.Contains(ids[i])&&seen.Add(ids[i])).ToArray();
        }

        protected override void OnInit() { }
    }
}
