using System;
using QFramework;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Game
{
    /// <summary>呈现当前工坊的提交研究入口和可打造配方。</summary>
    public sealed class DefenseWorkshopUICtrl : BaseUICtrl
    {
        private DefenseWorkshopUI UI => (DefenseWorkshopUI)BaseUI;
        private DefenseWorkshopSystem Workshop => this.GetSystem<DefenseWorkshopSystem>();
        private DefenseGroundWeaponDefinition[] recipes = Array.Empty<DefenseGroundWeaponDefinition>();
        private string instanceId;
        private string submissionId;

        protected override string Path() => "Survivor/DefenseWorkshop";
        public override UILayer Layer() => UILayer.Dialog;

        /// <summary>由战斗 HUD 校验可用性后传入当前工坊实例。</summary>
        internal void Open(string workshopInstanceId)
        {
            instanceId = workshopInstanceId;
            Show();
        }

        protected override void OnInit()
        {
            UI.BtnClose.onClick.AddListener(Hide);
            UI.BtnSubmit.onClick.AddListener(Submit);
            UI.Entries.AddItemRefreshListener(BindRecipe);
            this.RegisterEvent<LanguageChangedEvent>(_ =>
            {
                if (IsShow()) Refresh();
            }).UnRegisterWhenGameObjectDestroyed(BaseUI);
        }

        protected override void OnShow()
        {
            Refresh();
            UI.Scroll.verticalNormalizedPosition = 1f;
        }

        private void Refresh()
        {
            var held = Workshop.HeldRecipe;
            submissionId = held?.WeaponId;
            var researching = Workshop.ResearchWeaponId;
            UI.ResearchStatus.text = researching != null
                ? Loc.T("ui.defense.workshop.researching",
                    Loc.T(this.GetSystem<DefenseGroundWeaponSystem>().DisplayKey(researching)),
                    Mathf.CeilToInt(Workshop.ResearchRemainingSeconds))
                : held != null
                    ? Loc.T("ui.defense.workshop.held", Loc.T(held.DisplayKey))
                    : Loc.T("ui.defense.workshop.no_sample");
            UI.BtnSubmit.interactable = Workshop.CanSubmit(instanceId, submissionId);
            recipes = Workshop.GetKnownRecipes();
            UI.EmptyRecipes.SetActive(recipes.Length == 0);
            UI.Entries.totalCount = recipes.Length;
            UI.Entries.RefreshCells();
        }

        private void Submit()
        {
            Workshop.TrySubmit(instanceId, submissionId);
            Refresh();
        }

        private void BindRecipe(Transform item, int index)
        {
            var row = item.GetComponent<DefenseWorkshopRecipeBoxUI>();
            var recipe = recipes[index];
            row.NameText.text = Loc.T(recipe.DisplayKey);
            row.CostText.text = Loc.T("ui.defense.build_material_cost", recipe.WorkshopCraftMaterials);
            row.BtnCraft.interactable = Workshop.CanCraft(instanceId, recipe.WeaponId);
            row.BtnCraft.onClick.RemoveAllListeners();
            row.BtnCraft.onClick.AddListener(() =>
            {
                if (Workshop.TryCraft(instanceId, recipe.WeaponId))
                    Notify.ShowFloatTips(Loc.T("ui.defense.workshop.crafted"));
                Refresh();
            });
        }

        protected override void OnHide()
        {
            var eventSystem = EventSystem.current;
            var selected = eventSystem?.currentSelectedGameObject;
            if (selected != null && selected.transform.IsChildOf(UI.transform))
                eventSystem.SetSelectedGameObject(null);
            UI.Entries.ClearCells();
            recipes = Array.Empty<DefenseGroundWeaponDefinition>();
            instanceId = null;
            submissionId = null;
        }
    }
}
