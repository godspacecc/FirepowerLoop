using System;
using QFramework;

namespace Game
{
    /// <summary>据点防守研究规则系统，管理本局技术解锁状态。</summary>
    public sealed class DefenseResearchSystem : AbstractSystem
    {
        private DefenseResearchModel Model => this.GetModel<DefenseResearchModel>();
        private DefenseConfigCatalogDefinition config;
        private DefenseSupplySystem Supplies => this.GetSystem<DefenseSupplySystem>();

        protected override void OnInit() { }

        protected override void OnDeinit() => Stop();

        public void BeginRun() => Model.Clear();

        public void Stop() => Model.Clear();

        public void Configure(DefenseConfigCatalogDefinition catalog)
            => config = catalog ?? throw new ArgumentNullException(nameof(catalog));

        private bool IsUnlocked(string researchId)
            => !string.IsNullOrEmpty(researchId) && Model.UnlockedResearchIds.Contains(researchId);

        /// <summary>供 HUD 读取当前研究项目的剩余对局秒数。</summary>
        public float RemainingSeconds(string researchId)
            => Model.PendingResearchId == researchId ? Model.RemainingSeconds : 0f;

        /// <summary>判断目标等级是否已取得本局研究资格。</summary>
        public bool CanUpgrade(DefenseFacilityLevelDefinition targetLevel)
            => !string.IsNullOrEmpty(targetLevel.Id) &&
                (string.IsNullOrEmpty(targetLevel.ResearchId) || IsUnlocked(targetLevel.ResearchId));

        /// <summary>从尚未解锁的等级中找出该类设施的下一项研究。</summary>
        public DefenseResearchDefinition GetNextResearch(string facilityId)
        {
            if (config == null) return default;
            DefenseFacilityLevelDefinition nextLevel = default;
            foreach (var level in config.FacilityLevels)
            {
                if (level.FacilityId != facilityId || CanUpgrade(level) ||
                    (!string.IsNullOrEmpty(nextLevel.Id) && level.Level >= nextLevel.Level)) continue;
                nextLevel = level;
            }
            foreach (var research in config.Researches)
                if (research.Id == nextLevel.ResearchId) return research;
            return default;
        }

        /// <summary>主据点优先显示正在进行的研究，其次显示首个开放项目。</summary>
        internal DefenseResearchDefinition GetBaseResearch(out string facilityId)
        {
            facilityId = null;
            if (config == null) return default;
            foreach (var facility in config.Facilities)
            {
                var research = GetNextResearch(facility.Id);
                if (string.IsNullOrEmpty(research.Id) ||
                    (Model.PendingResearchId != null && Model.PendingResearchId != research.Id)) continue;
                facilityId = facility.Id;
                return research;
            }
            return default;
        }

        /// <summary>消耗材料，按等级顺序启动下一项本局共享研究。</summary>
        public bool TryResearchNext(string facilityId)
        {
            if (Model.PendingResearchId != null) return false;
            var research = GetNextResearch(facilityId);
            if (string.IsNullOrEmpty(research.Id) || research.ResearchSeconds <= 0 ||
                !this.GetSystem<DefenseRunSystem>().CanUseCompletedBase || this.GetModel<SurvivorModel>().Paused ||
                !TryParseCost(research.Cost, out var supplyId, out var cost) || !Supplies.TrySpend(supplyId, cost)) return false;
            Model.PendingResearchId = research.Id;
            Model.RemainingSeconds = research.ResearchSeconds;
            return true;
        }

        /// <summary>推进剩余时间，到期后才解锁设施升级。</summary>
        internal void Tick(float seconds)
        {
            if (seconds <= 0 || Model.PendingResearchId == null) return;
            Model.RemainingSeconds = Math.Max(0f, Model.RemainingSeconds - seconds);
            if (Model.RemainingSeconds > 0f) return;
            Model.UnlockedResearchIds.Add(Model.PendingResearchId);
            Model.PendingResearchId = null;
        }

        private static bool TryParseCost(string value, out string supplyId, out int amount)
        {
            supplyId = null; amount = 0;
            if (string.IsNullOrWhiteSpace(value)) return true;
            var parts = value.Split(':');
            if (parts.Length != 2 || !int.TryParse(parts[1], out amount) || amount <= 0) return false;
            supplyId = parts[0];
            return !string.IsNullOrEmpty(supplyId);
        }
    }
}
