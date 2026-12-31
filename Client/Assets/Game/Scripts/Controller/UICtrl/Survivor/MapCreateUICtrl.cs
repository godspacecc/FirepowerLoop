using System.Globalization;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>显示创造目录与本次摆放参数，确认后让据点 HUD 接管地面选址。</summary>
    public sealed class MapCreateUICtrl : BaseUICtrl
    {
        private MapCreateUI UI => (MapCreateUI)BaseUI;
        private MapBuildSystem MapBuild => this.GetSystem<MapBuildSystem>();
        private int selectedIndex = -1;
        private bool applyingDefaults;

        protected override string Path() => "Survivor/MapCreate";
        public override UILayer Layer() => UILayer.Dialog;

        protected override void OnInit()
        {
            UI.ItemList.AddItemRefreshListener(BindItem);
            UI.BtnClose.onClick.AddListener(Hide);
            UI.BtnPlace.onClick.AddListener(BeginPlacement);
            UI.BlocksMovementToggle.onValueChanged.AddListener(_ => RefreshPlacementControls());
            UI.DestructibleToggle.onValueChanged.AddListener(_ => RefreshPlacementControls());
            UI.DurabilityInput.onValueChanged.AddListener(_ => RefreshPlacementControls());
            this.RegisterEvent<LanguageChangedEvent>(_ =>
            {
                if (IsShow()) RefreshLabels();
            }).UnRegisterWhenGameObjectDestroyed(BaseUI);
        }

        protected override void OnShow()
        {
            RefreshLabels();
            UI.ItemList.totalCount = MapBuild.Catalog.Count;
            SelectItem(UI.ItemList.totalCount > 0 ? 0 : -1);
        }

        protected override void OnHide()
        {
            selectedIndex = -1;
            UI.ItemList.ClearCells();
        }

        private void BindItem(Transform root, int index)
        {
            var row = root.GetComponent<MapCreateItemBoxUI>();
            row.ModelImage.sprite = MapBuild.Catalog[index].Thumbnail;
            row.Selected.SetActive(index == selectedIndex);
            row.BtnSelect.onClick.RemoveAllListeners();
            row.BtnSelect.onClick.AddListener(() => SelectItem(index));
        }

        /// <summary>切换模型时用配置表预填属性，组件的开关视觉仍响应状态变化。</summary>
        private void SelectItem(int index)
        {
            if (index >= MapBuild.Catalog.Count || index < -1) return;
            if (index >= 0 && index == selectedIndex) return;
            selectedIndex = index;
            if (index >= 0)
            {
                var defaults = MapBuild.Catalog[index].Definition;
                applyingDefaults = true;
                UI.BlocksMovementToggle.isOn = defaults.BlocksMovement;
                UI.DestructibleToggle.isOn = defaults.IsDestructible;
                UI.DurabilityInput.SetTextWithoutNotify(
                    (defaults.InitialDurability > 0 ? defaults.InitialDurability : 1).ToString(CultureInfo.InvariantCulture));
                applyingDefaults = false;
            }
            RefreshLabels();
            UI.ItemList.RefreshCells();
            RefreshPlacementControls();
        }

        private void RefreshLabels()
        {
            UI.TitleText.text = Loc.T("ui.map_create.title");
            UI.CatalogText.text = Loc.T("ui.map_create.catalog");
            UI.BlocksMovementText.text = Loc.T("ui.map_create.blocks_movement");
            UI.DestructibleText.text = Loc.T("ui.map_create.destructible");
            UI.DurabilityText.text = Loc.T("ui.map_create.initial_durability");
            UI.PlaceText.text = Loc.T("ui.map_create.place");
            bool selected = selectedIndex >= 0 && selectedIndex < MapBuild.Catalog.Count;
            UI.ItemNameText.text = selected ? Loc.T(MapBuild.Catalog[selectedIndex].Definition.DisplayKey) : string.Empty;
            UI.ProjectPathLabel.text = selected ? Loc.T("ui.map_create.project_path") : string.Empty;
            UI.ProjectPathText.text = selected
                ? $"Assets/Game/{MapBuild.Catalog[selectedIndex].Definition.PrefabAddress}.prefab"
                : string.Empty;
        }

        private void RefreshPlacementControls()
        {
            if (applyingDefaults) return;
            bool hasItem = selectedIndex >= 0 && selectedIndex < MapBuild.Catalog.Count;
            UI.BlocksMovementToggle.interactable = hasItem;
            UI.DestructibleToggle.interactable = hasItem;
            UI.DurabilityRow.SetActive(hasItem && UI.DestructibleToggle.isOn);
            UI.BtnPlace.interactable = TryReadSelection(out _);
        }

        private bool TryReadSelection(out MapCreateSelection selection)
        {
            selection = default;
            if (!MapBuild.Enabled || selectedIndex < 0 || selectedIndex >= MapBuild.Catalog.Count) return false;
            bool destructible = UI.DestructibleToggle.isOn;
            int durability = 0;
            if (destructible && !int.TryParse(UI.DurabilityInput.text, NumberStyles.None,
                    CultureInfo.InvariantCulture, out durability))
                return false;
            selection = new MapCreateSelection(MapBuild.Catalog[selectedIndex], UI.BlocksMovementToggle.isOn,
                destructible, durability);
            return selection.IsValid;
        }

        private void BeginPlacement()
        {
            if (!TryReadSelection(out var selection)) return;
            Hide();
            UIHelper.GetUICtrl<DefenseHudUICtrl>()?.BeginCreatePlacement(selection);
        }
    }
}
