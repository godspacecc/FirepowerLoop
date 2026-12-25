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

        public bool IsUnlocked(string researchId)
            => !string.IsNullOrEmpty(researchId) && Model.UnlockedResearchIds.Contains(researchId);

        /// <summary>供 HUD 读取当前研究项目的剩余对局秒数。</summary>
        public float RemainingSeconds(string researchId)
            => Model.PendingResearchId == researchId ? Model.RemainingSeconds : 0f;

        public bool CanUpgrade(string facilityId)
        {
            if (config == null || string.IsNullOrEmpty(facilityId)) return false;
            foreach (var facility in config.Facilities)
                if (facility.Id == facilityId) return string.IsNullOrEmpty(facility.ResearchId) || IsUnlocked(facility.ResearchId);
            return false;
        }

        /// <summary>消耗材料并启动本局共享的研究。</summary>
        public bool TryResearch(string researchId)
        {
            if (config == null || IsUnlocked(researchId) || Model.PendingResearchId != null) return false;
            foreach (var research in config.Researches)
            {
                if (research.Id != researchId || research.ResearchSeconds <= 0 ||
                    !TryParseCost(research.Cost, out var supplyId, out var cost) || !Supplies.TrySpend(supplyId, cost)) continue;
                Model.PendingResearchId = researchId;
                Model.RemainingSeconds = research.ResearchSeconds;
                return true;
            }
            return false;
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
