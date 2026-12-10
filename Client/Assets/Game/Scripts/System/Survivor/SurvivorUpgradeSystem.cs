using System;
using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;

namespace Game
{
    /// <summary>幸存者本局强化候选、互斥、刷新与等级的唯一规则 owner。</summary>
    public sealed class SurvivorUpgradeSystem : AbstractSystem
    {
        /// <summary>当前局已通过校验的强化定义。</summary>
        private SurvivorConfiguration config;
        /// <summary>当前局候选抽取种子，重抽时与候选版本共同产生稳定结果。</summary>
        private int runSeed;

        /// <summary>读取本局玩家与经验进度。</summary>
        private SurvivorModel Survivor => this.GetModel<SurvivorModel>();
        /// <summary>读取并更新强化权威状态。</summary>
        private SurvivorUpgradeModel Model => this.GetModel<SurvivorUpgradeModel>();
        /// <summary>委托武器专属候选规则。</summary>
        private SurvivorWeaponSystem Weapon => this.GetSystem<SurvivorWeaponSystem>();

        /// <summary>界面读取的不可变候选及刷新次数快照。</summary>
        public SurvivorUpgradeSnapshot Snapshot => Model.Snapshot;
        /// <summary>场景流沿用现有三张卡就绪门槛。</summary>
        public bool HasOffer => Model.Choices.Length == 3;
        public int ChoiceRevision => Model.ChoiceRevision;
        public int RemainingRefreshes => Model.RemainingRefreshes;

        /// <summary>强化系统由 SurvivorSystem 显式调用，不注册独立帧更新。</summary>
        protected override void OnInit() { }
        protected override void OnDeinit() => Stop();

        /// <summary>使用本局已经通过校验的强化定义。</summary>
        public void Configure(SurvivorConfiguration survivorConfiguration) => config = survivorConfiguration;

        /// <summary>新局重置唯一强化状态并固定本局候选随机种子。</summary>
        public void BeginRun(int refreshes, int seed)
        {
            runSeed = seed;
            Model.BeginRun(refreshes);
        }

        /// <summary>退出或重开时清空候选、刷新预算与升级等级。</summary>
        public void Stop() => Model.Stop();

        /// <summary>结束候选流但保留已取得等级供结果快照使用。</summary>
        public void Finish() => Model.Finish();

        /// <summary>读取一个强化编号的本局等级。</summary>
        public int LevelOf(int id) => Model.LevelOf(id);

        /// <summary>按当前配置和已选等级汇总指定效果的累计加成。</summary>
        public double Bonus(string kind)
        {
            if (config == null || Survivor.State == null || string.IsNullOrEmpty(kind)) return 0;
            double value = 0;
            for (int i = 0; i < config.Upgrades.Count; i++)
                if (config.Upgrades[i].Kind == kind)
                    value += config.Upgrades[i].BonusAtLevel(Model.LevelOf(i + 1));
            return value;
        }

        /// <summary>按合法候选抽卡；重复调用保留现有候选，首轮无人机保底只出现一次。</summary>
        public bool Offer()
        {
            var state = Survivor.State;
            if (config == null || !Survivor.Active || state == null || state.Finished || state.PendingChoices <= 0)
                return false;

            var eligibleIds = EligibleUpgradeIds();
            var weights = DrawWeights(eligibleIds);
            int preferred = 0;
            if (Model.ChoiceRevision == 0 && Survivor.Loadout != null && Survivor.Loadout.LevelOf("Drone") == 0)
                for (int i = 0; i < eligibleIds.Length; i++)
                    if (config.Upgrades[eligibleIds[i] - 1].Kind == "Drone")
                    {
                        preferred = eligibleIds[i];
                        break;
                    }

            Model.OfferWeighted(eligibleIds, weights, unchecked(runSeed + Model.ChoiceRevision), preferred);
            return Model.HasOffer;
        }

        /// <summary>只允许当前版本中显示的强化；成功时等级和待处理机会一并提交。</summary>
        public bool TryChoose(int revision, int upgradeId, out SurvivorUpgradeDefinition definition)
        {
            definition = null;
            var state = Survivor.State;
            if (config == null || !Survivor.Active || state == null || state.Finished || state.PendingChoices <= 0 ||
                upgradeId < 1 || upgradeId > config.Upgrades.Count || Model.ChoiceRevision != revision || !ContainsOffer(upgradeId))
                return false;

            var candidate = config.Upgrades[upgradeId - 1];
            if (!IsEligible(upgradeId, candidate)) return false;
            if (!Model.Choose(revision, upgradeId)) return false;
            if (!state.ConsumePendingChoice())
                throw new InvalidOperationException("强化提交后待处理升级机会不存在");
            definition = candidate;
            return true;
        }

        /// <summary>查询指定卡槽是否存在不重复的替代候选，不消费刷新次数。</summary>
        public bool CanRefresh(int revision, int slot)
        {
            var state = Survivor.State;
            if (config == null || !Survivor.Active || state == null || state.Finished || state.PendingChoices <= 0)
                return false;
            var ids = EligibleUpgradeIds();
            return Model.CanRefresh(revision, slot, ids, DrawWeights(ids));
        }

        /// <summary>刷新单槽并仅在有合法替代项时消费整局共享次数。</summary>
        public bool Refresh(int revision, int slot)
        {
            var state = Survivor.State;
            if (config == null || !Survivor.Active || state == null || state.Finished || state.PendingChoices <= 0)
                return false;
            var ids = EligibleUpgradeIds();
            if (!Model.TryRefresh(revision, slot, ids, DrawWeights(ids),
                    unchecked(runSeed + Model.ChoiceRevision + 7919)))
                return false;
            Offer();
            return true;
        }

        /// <summary>通用强化卡读取当前及下一级的累计数值。</summary>
        public bool TryGetUpgradeDetails(int id, out int level, out double currentBonus, out double nextBonus, out bool percentage)
        {
            level = 0;
            currentBonus = nextBonus = 0;
            percentage = false;
            if (config == null || Survivor.State == null || id < 1 || id > config.Upgrades.Count) return false;
            var definition = config.Upgrades[id - 1];
            level = Model.LevelOf(id);
            currentBonus = definition.BonusAtLevel(level);
            nextBonus = definition.BonusAtLevel(level + 1);
            percentage = definition.Kind == "Damage" || definition.Kind == "FireRate" || definition.Kind == "MoveSpeed";
            return true;
        }

        /// <summary>拾取卡展示与战斗拾取判定共用同一基础半径和累计加成。</summary>
        public bool TryGetPickupUpgradeDetails(int id, out double currentRadius, out double nextRadius)
        {
            currentRadius = nextRadius = 0;
            if (!TryGetUpgradeDetails(id, out _, out double currentBonus, out double nextBonus, out _) ||
                config.Upgrades[id - 1].Kind != "Pickup")
                return false;
            currentRadius = config.PickupRadius + Bonus("Pickup");
            nextRadius = currentRadius + nextBonus - currentBonus;
            return true;
        }

        /// <summary>读取配置中的稳定强化类型。</summary>
        public bool TryGetUpgradeKind(int id, out string kind)
        {
            kind = null;
            if (config == null || id < 1 || id > config.Upgrades.Count) return false;
            kind = config.Upgrades[id - 1].Kind;
            return true;
        }

        /// <summary>移速卡展示与玩家移动共用基础速度和累计加成。</summary>
        public bool TryGetMoveSpeedUpgradeDetails(int id, out double current, out double next)
        {
            current = next = 0;
            if (!TryGetUpgradeDetails(id, out _, out double before, out double after, out _) ||
                config.Upgrades[id - 1].Kind != "MoveSpeed")
                return false;
            current = config.PlayerMoveSpeed * (1 + before);
            next = config.PlayerMoveSpeed * (1 + after);
            return true;
        }

        /// <summary>强化效果需要互斥组时，由此系统统一判定而不复制到领域系统。</summary>
        internal bool CanChooseRoute(SurvivorUpgradeDefinition definition)
        {
            if (definition == null || string.IsNullOrEmpty(definition.ExclusiveGroup)) return true;
            for (int i = 0; i < config.Upgrades.Count; i++)
                if (config.Upgrades[i].Kind != definition.Kind &&
                    config.Upgrades[i].ExclusiveGroup == definition.ExclusiveGroup && Model.LevelOf(i + 1) > 0)
                    return false;
            return true;
        }

        /// <summary>按已选次数轻微降权，保留原始配置权重比例。</summary>
        private int DrawWeight(int id)
        {
            int chosen = Model.LevelOf(id);
            return config.Upgrades[id - 1].Weight * (chosen < 2 ? 10 : chosen == 2 ? 9 : 8);
        }

        /// <summary>生成可抽候选，只把武器专属过滤委托给武器系统。</summary>
        private int[] EligibleUpgradeIds()
        {
            var ids = new List<int>();
            for (int i = 0; i < config.Upgrades.Count; i++)
            {
                int id = i + 1;
                var definition = config.Upgrades[i];
                if (IsEligible(id, definition)) ids.Add(id);
            }
            return ids.ToArray();
        }

        /// <summary>候选和提交共用资格校验，旧卡片请求无法绕过当前配置。</summary>
        private bool IsEligible(int id, SurvivorUpgradeDefinition definition)
        {
            if (definition == null || definition.Weight <= 0 || !CanChooseRoute(definition) ||
                !Weapon.CanChooseModifier(definition, id))
                return false;
            var loadout = Survivor.Loadout;
            if (definition.IsWeapon)
                return loadout != null && loadout.CanUpgrade(definition.Kind, config.MaximumWeaponLevel(definition.Kind));
            return definition.MaxLevel == 0 || Model.LevelOf(id) < definition.MaxLevel;
        }

        /// <summary>为当前合法候选生成一一对应的加权抽卡数组。</summary>
        private int[] DrawWeights(int[] ids)
        {
            var weights = new int[ids.Length];
            for (int i = 0; i < ids.Length; i++) weights[i] = DrawWeight(ids[i]);
            return weights;
        }

        /// <summary>只接受当前展示卡组中的编号。</summary>
        private bool ContainsOffer(int id)
        {
            foreach (int offeredId in Model.Choices)
                if (offeredId == id) return true;
            return false;
        }
    }
}
