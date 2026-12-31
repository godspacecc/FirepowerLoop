using System;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>管理固定武器、击败掉落和原地换装。</summary>
    public sealed class DefenseGroundWeaponSystem : AbstractSystem
    {
        private DefenseGroundWeaponModel Model => this.GetModel<DefenseGroundWeaponModel>();
        private SurvivorWeaponSystem Weapons => this.GetSystem<SurvivorWeaponSystem>();
        private readonly Dictionary<string, DefenseGroundWeaponDefinition> definitions = new();
        private IUnRegister defeated;

        protected override void OnInit() => defeated = this.RegisterEvent<SurvivorEnemyDefeatedEvent>(OnEnemyDefeated);
        protected override void OnDeinit() { defeated?.UnRegister(); Stop(); }

        /// <summary>按本局地图只注册一次初始武器。</summary>
        internal void Begin(DefenseConfigCatalogDefinition config, string mapId)
        {
            Stop();
            foreach (var entry in config.GroundWeapons)
            {
                if (entry.MapId != mapId) continue;
                definitions.Add(entry.WeaponId, entry);
                if (!entry.SpawnOnMap) continue;
                string id = "map." + entry.WeaponId;
                Model.Pickups.Add(id, new DefenseGroundWeaponPickup(id, entry.WeaponId, entry.Position));
            }
        }

        internal void Stop() { Model.Pickups.Clear(); definitions.Clear(); }

        /// <summary>从同一随机样本选出至多一把武器。</summary>
        private void OnEnemyDefeated(SurvivorEnemyDefeatedEvent evt)
        {
            if (this.GetModel<DefenseRunModel>().Phase != DefenseRunPhase.Playing || string.IsNullOrEmpty(evt.ConfigId)) return;
            string id = "enemy." + evt.EnemyId;
            if (Model.Pickups.ContainsKey(id)) return;
            float sample = UnityEngine.Random.value;
            foreach (var entry in definitions.Values)
            {
                if (entry.DropChance <= 0f || (evt.ConfigId != entry.EnemyId &&
                    !evt.ConfigId.EndsWith("." + entry.EnemyId, StringComparison.Ordinal))) continue;
                sample -= entry.DropChance;
                if (sample >= 0f) continue;
                Model.Pickups.Add(id, new DefenseGroundWeaponPickup(id, entry.WeaponId, evt.Position));
                return;
            }
        }

        /// <summary>在可见且可达的不同武器里选择最近目标。</summary>
        internal bool TryGetNearby(out DefenseGroundWeaponPickup pickup)
        {
            pickup = default;
            if (this.GetModel<DefenseRunModel>().Phase != DefenseRunPhase.Playing) return false;
            var position = this.GetSystem<SurvivorPlayerSystem>().Position;
            float nearest = DefenseFacilitySystem.InteractionDistanceSquared;
            foreach (var candidate in Model.Pickups.Values)
            {
                float distance = (candidate.Position - position).sqrMagnitude;
                if (distance > nearest || candidate.WeaponId == Weapons.EquippedPrimary.Id ||
                    !Weapons.CanReachGroundWeapon(candidate.Position)) continue;
                if (distance == nearest && pickup.Id != null && string.CompareOrdinal(candidate.Id, pickup.Id) >= 0) continue;
                nearest = distance;
                pickup = candidate;
            }
            return pickup.Id != null;
        }

        /// <summary>确认展示的目标仍在身边，再交换地面与手中的武器。</summary>
        internal bool TrySwap(string pickupId)
        {
            if (UIHelper.HasUIOpen || this.GetModel<AppStateModel>().CurrentState.Value != AppState.Playing ||
                this.GetSystem<SurvivorSystem>().Snapshot.Paused ||
                !TryGetNearby(out var pickup) || pickup.Id != pickupId ||
                !definitions.ContainsKey(Weapons.EquippedPrimary.Id)) return false;
            string previous = Weapons.EquippedPrimary.Id;
            if (!Weapons.TryEquipDefenseWeapon(pickup.WeaponId)) return false;
            Model.Pickups[pickup.Id] = new DefenseGroundWeaponPickup(pickup.Id, previous, pickup.Position);
            return true;
        }

        internal string DisplayKey(string weaponId) => definitions.TryGetValue(weaponId, out var definition) ? definition.DisplayKey : string.Empty;
    }
}
