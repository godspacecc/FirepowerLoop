using System;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>管理固定武器、击败掉落、携带槽位和手持武器切换。</summary>
    public sealed class DefenseGroundWeaponSystem : AbstractSystem
    {
        private DefenseGroundWeaponModel Model => this.GetModel<DefenseGroundWeaponModel>();
        private SurvivorWeaponSystem Weapons => this.GetSystem<SurvivorWeaponSystem>();
        private readonly Dictionary<string, DefenseGroundWeaponDefinition> definitions = new();
        private IUnRegister defeated;

        /// <summary>空手使用独立拳头槽，两个携带槽的索引保持不变。</summary>
        internal const int FistSlot = -1;
        internal int ActiveSlot => Weapons.IsDefenseUnarmed ? FistSlot : Model.LastWeaponSlot;
        internal bool HasEmptySlot => Array.IndexOf(Model.Slots, null) >= 0;
        internal string WeaponInSlot(int slot) => Model.Slots[slot];

        protected override void OnInit() => defeated = this.RegisterEvent<SurvivorEnemyDefeatedEvent>(OnEnemyDefeated);
        protected override void OnDeinit() { defeated?.UnRegister(); Stop(); }

        /// <summary>按本局地图只注册一次初始武器。</summary>
        internal void Begin(DefenseConfigCatalogDefinition config, string mapId)
        {
            Stop();
            Model.Slots[0] = Weapons.PrimaryWeapon.Id;
            foreach (var entry in config.GroundWeapons)
            {
                if (entry.MapId != mapId) continue;
                definitions.Add(entry.WeaponId, entry);
                if (!entry.SpawnOnMap) continue;
                string id = "map." + entry.WeaponId;
                Model.Pickups.Add(id, new DefenseGroundWeaponPickup(id, entry.WeaponId, entry.Position));
            }
        }

        internal void Stop()
        {
            Model.Pickups.Clear();
            Array.Clear(Model.Slots, 0, Model.Slots.Length);
            Model.LastWeaponSlot = 0;
            definitions.Clear();
        }

        /// <summary>按本图的武器概率为新敌人选至多一把武器。</summary>
        internal string SelectCarriedWeapon(string enemyConfigId, float sample)
        {
            if (string.IsNullOrEmpty(enemyConfigId)) return null;
            foreach (var entry in definitions.Values)
            {
                if (entry.DropChance <= 0f || (enemyConfigId != entry.EnemyId &&
                    !enemyConfigId.EndsWith("." + entry.EnemyId, StringComparison.Ordinal))) continue;
                sample -= entry.DropChance;
                if (sample < 0f) return entry.WeaponId;
            }
            return null;
        }

        /// <summary>将敌人实际携带的武器放在死亡位置。</summary>
        private void OnEnemyDefeated(SurvivorEnemyDefeatedEvent evt)
        {
            if (this.GetModel<DefenseRunModel>().Phase != DefenseRunPhase.Playing ||
                string.IsNullOrEmpty(evt.CarriedWeaponId) || !definitions.ContainsKey(evt.CarriedWeaponId)) return;
            string id = "enemy." + evt.EnemyId;
            if (Model.Pickups.ContainsKey(id)) return;
            Model.Pickups.Add(id, new DefenseGroundWeaponPickup(id, evt.CarriedWeaponId, evt.Position));
        }

        /// <summary>在可见且可达的不同武器里选择最近目标。</summary>
        internal bool TryGetNearby(out DefenseGroundWeaponPickup pickup)
        {
            pickup = default;
            if (this.GetModel<DefenseRunModel>().Phase != DefenseRunPhase.Playing) return false;
            var position = this.GetSystem<SurvivorPlayerSystem>().Position;
            string replacedWeapon = HasEmptySlot ? Weapons.EquippedPrimary.Id : Model.Slots[Model.LastWeaponSlot];
            float nearest = DefenseFacilitySystem.InteractionDistanceSquared;
            foreach (var candidate in Model.Pickups.Values)
            {
                float distance = (candidate.Position - position).sqrMagnitude;
                if (distance > nearest || candidate.WeaponId == replacedWeapon ||
                    !Weapons.CanReachGroundWeapon(candidate.Position)) continue;
                if (distance == nearest && pickup.Id != null && string.CompareOrdinal(candidate.Id, pickup.Id) >= 0) continue;
                nearest = distance;
                pickup = candidate;
            }
            return pickup.Id != null;
        }

        /// <summary>切换到有武器的槽位。步枪弹药和攻击冷却由战斗系统保留。</summary>
        internal bool TrySelectSlot(int slot)
        {
            if (!CanInteract || slot < 0 || slot >= Model.Slots.Length || slot == ActiveSlot ||
                !Weapons.TryEquipDefenseWeapon(Model.Slots[slot])) return false;
            Model.LastWeaponSlot = slot;
            this.SendEvent(new DefenseSoundCueEvent(DefenseSoundCueKind.WeaponSwitch));
            return true;
        }

        /// <summary>快捷键在空手和上一次手持武器间切换。</summary>
        internal bool TryToggleFists() => Weapons.IsDefenseUnarmed
            ? TrySelectSlot(Model.LastWeaponSlot)
            : TrySelectFists();

        /// <summary>直接选中拳头槽，不改变持有的两把武器。</summary>
        internal bool TrySelectFists()
        {
            if (!CanInteract || !Weapons.TryEquipDefenseFists()) return false;
            this.SendEvent(new DefenseSoundCueEvent(DefenseSoundCueKind.WeaponSwitch));
            return true;
        }

        /// <summary>优先补空槽，满槽时将换下的手持武器留在原位置。</summary>
        internal bool TryPickup(string pickupId)
        {
            if (!CanInteract || !TryGetNearby(out var pickup) || pickup.Id != pickupId ||
                !Weapons.CanEquipDefenseWeapon(pickup.WeaponId)) return false;
            int emptySlot = Array.IndexOf(Model.Slots, null);
            if (emptySlot >= 0)
            {
                Model.Slots[emptySlot] = pickup.WeaponId;
                Model.Pickups.Remove(pickup.Id);
                this.SendEvent(new DefenseSoundCueEvent(DefenseSoundCueKind.Pickup));
                return true;
            }

            int activeSlot = Model.LastWeaponSlot;
            string previous = Model.Slots[activeSlot];
            if (!definitions.ContainsKey(previous)) return false;
            if (!Weapons.TryEquipDefenseWeapon(pickup.WeaponId)) return false;
            Model.Slots[activeSlot] = pickup.WeaponId;
            Model.Pickups[pickup.Id] = new DefenseGroundWeaponPickup(pickup.Id, previous, pickup.Position);
            this.SendEvent(new DefenseSoundCueEvent(DefenseSoundCueKind.Pickup));
            return true;
        }

        /// <summary>暂停、阻塞界面和非战斗阶段都拒绝武器操作。</summary>
        private bool CanInteract => this.GetModel<DefenseRunModel>().Phase == DefenseRunPhase.Playing &&
            !UIHelper.HasUIOpen && this.GetModel<AppStateModel>().CurrentState.Value == AppState.Playing &&
            !this.GetSystem<SurvivorSystem>().Snapshot.Paused;

        internal string DisplayKey(string weaponId) => definitions.TryGetValue(weaponId, out var definition) ? definition.DisplayKey : string.Empty;
    }
}
