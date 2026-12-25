using System;
using QFramework;

namespace Game
{
    /// <summary>据点防守制作规则系统，负责把材料转换为本局生存补给。</summary>
    public sealed class DefenseCraftingSystem : AbstractSystem
    {
        private DefenseCraftingModel Model => this.GetModel<DefenseCraftingModel>();
        private DefenseSupplySystem Supplies => this.GetSystem<DefenseSupplySystem>();
        private DefenseConfigCatalogDefinition config;

        protected override void OnInit() { }
        protected override void OnDeinit() => Stop();

        public void Configure(DefenseConfigCatalogDefinition catalog)
            => config = catalog ?? throw new ArgumentNullException(nameof(catalog));

        public void BeginRun() => Model.Clear();
        public void Stop() => Model.Clear();

        public int Count(string recipeId)
            => !string.IsNullOrEmpty(recipeId) && Model.Items.TryGetValue(recipeId, out var count) ? count : 0;

        public bool TryCraft(string recipeId)
        {
            if (config == null || string.IsNullOrEmpty(recipeId)) return false;
            foreach (var recipe in config.Recipes)
            {
                if (recipe.Id != recipeId || !TryParseCost(recipe.Cost, out var supplyId, out var cost) || !Supplies.TrySpend(supplyId, cost)) continue;
                Model.Items[recipeId] = Count(recipeId) + Math.Max(1, recipe.ResultCount);
                return true;
            }
            return false;
        }

        public bool TryConsume(string recipeId)
        {
            if (Count(recipeId) <= 0) return false;
            var player = this.GetSystem<SurvivorPlayerSystem>();
            if (config == null || player.Health <= 0 || player.Health >= player.MaximumHealth) return false;
            foreach (var recipe in config.Recipes)
            {
                if (recipe.Id != recipeId || recipe.ResultType != "HealPlayer") continue;
                // 首版治疗包恢复缺失生命的四分之一，至少恢复一点。
                if (player.TryHeal(Math.Max(1, player.MaximumHealth / 4)) == 0) return false;
                Model.Items[recipeId]--;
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
