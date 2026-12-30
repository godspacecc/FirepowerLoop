using System;
using System.Linq;
using QFramework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game
{
    /// <summary>从已校验的据点防守配置渲染大厅建筑图鉴。</summary>
    public sealed class BuildingCodexUICtrl : BaseUICtrl
    {
        private BuildingCodexUI UI => (BuildingCodexUI)BaseUI;

        /// <summary>当前打开时所用的主据点规则和默认可建造设施。</summary>
        private DefenseRuleDefinition rule;
        private DefenseFacilityDefinition[] facilities = Array.Empty<DefenseFacilityDefinition>();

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
            UI.Entries.AddItemRefreshListener(RenderEntry);
            this.RegisterEvent<LanguageChangedEvent>(_ =>
            {
                if (IsShow())
                    UI.Entries.RefreshCells();
            }).UnRegisterWhenGameObjectDestroyed(BaseUI);
        }

        protected override void OnShow() => RefreshEntries();

        /// <summary>主据点默认可用，设施需有可建造的一级配置。本局研究不改变大厅图鉴。</summary>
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
            if (IsShow())
                RefreshEntries();
            Show();
        }

        /// <summary>先更新列表数量，再将滚动位置恢复到顶部。</summary>
        private void RefreshEntries()
        {
            UI.Entries.totalCount = 1 + facilities.Length;
            UI.Entries.RefreshCells();
            LayoutRebuilder.ForceRebuildLayoutImmediate(UI.Scroll.content);
            UI.Scroll.StopMovement();
            UI.Scroll.verticalNormalizedPosition = 1;
        }

        /// <summary>复用条目时完整覆盖名称、用途和费用。</summary>
        private void RenderEntry(Transform item, int index)
        {
            var row = item.GetComponent<BuildingCodexEntryBoxUI>();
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
        }
    }
}
