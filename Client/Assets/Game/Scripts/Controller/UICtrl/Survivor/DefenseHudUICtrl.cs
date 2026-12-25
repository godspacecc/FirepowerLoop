using System;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>显示据点防守状态并把建造、研究与补给操作交给各自系统。</summary>
    public sealed class DefenseHudUICtrl : BaseUICtrl
    {
        private DefenseHudUI UI => (DefenseHudUI)BaseUI;
        private const string Material = "building_material";
        private const string Medkit = "medkit";
        private const string TurretResearch = "research.turret.damage";
        private DefenseConfigCatalogDefinition config;

        protected override string Path() => "Survivor/DefenseHud";
        public override UILayer Layer() => UILayer.HUD;
        public override bool BlocksGame => false;

        protected override void OnInit()
        {
            UI.BtnBarricade.onClick.AddListener(() => Build("barricade"));
            UI.BtnTurret.onClick.AddListener(() => Build("turret"));
            UI.BtnResearch.onClick.AddListener(() => Act(() => this.GetSystem<DefenseResearchSystem>().TryResearch(TurretResearch)));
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

            var point = FindPoint();
            DefenseFacilityState facility = null;
            var facilities = this.GetModel<DefenseFacilityModel>();
            if (point?.FacilityInstanceId != null) facilities.Facilities.TryGetValue(point.FacilityInstanceId, out facility);
            UI.PointText.text = facility != null
                ? string.Format(Loc.T("ui.defense.point_occupied"), facility.Level, facility.Health, facility.MaxHealth)
                : Loc.T(point == null ? "ui.defense.point_far" : "ui.defense.point_near");
            var research = this.GetSystem<DefenseResearchSystem>();
            int barricade = BuildCost("barricade");
            int turret = BuildCost("turret");
            int unlock = 0, craft = 0, upgrade = 0;
            if (config != null)
            {
                foreach (var item in config.Researches) if (item.Id == TurretResearch) unlock = Cost(item.Cost);
                foreach (var item in config.Recipes) if (item.Id == Medkit) craft = Cost(item.Cost);
                if (facility != null)
                    foreach (var item in config.FacilityLevels)
                        if (item.FacilityId == facility.FacilityId && item.Level == facility.Level + 1) upgrade = Cost(item.UpgradeCost);
            }
            LabelCost(UI.BarricadeText, "ui.defense.barricade", barricade);
            LabelCost(UI.TurretText, "ui.defense.turret", turret);
            LabelCost(UI.ResearchText, "ui.defense.research", unlock);
            LabelCost(UI.UpgradeText, "ui.defense.upgrade", upgrade);
            LabelCost(UI.CraftText, "ui.defense.craft", craft);
            UI.UseText.text = Loc.T("ui.defense.use");
            bool available = CanAct && config != null;
            bool vacant = point != null && facility == null;
            UI.BtnBarricade.interactable = available && vacant && materials >= barricade;
            UI.BtnTurret.interactable = available && vacant && materials >= turret;
            UI.BtnResearch.interactable = available && !research.IsUnlocked(TurretResearch) && materials >= unlock;
            UI.BtnUpgrade.interactable = available && facility != null && upgrade > 0 && materials >= upgrade && research.CanUpgrade(facility.FacilityId);
            UI.BtnCraft.interactable = available && materials >= craft;
            var player = this.GetSystem<SurvivorPlayerSystem>();
            UI.BtnUse.interactable = available && crafting.Count(Medkit) > 0 && player.Health < player.MaximumHealth;
        }

        private int BuildCost(string id)
        {
            if (config != null)
                foreach (var item in config.Facilities)
                    if (item.Id == id) return Cost(item.BuildCost);
            return 0;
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
    }
}
