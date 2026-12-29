using System;
using QFramework;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>显示据点防守状态并把建造、研究与补给操作交给各自系统。</summary>
    public sealed class DefenseHudUICtrl : BaseUICtrl
    {
        private DefenseHudUI UI => (DefenseHudUI)BaseUI;
        private const string Material = "building_material";
        private const string Medkit = "medkit";
        private const string Barricade = "barricade";
        private const string Turret = "turret";
        private DefenseConfigCatalogDefinition config;

        protected override string Path() => "Survivor/DefenseHud";
        public override UILayer Layer() => UILayer.HUD;
        public override bool BlocksGame => false;

        protected override void OnInit()
        {
            UI.BtnBarricade.onClick.AddListener(() => Build(Barricade));
            UI.BtnTurret.onClick.AddListener(() => Build(Turret));
            UI.BtnResearch.onClick.AddListener(() => Act(ResearchNearbyFacility));
            UI.BtnUpgrade.onClick.AddListener(() => Act(() =>
                this.GetSystem<DefenseFacilitySystem>().TryUpgrade(FindPoint()?.FacilityInstanceId)));
            UI.BtnCraft.onClick.AddListener(() => Act(() => this.GetSystem<DefenseCraftingSystem>().TryCraft(Medkit)));
            UI.BtnUse.onClick.AddListener(() => Act(() => this.GetSystem<DefenseCraftingSystem>().TryConsume(Medkit)));
            this.RegisterEvent<SurvivorChangedEvent>(_ => RefreshIfVisible()).UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<LanguageChangedEvent>(_ => RefreshIfVisible()).UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<AppStateChangedEvent>(_ => RefreshIfVisible()).UnRegisterWhenGameObjectDestroyed(BaseUI);
        }

        protected override void OnShow()
        {
            this.GetUtility<IRuntimeConfigProvider>().TryGetDefense(out config, out _);
            Refresh();
        }

        protected override void OnHide() => config = null;

        /// <summary>仅在战斗可操作时接受操作。</summary>
        private bool CanAct => IsShow() && !UIHelper.HasUIOpen &&
            this.GetModel<AppStateModel>().CurrentState.Value == AppState.Playing &&
            this.GetModel<DefenseRunModel>().Phase == DefenseRunPhase.Playing;

        private void Act(Func<bool> action)
        {
            if (CanAct) action();
            RefreshIfVisible();
        }

        private void Build(string facilityId) => Act(() =>
        {
            var point = FindPoint();
            return point != null && this.GetSystem<DefenseFacilitySystem>().TryBuild(point.PointId, facilityId,
                this.GetModel<DefenseWaveModel>().Phase == DefenseWavePhase.Assault);
        });

        /// <summary>点击时重新确认当前设施及其下一等级的研究前置。</summary>
        private bool ResearchNearbyFacility()
        {
            var facility = GetFacility(FindPoint());
            var nextLevel = GetNextLevel(facility);
            var research = this.GetSystem<DefenseResearchSystem>();
            return !string.IsNullOrEmpty(nextLevel.ResearchId) && facility.UpgradeRemainingSeconds <= 0f &&
                !research.CanUpgrade(nextLevel) &&
                research.GetNextResearch(facility.FacilityId).Id == nextLevel.ResearchId &&
                research.TryResearchNext(facility.FacilityId);
        }

        /// <summary>选中玩家附近最近的固定点。</summary>
        private DefenseBuildPointState FindPoint()
        {
            float best = 9f;
            DefenseBuildPointState result = null;
            var position = this.GetSystem<SurvivorPlayerSystem>().Position;
            foreach (var point in this.GetModel<DefenseFacilityModel>().BuildPoints.Values)
            {
                var distance = (point.Position - position).sqrMagnitude;
                if (distance > best) continue;
                best = distance;
                result = point;
            }
            return result;
        }

        private void RefreshIfVisible()
        {
            if (IsShow()) Refresh();
        }

        private void Refresh()
        {
            var wave = this.GetModel<DefenseWaveModel>();
            var run = this.GetModel<DefenseRunModel>();
            var state = wave.Phase == DefenseWavePhase.Rest
                ? string.Format(Loc.T("ui.defense.rest"), Mathf.CeilToInt(wave.PhaseRemainingSeconds))
                : Loc.T("ui.defense.assault");
            UI.WaveText.text = string.Format(Loc.T("ui.defense.wave"), wave.WaveIndex, state);
            UI.BaseText.text = string.Format(Loc.T("ui.defense.base"), run.BaseHealth, run.BaseMaxHealth);
            var crafting = this.GetSystem<DefenseCraftingSystem>();
            int materials = this.GetSystem<DefenseSupplySystem>().Count(Material);
            UI.SupplyText.text = string.Format(Loc.T("ui.defense.materials"), materials, crafting.Count(Medkit));

            bool available = CanAct && config != null;
            RefreshFacility(FindPoint(), wave.Phase == DefenseWavePhase.Assault, available, materials);

            int craft = 0;
            if (config != null)
                foreach (var item in config.Recipes) if (item.Id == Medkit) craft = Cost(item.Cost);
            LabelCost(UI.CraftText, "ui.defense.craft", craft);
            UI.UseText.text = Loc.T("ui.defense.use");
            UI.BtnCraft.interactable = available && materials >= craft;
            var player = this.GetSystem<SurvivorPlayerSystem>();
            UI.BtnUse.interactable = available && crafting.Count(Medkit) > 0 && player.Health < player.MaximumHealth;
        }

        /// <summary>只呈现当前点位对应的设施状态和下一步操作。</summary>
        private void RefreshFacility(DefenseBuildPointState point, bool inAssault, bool available, int materials)
        {
            UI.FacilityPanel.SetActive(point != null);
            if (point == null) return;

            var facility = GetFacility(point);
            if (facility != null)
            {
                var status = Loc.T("ui.defense.point_occupied", facility.Level, facility.Health, facility.MaxHealth);
                UI.PointText.text = FacilityLabel(facility.FacilityId, status);
            }
            else
            {
                var status = Loc.T("ui.defense.point_near");
                UI.PointText.text = point.PendingFacilityId == null ? status : FacilityLabel(point.PendingFacilityId, status);
            }

            RefreshBuildOption(UI.BtnBarricade, UI.BarricadeText, Barricade, "ui.defense.barricade", point,
                inAssault, available, materials);
            RefreshBuildOption(UI.BtnTurret, UI.TurretText, Turret, "ui.defense.turret", point,
                inAssault, available, materials);

            var research = this.GetSystem<DefenseResearchSystem>();
            var nextLevel = GetNextLevel(facility);
            float upgradeRemaining = facility?.UpgradeRemainingSeconds ?? 0f;
            bool canResearch = upgradeRemaining <= 0f && !string.IsNullOrEmpty(nextLevel.ResearchId) &&
                !research.CanUpgrade(nextLevel);
            var nextResearch = canResearch ? research.GetNextResearch(facility.FacilityId) : default;
            bool showResearch = canResearch && nextResearch.Id == nextLevel.ResearchId;
            int researchCost = Cost(nextResearch.Cost);
            RefreshWorkButton(UI.BtnResearch, UI.ResearchText, showResearch, nextResearch.DisplayKey, researchCost,
                available && materials >= researchCost && this.GetModel<DefenseResearchModel>().PendingResearchId == null,
                "ui.defense.researching", research.RemainingSeconds(nextResearch.Id));

            bool upgradeUnlocked = nextLevel.UpgradeSeconds > 0 && research.CanUpgrade(nextLevel);
            int upgradeCost = Cost(nextLevel.UpgradeCost);
            RefreshWorkButton(UI.BtnUpgrade, UI.UpgradeText, upgradeRemaining > 0f || upgradeUnlocked,
                "ui.defense.upgrade", upgradeCost, available && upgradeUnlocked && materials >= upgradeCost,
                "ui.defense.upgrading", upgradeRemaining);
        }

        /// <summary>空点显示建造选项，施工点仅显示正在施工的设施。</summary>
        private void RefreshBuildOption(Button button, TMPro.TextMeshProUGUI label, string facilityId, string labelKey,
            DefenseBuildPointState point, bool inAssault, bool available, int materials)
        {
            var option = default(DefenseFacilityDefinition);
            bool empty = point.FacilityInstanceId == null && point.PendingFacilityId == null;
            bool canBuild = empty && this.GetSystem<DefenseFacilitySystem>()
                .TryGetBuildOption(point.PointId, facilityId, inAssault, out option);
            bool building = point.PendingFacilityId == facilityId;
            int cost = Cost(option.BuildCost);
            RefreshWorkButton(button, label, canBuild || building, labelKey, cost,
                available && canBuild && materials >= cost, "ui.defense.building",
                building ? point.BuildRemainingSeconds : 0f);
        }

        /// <summary>从当前固定点读取已经建成的设施。</summary>
        private DefenseFacilityState GetFacility(DefenseBuildPointState point)
        {
            if (point?.FacilityInstanceId == null) return null;
            this.GetModel<DefenseFacilityModel>().Facilities.TryGetValue(point.FacilityInstanceId, out var facility);
            return facility;
        }

        /// <summary>按设施自身的等级匹配下一等级配置。</summary>
        private DefenseFacilityLevelDefinition GetNextLevel(DefenseFacilityState facility)
        {
            if (config != null && facility != null)
                foreach (var item in config.FacilityLevels)
                    if (item.FacilityId == facility.FacilityId && item.Level == facility.Level + 1) return item;
            return default;
        }

        /// <summary>在点位状态中沿用建造按钮的本地化设施名称。</summary>
        private static string FacilityLabel(string facilityId, string status)
        {
            return facilityId switch
            {
                Barricade => $"{Loc.T("ui.defense.barricade")} · {status}",
                Turret => $"{Loc.T("ui.defense.turret")} · {status}",
                _ => status
            };
        }

        private static int Cost(string value)
        {
            var parts = value?.Split(':');
            return parts?.Length == 2 && int.TryParse(parts[1], out int count) ? count : 0;
        }

        private static void LabelCost(TMPro.TextMeshProUGUI label, string key, int cost)
        {
            var name = Loc.T(key);
            label.text = cost > 0 ? string.Format(Loc.T("ui.defense.cost"), name, cost) : name;
        }

        /// <summary>进行中的操作在原按钮显示剩余秒数，并暂停接受重复操作。</summary>
        private static void RefreshWorkButton(Button button, TMPro.TextMeshProUGUI label, bool visible,
            string idleKey, int cost, bool canStart, string workKey, float remainingSeconds)
        {
            button.gameObject.SetActive(visible);
            if (!visible) return;
            bool working = remainingSeconds > 0f;
            button.interactable = canStart && !working;
            if (working)
                label.text = Loc.T(workKey, Mathf.CeilToInt(remainingSeconds));
            else
                LabelCost(label, idleKey, cost);
        }
    }
}
