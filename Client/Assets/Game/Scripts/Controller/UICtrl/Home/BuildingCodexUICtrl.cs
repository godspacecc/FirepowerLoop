using System;
using System.Linq;
using QFramework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game
{
    /// <summary>渲染据点建筑和已经成功撤离带出的武器图鉴。</summary>
    public sealed class BuildingCodexUICtrl : BaseUICtrl
    {
        private BuildingCodexUI UI => (BuildingCodexUI)BaseUI;

        /// <summary>当前打开时所用的主据点规则和默认可建造设施。</summary>
        private DefenseRuleDefinition rule;
        private DefenseFacilityDefinition[] facilities = Array.Empty<DefenseFacilityDefinition>();
        /// <summary>只显示正式存档里已经确认的发现与研究。</summary>
        private DefenseGroundWeaponDefinition[] weapons = Array.Empty<DefenseGroundWeaponDefinition>();
        private DefenseWeaponCodexSaveData weaponProgress;
        private bool showWeapons;

        public override UILayer Layer() => UILayer.Dialog;
        protected override string Path() => "Home/BuildingCodex";

        protected override BackgroundConfig GetBackgroundConfig() => new BackgroundConfig
        {
            ColorType = BackgroundColorType.Custom,
            CustomColor = new Color(0.043f, 0.078f, 0.078f),
            Alpha = 0.66f,
            ClickEffect = BackgroundClickEffect.None
        };

        protected override void OnInit()
        {
            UI.BtnClose.onClick.AddListener(Hide);
            UI.BtnBuildings.onClick.AddListener(() => SelectTab(false));
            UI.BtnWeapons.onClick.AddListener(() => SelectTab(true));
            UI.Entries.AddItemRefreshListener(RenderEntry);
            this.RegisterEvent<LanguageChangedEvent>(_ =>
            {
                if (IsShow())
                    UI.Entries.RefreshCells();
            }).UnRegisterWhenGameObjectDestroyed(BaseUI);
        }

        protected override void OnShow() => RefreshEntries();

        /// <summary>每次从大厅打开时读取当前玩家已经带出的武器记录。</summary>
        internal void Open(DefenseConfigCatalogDefinition config)
        {
            var buildableIds = config.FacilityLevels
                .Where(level => level.Level == 1 && string.IsNullOrEmpty(level.ResearchId))
                .Select(level => level.FacilityId)
                .ToHashSet(StringComparer.Ordinal);
            rule = config.Rule;
            facilities = config.Facilities
                .Where(facility => facility.BuildSeconds > 0 && buildableIds.Contains(facility.Id))
                .ToArray();
            var store = new DefenseWeaponCodexFileStore(this.GetSystem<OnlineAccountSystem>().Snapshot.PlayerId);
            if (store.TryRead(out weaponProgress, out var error))
                weapons = config.GroundWeapons
                    .Where(weapon => weaponProgress.Discovered.Contains(weapon.WeaponId))
                    .GroupBy(weapon => weapon.WeaponId, StringComparer.Ordinal)
                    .Select(group => group.First())
                    .ToArray();
            else
            {
                weapons = Array.Empty<DefenseGroundWeaponDefinition>();
                Log.Warning($"[BuildingCodexUICtrl] {error}");
            }
            showWeapons = false;
            if (IsShow())
                RefreshEntries();
            Show();
        }

        private void SelectTab(bool weaponsSelected)
        {
            showWeapons = weaponsSelected;
            RefreshEntries();
            if (showWeapons && weaponProgress == null)
                Notify.ShowFloatTips(Loc.T("ui.defense.codex.read_failed"));
        }

        /// <summary>先更新列表数量，再将滚动位置恢复到顶部。</summary>
        private void RefreshEntries()
        {
            UI.BtnBuildings.targetGraphic.color = showWeapons ? new Color(.17f, .29f, .27f) : new Color(.31f, .46f, .42f);
            UI.BtnWeapons.targetGraphic.color = showWeapons ? new Color(.31f, .46f, .42f) : new Color(.17f, .29f, .27f);
            UI.EmptyWeapons.SetActive(showWeapons && weaponProgress != null && weapons.Length == 0);
            UI.Entries.totalCount = showWeapons ? weapons.Length : 1 + facilities.Length;
            UI.Entries.RefreshCells();
            LayoutRebuilder.ForceRebuildLayoutImmediate(UI.Scroll.content);
            UI.Scroll.StopMovement();
            UI.Scroll.verticalNormalizedPosition = 1;
        }

        /// <summary>复用条目时完整覆盖名称、用途和费用。</summary>
        private void RenderEntry(Transform item, int index)
        {
            var row = item.GetComponent<BuildingCodexEntryBoxUI>();
            if (showWeapons)
            {
                var weapon = weapons[index];
                row.NameText.text = Loc.T(weapon.DisplayKey);
                row.DescriptionText.text = string.Empty;
                row.CostText.text = Loc.T(weaponProgress.Researched.Contains(weapon.WeaponId)
                    ? "ui.defense.codex.weapon_researched" : "ui.defense.codex.weapon_found");
                return;
            }
            if (index == 0)
            {
                row.NameText.text = Loc.T(rule.BaseDisplayKey);
                row.DescriptionText.text = Loc.T(rule.BaseDescriptionKey);
                row.CostText.text = Texts.DefenseCodexReconstructionCost(rule.BaseBuildCost);
                return;
            }

            var facility = facilities[index - 1];
            row.NameText.text = Loc.T(facility.DisplayKey);
            row.DescriptionText.text = Loc.T(facility.DescriptionKey);
            int materials = DefenseFacilitySystem.BuildingMaterials(facility.BuildCost);
            if (materials > 0)
                row.CostText.text = Texts.DefenseCodexConstructionCost(materials);
            else
                row.CostText.text = string.IsNullOrWhiteSpace(facility.BuildCost)
                    ? Texts.DefenseCodexFree
                    : "—";
        }

        protected override void OnHide()
        {
            var eventSystem = EventSystem.current;
            var selected = eventSystem?.currentSelectedGameObject;
            if (selected != null && selected.transform.IsChildOf(UI.transform))
                eventSystem.SetSelectedGameObject(null);

            UI.Entries.ClearCells();
            rule = default;
            facilities = Array.Empty<DefenseFacilityDefinition>();
            weapons = Array.Empty<DefenseGroundWeaponDefinition>();
            weaponProgress = null;
        }
    }
}
