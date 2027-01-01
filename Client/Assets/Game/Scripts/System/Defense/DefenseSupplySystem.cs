using System;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>据点防守物资规则系统，统一处理库存增加和扣除。</summary>
    public sealed class DefenseSupplySystem : AbstractSystem
    {
        /// <summary>据点防守的通用建材物资标识。</summary>
        internal const string BuildingMaterialId = "building_material";

        /// <summary>按剩余生命比例计算返料，整数除法向下取整。</summary>
        internal static int GetDemolitionRefund(long invested, int health, int maxHealth)
            => maxHealth > 0 ? (int)(Math.Min(invested, int.MaxValue) * Mathf.Clamp(health, 0, maxHealth) / maxHealth) : 0;

        /// <summary>按已损失的生命比例计算修复工期和向上取整的建材费用。</summary>
        internal static bool TryQuoteRepair(long invested, float buildSeconds, int health, int maxHealth,
            out int cost, out float seconds)
        {
            cost = 0;
            seconds = 0f;
            if (invested <= 0 || buildSeconds <= 0f || health <= 0 || health >= maxHealth) return false;
            int missing = maxHealth - health;
            cost = (int)((Math.Min(invested, int.MaxValue) * missing + maxHealth - 1L) / maxHealth);
            seconds = buildSeconds * ((float)missing / maxHealth);
            return true;
        }

        private DefenseSupplyModel Model => this.GetModel<DefenseSupplyModel>();
        private DefenseConfigCatalogDefinition config;
        private readonly List<string> nearby = new();
        private IUnRegister defeatedEvent;

        protected override void OnInit()
        {
            defeatedEvent = this.RegisterEvent<SurvivorEnemyDefeatedEvent>(OnEnemyDefeated);
        }

        protected override void OnDeinit()
        {
            defeatedEvent?.UnRegister();
            Stop();
        }

        public void BeginRun() => Model.Clear();

        public void Stop() => Model.Clear();

        public void Configure(DefenseConfigCatalogDefinition catalog)
            => config = catalog ?? throw new ArgumentNullException(nameof(catalog));

        public void RegisterPickup(string pickupId, int count, Vector2 position)
        {
            if (string.IsNullOrEmpty(pickupId) || count <= 0) return;
            Model.PickupRemaining[pickupId] = count;
            Model.PickupPositions[pickupId] = position;
        }

        public bool TryCollectPickup(string pickupId)
        {
            if (string.IsNullOrEmpty(pickupId) || !Model.PickupRemaining.TryGetValue(pickupId, out var count) || count <= 0) return false;
            Model.PickupRemaining.Remove(pickupId);
            Model.PickupPositions.Remove(pickupId);
            var supplyId = config?.Supplies.Count > 0 ? config.Supplies[0].Id : string.Empty;
            if (string.IsNullOrEmpty(supplyId)) return false;
            Add(supplyId, count);
            this.SendEvent(new DefenseSoundCueEvent(DefenseSoundCueKind.Pickup));
            return true;
        }

        /// <summary>玩家进入拾取范围时收集地图物资和敌人掉落。</summary>
        internal void CollectNearby(Vector2 position, float radius)
        {
            nearby.Clear();
            foreach (var item in Model.PickupPositions)
                if ((position - item.Value).sqrMagnitude <= radius * radius) nearby.Add(item.Key);
            foreach (var id in nearby) TryCollectPickup(id);
        }

        public int Count(string supplyId)
            => !string.IsNullOrEmpty(supplyId) && Model.Inventory.TryGetValue(supplyId, out var count) ? count : 0;

        public bool TrySpend(string supplyId, int count)
        {
            if (string.IsNullOrEmpty(supplyId) || count <= 0 || Count(supplyId) < count) return false;
            Model.Inventory[supplyId] -= count;
            return true;
        }

        public void Add(string supplyId, int count)
        {
            if (string.IsNullOrEmpty(supplyId) || count <= 0) return;
            Model.Inventory[supplyId] = Count(supplyId) + count;
        }

        private void OnEnemyDefeated(SurvivorEnemyDefeatedEvent evt)
        {
            if (config == null || this.GetModel<DefenseRunModel>().Phase != DefenseRunPhase.Playing) return;
            foreach (var source in config.SupplySources)
            {
                if (source.RuleId != config.Rule.Id || source.SourceType != "EnemyDrop" || string.IsNullOrEmpty(source.SourceId) ||
                    evt.ConfigId == null || (evt.ConfigId != source.SourceId &&
                    !evt.ConfigId.EndsWith("." + source.SourceId, StringComparison.Ordinal))) continue;
                if (source.Chance < 1f && UnityEngine.Random.value > source.Chance) continue;
                var amount = Math.Max(0, source.MinCount);
                if (source.MaxCount > source.MinCount) amount = UnityEngine.Random.Range(source.MinCount, source.MaxCount + 1);
                if (amount > 0) RegisterPickup("enemy." + evt.EnemyId, amount, evt.Position);
                break;
            }
        }
    }
}
