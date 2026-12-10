using System;
using System.Collections.Generic;
using System.Linq;
using QFramework;

namespace Game
{
    /// <summary>供升级界面读取的不可变候选快照；候选数组在构造和读取时均复制。</summary>
    public readonly struct SurvivorUpgradeSnapshot
    {
        /// <summary>内部复制保存的当前候选卡编号。</summary>
        private readonly int[] choices;
        /// <summary>每次选卡或刷新后的候选版本。</summary>
        public int ChoiceRevision { get; }
        /// <summary>本局剩余的共享刷新次数。</summary>
        public int RemainingRefreshes { get; }
        /// <summary>返回候选卡编号的独立副本。</summary>
        public int[] Choices => choices == null ? Array.Empty<int>() : (int[])choices.Clone();

        /// <summary>复制本局候选、版本和共享刷新预算。</summary>
        public SurvivorUpgradeSnapshot(int[] choices, int choiceRevision, int remainingRefreshes)
        {
            this.choices = choices == null ? Array.Empty<int>() : (int[])choices.Clone();
            ChoiceRevision = choiceRevision;
            RemainingRefreshes = remainingRefreshes;
        }
    }

    /// <summary>本局强化的唯一权威状态；规则与候选资格由 SurvivorUpgradeSystem 决定。</summary>
    public sealed class SurvivorUpgradeModel : AbstractModel
    {
        /// <summary>强化编号到本局选择层数的权威映射。</summary>
        private readonly Dictionary<int, int> levels = new Dictionary<int, int>();
        /// <summary>当前有效候选卡编号，界面只能经副本读取。</summary>
        private int[] offer = Array.Empty<int>();

        /// <summary>升级卡版本，任何成功选卡或刷新都会递增。</summary>
        public int ChoiceRevision { get; private set; }
        /// <summary>整局共享刷新预算，只能由成功的单槽刷新扣减。</summary>
        public int RemainingRefreshes { get; private set; }
        /// <summary>当前候选只读副本，界面无法修改权威列表。</summary>
        public int[] Choices => (int[])offer.Clone();
        /// <summary>当前是否保存了候选卡。</summary>
        public bool HasOffer => offer.Length > 0;
        /// <summary>组合供 UI 显示的一致强化状态快照。</summary>
        public SurvivorUpgradeSnapshot Snapshot => new SurvivorUpgradeSnapshot(offer, ChoiceRevision, RemainingRefreshes);

        /// <summary>新局清空旧等级和候选，并从配置应用整局刷新预算。</summary>
        internal void BeginRun(int refreshes)
        {
            if (refreshes < 0) throw new ArgumentOutOfRangeException(nameof(refreshes));
            levels.Clear();
            offer = Array.Empty<int>();
            ChoiceRevision = 0;
            RemainingRefreshes = refreshes;
        }

        /// <summary>退出本局时清空全部强化状态。</summary>
        internal void Stop()
        {
            levels.Clear();
            offer = Array.Empty<int>();
            ChoiceRevision = 0;
            RemainingRefreshes = 0;
        }

        /// <summary>结束局内强化流，但保留已取得等级供结果界面读取。</summary>
        internal void Finish() => offer = Array.Empty<int>();

        /// <summary>读取一个强化编号的本局等级。</summary>
        public int LevelOf(int id) => levels.TryGetValue(id, out var level) ? level : 0;

        /// <summary>按配置权重无放回抽取；已有候选保持稳定，首选卡只影响新候选组。</summary>
        internal int[] OfferWeighted(int[] eligibleIds, int[] weights, int seed, int preferredId)
        {
            if (offer.Length > 0) return Choices;
            if (eligibleIds == null || weights == null || eligibleIds.Length != weights.Length)
                throw new ArgumentException("候选与权重必须对应");

            var candidates = new List<(int Id, int Weight)>();
            var seen = new HashSet<int>();
            for (int i = 0; i < eligibleIds.Length; i++)
            {
                if (eligibleIds[i] <= 0 || weights[i] <= 0 || !seen.Add(eligibleIds[i]))
                    throw new ArgumentException("候选编号和权重必须为正且不重复");
                candidates.Add((eligibleIds[i], weights[i]));
            }

            // 有限强化耗尽时允许剩余一至两项继续完成升级事务。
            if (candidates.Count == 0) return Array.Empty<int>();
            int choiceCount = Math.Min(3, candidates.Count);
            var chosen = new List<int>();
            var random = new Random(seed);
            int preferredIndex = candidates.FindIndex(x => x.Id == preferredId);
            if (preferredIndex >= 0)
            {
                chosen.Add(preferredId);
                candidates.RemoveAt(preferredIndex);
            }

            while (chosen.Count < choiceCount)
            {
                long total = candidates.Sum(x => (long)x.Weight);
                double roll = random.NextDouble() * total;
                int index = 0;
                while (index < candidates.Count - 1 && roll >= candidates[index].Weight)
                {
                    roll -= candidates[index].Weight;
                    index++;
                }
                chosen.Add(candidates[index].Id);
                candidates.RemoveAt(index);
            }

            offer = chosen.ToArray();
            return Choices;
        }

        /// <summary>检查刷新目标槽是否存在未展示的合法候选。</summary>
        internal bool CanRefresh(int revision, int slot, int[] eligibleIds, int[] weights)
            => RefreshCandidates(revision, slot, eligibleIds, weights).Length > 0;

        /// <summary>替换单槽后扣共享次数并递增版本；失败时状态不变。</summary>
        internal bool TryRefresh(int revision, int slot, int[] eligibleIds, int[] weights, int seed)
        {
            var candidates = RefreshCandidates(revision, slot, eligibleIds, weights);
            if (candidates.Length == 0) return false;
            double roll = new Random(seed).NextDouble() * candidates.Sum(i => (long)weights[i]);
            int selected = candidates[0];
            foreach (int index in candidates)
            {
                selected = index;
                if (roll < weights[index]) break;
                roll -= weights[index];
            }
            offer[slot] = eligibleIds[selected];
            RemainingRefreshes--;
            ChoiceRevision++;
            return true;
        }

        /// <summary>验证版本和候选后提交强化层数；待处理升级机会由强化系统同步消费。</summary>
        internal bool Choose(int revision, int upgradeId)
        {
            if (revision != ChoiceRevision || !offer.Contains(upgradeId)) return false;
            levels.TryGetValue(upgradeId, out int level);
            levels[upgradeId] = checked(level + 1);
            ChoiceRevision++;
            offer = Array.Empty<int>();
            return true;
        }

        /// <summary>重新抽卡失败时保留已有候选，确保重复调用不改变 UI 状态。</summary>
        private int[] RefreshCandidates(int revision, int slot, int[] ids, int[] weights)
        {
            if (RemainingRefreshes <= 0 || revision != ChoiceRevision || slot < 0 || slot >= offer.Length ||
                ids == null || weights == null || ids.Length != weights.Length)
                return Array.Empty<int>();

            var seen = new HashSet<int>();
            return Enumerable.Range(0, ids.Length)
                .Where(i => ids[i] > 0 && weights[i] > 0 && !offer.Contains(ids[i]) && seen.Add(ids[i]))
                .ToArray();
        }

        protected override void OnInit() { }
    }
}
