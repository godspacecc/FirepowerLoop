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
        private DefenseBackpackSystem Backpack => this.GetSystem<DefenseBackpackSystem>();
        private readonly Dictionary<string, DefenseGroundWeaponDefinition> definitions = new();
        private IUnRegister defeated;

        /// <summary>空手使用独立拳头槽，两个携带槽的索引保持不变。</summary>
        internal const int FistSlot = -1;
        internal int ActiveSlot => Weapons.IsDefenseUnarmed ? FistSlot : Model.LastWeaponSlot;
        internal bool HasEmptySlot => Array.IndexOf(Model.Slots, null) >= 0;
        internal bool HasBackpackRoom => Backpack?.HasRoom == true;
        internal bool CanOpenBackpack => CanInteract && Backpack?.Capacity > 0;
        internal string WeaponInSlot(int slot) => InstanceInSlot(slot)?.Id;
        internal DefenseWeaponInstance InstanceInSlot(int slot) => Model.Slots[slot];
        /// <summary>只允许提交当前出鞘的武器，空手槽不会被提交。</summary>
        internal string HeldWeaponId => ActiveSlot == FistSlot ? null : WeaponInSlot(Model.LastWeaponSlot);
        internal IEnumerable<DefenseGroundWeaponDefinition> Recipes
        {
            get
            {
                foreach (var definition in definitions.Values)
                    if (definition.WorkshopResearchSeconds > 0) yield return definition;
            }
        }

        internal DefenseGroundWeaponDefinition Recipe(string id) =>
            id != null && definitions.TryGetValue(id, out var entry) && entry.WorkshopResearchSeconds > 0
                ? entry : null;

        /// <summary>提交后切到空手，另一随身武器和槽位保持不变。</summary>
        internal bool TryHandInHeldWeapon(string id)
        {
            if (id == null || HeldWeaponId != id || !Weapons.TryEquipDefenseFists()) return false;
            Model.Slots[Model.LastWeaponSlot] = null;
            return true;
        }

        /// <summary>打造完成后沿用正式武器拾取物，在玩家脚边交付。</summary>
        internal void DropCraftedWeapon(string weaponId, Vector2 position)
        {
            if (!definitions.TryGetValue(weaponId, out var definition)) return;
            string id = "workshop." + Guid.NewGuid().ToString("N");
            Model.Pickups.Add(id, new DefenseGroundWeaponPickup(id,
                new DefenseWeaponInstance(weaponId, definition.MaxDurability), position));
        }

        protected override void OnInit() => defeated = this.RegisterEvent<SurvivorEnemyDefeatedEvent>(OnEnemyDefeated);
        protected override void OnDeinit() { defeated?.UnRegister(); Stop(); }

        /// <summary>清空携带槽，按本局地图注册地面武器和敌人掉落。</summary>
        internal void Begin(DefenseConfigCatalogDefinition config, string mapId)
        {
            Stop();
            foreach (var entry in config.GroundWeapons)
            {
                if (entry.MapId != mapId) continue;
                definitions.Add(entry.WeaponId, entry);
                if (!entry.SpawnOnMap) continue;
                string id = "map." + entry.WeaponId;
                Model.Pickups.Add(id, new DefenseGroundWeaponPickup(id,
                    new DefenseWeaponInstance(entry.WeaponId, entry.MaxDurability), entry.Position));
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
                string.IsNullOrEmpty(evt.CarriedWeaponId) || !definitions.TryGetValue(evt.CarriedWeaponId, out var definition)) return;
            string id = "enemy." + evt.EnemyId;
            if (Model.Pickups.ContainsKey(id)) return;
            Model.Pickups.Add(id, new DefenseGroundWeaponPickup(id,
                new DefenseWeaponInstance(evt.CarriedWeaponId, definition.MaxDurability), evt.Position));
        }

        /// <summary>在可见且可达的武器里选择最近目标。</summary>
        internal bool TryGetNearby(out DefenseGroundWeaponPickup pickup)
        {
            pickup = default;
            if (this.GetModel<DefenseRunModel>().Phase != DefenseRunPhase.Playing) return false;
            var position = this.GetSystem<SurvivorPlayerSystem>().Position;
            float nearest = DefenseFacilitySystem.InteractionDistanceSquared;
            foreach (var candidate in Model.Pickups.Values)
            {
                float distance = (candidate.Position - position).sqrMagnitude;
                if (distance > nearest || !Weapons.CanReachGroundWeapon(candidate.Position)) continue;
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
                Model.Slots[slot] is not { IsBroken: false } weapon || !Weapons.TryEquipDefenseWeapon(weapon.Id)) return false;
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

        /// <summary>首把武器自动装备，之后优先补空槽，满槽时尝试放进背包。</summary>
        internal bool TryPickup(string pickupId)
        {
            if (!CanInteract || !TryGetNearby(out var pickup) || pickup.Id != pickupId ||
                !Weapons.CanEquipDefenseWeapon(pickup.WeaponId)) return false;
            int emptySlot = Array.IndexOf(Model.Slots, null);
            if (emptySlot >= 0)
            {
                if (!pickup.Weapon.IsBroken && Model.Slots[Model.LastWeaponSlot] == null)
                {
                    if (!Weapons.TryEquipDefenseWeapon(pickup.WeaponId)) return false;
                    Model.LastWeaponSlot = emptySlot;
                }
                Model.Slots[emptySlot] = pickup.Weapon;
            }
            else if (Backpack?.TryAdd(pickup.Weapon) != true)
                return false;

            Model.Pickups.Remove(pickup.Id);
            this.GetSystem<DefenseWorkshopSystem>()?.Discover(pickup.WeaponId);
            this.SendEvent(new DefenseSoundCueEvent(DefenseSoundCueKind.Pickup));
            return true;
        }

        /// <summary>把背包武器与指定快捷槽交换，必要时同步切换手持武器。</summary>
        internal bool TrySwapBackpackWeapon(int backpackSlot, int weaponSlot)
        {
            if (!CanManageWeapons || weaponSlot < 0 || weaponSlot >= Model.Slots.Length) return false;
            var incoming = Backpack?.InstanceInSlot(backpackSlot);
            if (incoming == null) return false;
            var outgoing = Model.Slots[weaponSlot];

            bool held = ActiveSlot == weaponSlot;
            if (!Weapons.CanEquipDefenseWeapon(incoming.Id)) return false;
            if (held && !(incoming.IsBroken ? Weapons.TryEquipDefenseFists() : Weapons.TryEquipDefenseWeapon(incoming.Id)))
                return false;
            Model.Slots[weaponSlot] = incoming;
            Backpack.ReplaceWeapon(backpackSlot, outgoing);
            if (held) this.SendEvent(new DefenseSoundCueEvent(DefenseSoundCueKind.WeaponSwitch));
            return true;
        }

        /// <summary>将包内武器移到玩家脚边，继续沿用已有地面拾取表现。</summary>
        internal bool TryDropBackpackWeapon(int backpackSlot)
        {
            if (!CanManageWeapons) return false;
            var weapon = Backpack?.InstanceInSlot(backpackSlot);
            if (weapon == null || !definitions.ContainsKey(weapon.Id)) return false;

            string id = "backpack." + Guid.NewGuid().ToString("N");
            var position = this.GetSystem<SurvivorPlayerSystem>().Position;
            Model.Pickups.Add(id, new DefenseGroundWeaponPickup(id, weapon, position));
            Backpack.ReplaceWeapon(backpackSlot, null);
            return true;
        }

        /// <summary>一次有效攻击磨损当前武器，损坏后收起武器并保留原槽。</summary>
        internal void WearHeldWeapon()
        {
            if (ActiveSlot == FistSlot || Model.Slots[Model.LastWeaponSlot]?.Wear() != true) return;
            if (Weapons.TryEquipDefenseFists())
                this.SendEvent(new DefenseSoundCueEvent(DefenseSoundCueKind.WeaponSwitch));
        }

        /// <summary>地面操作和快捷键服从阻断界面，背包面板可在自身可见时整理武器。</summary>
        private bool CanInteract => !UIHelper.HasUIOpen && CanManageWeapons;

        private bool CanManageWeapons => this.GetModel<DefenseRunModel>().Phase == DefenseRunPhase.Playing &&
            this.GetModel<AppStateModel>().CurrentState.Value == AppState.Playing &&
            !this.GetSystem<SurvivorSystem>().Snapshot.Paused;

        internal string DisplayKey(string weaponId) => definitions.TryGetValue(weaponId, out var definition) ? definition.DisplayKey : string.Empty;
    }
}
