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

        public bool CanUpgrade(string facilityId)
        {
            if (config == null || string.IsNullOrEmpty(facilityId)) return false;
            foreach (var facility in config.Facilities)
                if (facility.Id == facilityId) return string.IsNullOrEmpty(facility.ResearchId) || IsUnlocked(facility.ResearchId);
            return false;
        }

        public bool TryResearch(string researchId)
        {
            if (config == null || IsUnlocked(researchId)) return false;
            foreach (var research in config.Researches)
            {
                if (research.Id != researchId || !TryParseCost(research.Cost, out var supplyId, out var cost) || !Supplies.TrySpend(supplyId, cost)) continue;
                Model.UnlockedResearchIds.Add(researchId);
                return true;
            }
            return false;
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
