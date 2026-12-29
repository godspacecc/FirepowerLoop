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
        private const string Medkit = "medkit";
        private const string Barricade = "barricade";
        private const string Turret = "turret";
        private const string BaseTarget = "base";
        private DefenseConfigCatalogDefinition config;
        /// <summary>等待确认的据点或设施实例，避免确认时拆除后来选中的对象。</summary>
        private string pendingDemolition;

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
            UI.BtnDemolish.onClick.AddListener(RequestDemolition);
            UI.BtnRebuildBase.onClick.AddListener(() => Act(() =>
                FindPoint() == null && this.GetSystem<DefenseRunSystem>().TryRebuildBase()));
            UI.BtnCancelDemolition.onClick.AddListener(() =>
            {
                pendingDemolition = null;
                RefreshIfVisible();
            });
            UI.BtnConfirmDemolition.onClick.AddListener(ConfirmDemolition);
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

        protected override void OnHide()
        {
            config = null;
            pendingDemolition = null;
        }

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

        /// <summary>锁定当前可拆除目标，并在原面板显示预计返料。</summary>
        private void RequestDemolition()
        {
            if (!CanAct || config == null) return;
            var point = FindPoint();
            var target = point == null ? BaseTarget : point.FacilityInstanceId;
            if (TryGetDemolitionRefund(target, out _)) pendingDemolition = target;
            RefreshIfVisible();
        }

        /// <summary>确认时重新核对当前目标和权限，实际返料由系统按当前耐久结算。</summary>
        private void ConfirmDemolition()
        {
            var target = pendingDemolition;
            pendingDemolition = null;
            Act(() =>
            {
                var point = FindPoint();
                if (string.IsNullOrEmpty(target) || target != (point == null ? BaseTarget : point.FacilityInstanceId))
                    return false;
                return target == BaseTarget
                    ? this.GetSystem<DefenseRunSystem>().TryDemolishBase()
                    : this.GetSystem<DefenseFacilitySystem>().TryDemolish(target);
            });
        }

        private bool TryGetDemolitionRefund(string target, out int refund)
        {
            refund = 0;
            if (string.IsNullOrEmpty(target)) return false;
            return target == BaseTarget
                ? this.GetSystem<DefenseRunSystem>().TryGetBaseDemolitionRefund(out refund)
                : this.GetSystem<DefenseFacilitySystem>().TryGetDemolitionRefund(target, out refund);
        }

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
            float best = DefenseFacilitySystem.InteractionDistanceSquared;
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
            UI.BaseText.text = BaseStatus(run);
            var crafting = this.GetSystem<DefenseCraftingSystem>();
            int materials = this.GetSystem<DefenseSupplySystem>().Count(DefenseSupplySystem.BuildingMaterialId);
            UI.SupplyText.text = string.Format(Loc.T("ui.defense.materials"), materials, crafting.Count(Medkit));

            bool available = CanAct && config != null;
            var point = FindPoint();
            RefreshFacility(point, wave.Phase == DefenseWavePhase.Assault, available, materials);
            if (point == null) RefreshBase(run, available);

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
            UI.BtnDemolish.gameObject.SetActive(false);
            UI.BtnRebuildBase.gameObject.SetActive(false);
            UI.BtnCancelDemolition.gameObject.SetActive(false);
            UI.BtnConfirmDemolition.gameObject.SetActive(false);
            if (point == null) return;

            var facility = GetFacility(point);
            if (RefreshDemolition(point.FacilityInstanceId, FacilityLabel(facility?.FacilityId), available))
            {
                HideFacilityWork();
                return;
            }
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

        /// <summary>原址在附近且未选中固定建造点时，显示主据点状态与拆建入口。</summary>
        private void RefreshBase(DefenseRunModel run, bool available)
        {
            var position = this.GetSystem<SurvivorPlayerSystem>().Position;
            if (!run.Active || (position - DefenseRunSystem.BasePosition).sqrMagnitude >
                DefenseFacilitySystem.InteractionDistanceSquared)
            {
                pendingDemolition = null;
                return;
            }

            UI.FacilityPanel.SetActive(true);
            HideFacilityWork();
            if (RefreshDemolition(BaseTarget, Loc.T("ui.defense.base_name"), available)) return;
            UI.PointText.text = BaseStatus(run);
            if (run.BaseHealth > 0 || run.BaseBuildRemainingSeconds > 0f || config == null) return;
            UI.BtnRebuildBase.gameObject.SetActive(true);
            UI.BtnRebuildBase.interactable = available && this.GetSystem<DefenseRunSystem>().CanRebuildBase;
            UI.RebuildBaseText.text = Loc.T("ui.defense.rebuild_base", config.Rule.BaseBuildCost);
        }

        /// <summary>显示实时返料，条件失效时自动关闭确认。</summary>
        private bool RefreshDemolition(string target, string label, bool available)
        {
            bool canDemolish = TryGetDemolitionRefund(target, out var refund);
            bool confirming = available && canDemolish && pendingDemolition == target;
            if (!confirming) pendingDemolition = null;
            UI.BtnDemolish.gameObject.SetActive(canDemolish && !confirming);
            UI.BtnDemolish.interactable = available;
            UI.DemolishText.text = Loc.T("ui.defense.demolish_refund", refund);
            UI.BtnConfirmDemolition.gameObject.SetActive(confirming);
            UI.BtnCancelDemolition.gameObject.SetActive(confirming);
            if (confirming)
            {
                UI.PointText.text = Loc.T("ui.defense.demolish_prompt", label, refund);
                UI.ConfirmDemolitionText.text = Loc.T("ui.defense.demolish_confirm");
                UI.CancelDemolitionText.text = Texts.CommonCancel;
            }
            return confirming;
        }

        private void HideFacilityWork()
        {
            UI.BtnBarricade.gameObject.SetActive(false);
            UI.BtnTurret.gameObject.SetActive(false);
            UI.BtnResearch.gameObject.SetActive(false);
            UI.BtnUpgrade.gameObject.SetActive(false);
        }

        private static string BaseStatus(DefenseRunModel run)
        {
            if (run.BaseBuildRemainingSeconds > 0f)
                return Loc.T("ui.defense.base_rebuilding", Mathf.CeilToInt(run.BaseBuildRemainingSeconds));
            return run.BaseHealth > 0 || run.Phase == DefenseRunPhase.Failed
                ? Loc.T("ui.defense.base", run.BaseHealth, run.BaseMaxHealth)
                : Loc.T("ui.defense.base_vacant");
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
        private static string FacilityLabel(string facilityId, string status = null)
        {
            var name = facilityId switch
            {
                Barricade => Loc.T("ui.defense.barricade"),
                Turret => Loc.T("ui.defense.turret"),
                _ => null
            };
            if (string.IsNullOrEmpty(status)) return name;
            return name == null ? status : $"{name} · {status}";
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
