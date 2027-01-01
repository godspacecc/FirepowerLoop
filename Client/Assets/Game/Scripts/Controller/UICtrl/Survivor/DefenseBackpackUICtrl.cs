using System.Collections.Generic;
using QFramework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game
{
    /// <summary>显示本局备用武器与建材，并将整理操作提交给背包和武器系统。</summary>
    public sealed class DefenseBackpackUICtrl : BaseUICtrl
    {
        private static readonly Color EmptyColor = new Color32(37, 45, 50, 255);
        private static readonly Color WeaponColor = new Color32(60, 58, 49, 255);
        private static readonly Color SelectedColor = new Color32(54, 86, 77, 255);
        private static readonly Color UnselectedQuickColor = new Color32(40, 49, 54, 255);
        private static readonly Color HeldColor = new Color32(55, 59, 51, 255);
        private DefenseBackpackUI UI => (DefenseBackpackUI)BaseUI;
        private DefenseBackpackSystem Backpack => this.GetSystem<DefenseBackpackSystem>();
        private DefenseGroundWeaponSystem Weapons => this.GetSystem<DefenseGroundWeaponSystem>();
        private int selectedSlot = -1;
        private int quickSlot;
        private int dragSlot = -1;

        protected override string Path() => "Survivor/DefenseBackpack";
        public override UILayer Layer() => UILayer.Dialog;

        protected override void OnInit()
        {
            UI.BtnClose.onClick.AddListener(Hide);
            UI.BtnQuick1.onClick.AddListener(() => SelectQuickSlot(0));
            UI.BtnQuick2.onClick.AddListener(() => SelectQuickSlot(1));
            UI.BtnSwap.onClick.AddListener(SwapWeapon);
            UI.BtnDrop.onClick.AddListener(DropWeapon);
            UI.Grid.AddItemRefreshListener(BindSlot);
            this.RegisterEvent<LanguageChangedEvent>(_ =>
            {
                if (IsShow()) Refresh();
            }).UnRegisterWhenGameObjectDestroyed(BaseUI);
        }

        protected override void OnShow()
        {
            selectedSlot = -1;
            dragSlot = -1;
            quickSlot = Mathf.Max(0, Weapons.ActiveSlot);
            Refresh();
            UI.Grid.GetComponentInParent<ScrollRect>().verticalNormalizedPosition = 1f;
        }

        protected override void OnHide()
        {
            var events = EventSystem.current;
            if (events?.currentSelectedGameObject != null &&
                events.currentSelectedGameObject.transform.IsChildOf(UI.transform))
                events.SetSelectedGameObject(null);
            dragSlot = -1;
            selectedSlot = -1;
            UI.Grid.ClearCells();
        }

        /// <summary>从权威格子重新绑定内容，使用现有物资计数。</summary>
        private void Refresh()
        {
            int occupied = 0;
            for (int index = 0; index < Backpack.Capacity; index++)
                if (Backpack.WeaponInSlot(index) != null) occupied++;

            UI.UsageText.text = Loc.T("ui.defense.backpack.used", occupied, Backpack.Capacity);
            int materials = this.GetSystem<DefenseSupplySystem>().Count(DefenseSupplySystem.BuildingMaterialId);
            UI.MaterialsText.text = Loc.T("ui.defense.backpack.material_count", materials);
            UI.Grid.totalCount = Backpack.Capacity;
            UI.Grid.RefreshCells();

            BindQuickSlot(0, UI.BtnQuick1, UI.QuickText1, UI.QuickHeld1);
            BindQuickSlot(1, UI.BtnQuick2, UI.QuickText2, UI.QuickHeld2);

            string selected = Backpack.WeaponInSlot(selectedSlot);
            UI.SelectionText.text = selected == null
                ? Loc.T("ui.defense.backpack.select_weapon")
                : Loc.T("ui.defense.backpack.selected", WeaponName(selected));
            UI.BtnSwap.interactable = selected != null;
            UI.BtnDrop.interactable = selected != null;
        }

        private void BindQuickSlot(int index, Button button, TMP_Text title, GameObject heldBadge)
        {
            var weapon = Weapons.InstanceInSlot(index);
            string weaponId = weapon?.Id;
            bool isHeld = Weapons.ActiveSlot == index && weaponId != null;
            title.text = (index + 1) + "    " + (weaponId == null
                ? Loc.T("ui.defense.backpack.empty")
                : WeaponName(weaponId) + "    " + DefenseHudUICtrl.WeaponDurabilityText(weapon));
            button.image.color = index == quickSlot ? SelectedColor : isHeld ? HeldColor : UnselectedQuickColor;
            heldBadge.SetActive(isHeld);
        }

        private string WeaponName(string weaponId)
        {
            string key = Weapons.DisplayKey(weaponId);
            return string.IsNullOrEmpty(key) ? weaponId : Loc.T(key);
        }

        private void BindSlot(Transform item, int index)
        {
            var view = item.GetComponent<DefenseBackpackSlotBoxUI>();
            var weapon = Backpack.InstanceInSlot(index);
            string weaponId = weapon?.Id;
            DefenseHudUICtrl.RenderWeaponDurability(weapon, view.DurabilityText, view.DurabilityFill);
            view.WeaponText.text = weaponId == null ? string.Empty : WeaponName(weaponId);
            view.Background.color = index == selectedSlot && weaponId != null
                ? SelectedColor
                : weaponId != null ? WeaponColor : EmptyColor;
            view.BtnSelect.onClick.RemoveAllListeners();
            view.BtnSelect.interactable = weaponId != null;
            if (weaponId != null)
                view.BtnSelect.onClick.AddListener(() => SelectSlot(index));

            var trigger = item.GetComponent<EventTrigger>();
            trigger.triggers.Clear();
            AddTrigger(trigger, EventTriggerType.Scroll, data => UI.Grid.GetComponentInParent<ScrollRect>().OnScroll((PointerEventData)data));
            if (weaponId == null) return;

            AddTrigger(trigger, EventTriggerType.BeginDrag, _ => dragSlot = index);
            AddTrigger(trigger, EventTriggerType.EndDrag, data => FinishDrag((PointerEventData)data));
        }

        private static void AddTrigger(EventTrigger trigger, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> handler)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(handler);
            trigger.triggers.Add(entry);
        }

        private void SelectSlot(int slot)
        {
            selectedSlot = slot;
            Refresh();
        }

        private void SelectQuickSlot(int slot)
        {
            quickSlot = slot;
            Refresh();
        }

        /// <summary>仅在同一网格的有效目标格上释放拖动时执行移动或交换。</summary>
        private void FinishDrag(PointerEventData data)
        {
            int source = dragSlot;
            dragSlot = -1;
            var target = data.pointerCurrentRaycast.gameObject?.GetComponentInParent<DefenseBackpackSlotBoxUI>();
            if (source < 0 || target == null || target.transform.parent != UI.Grid.transform) return;

            int destination = target.transform.GetSiblingIndex();
            if (Backpack.TryMove(source, destination))
            {
                selectedSlot = destination;
                Refresh();
            }
        }

        private void SwapWeapon()
        {
            if (!Weapons.TrySwapBackpackWeapon(selectedSlot, quickSlot))
                Notify.ShowFloatTips(Loc.T("ui.defense.backpack.unavailable"));
            if (Backpack.WeaponInSlot(selectedSlot) == null) selectedSlot = -1;
            Refresh();
        }

        private void DropWeapon()
        {
            if (Weapons.TryDropBackpackWeapon(selectedSlot))
            {
                selectedSlot = -1;
                this.GetSystem<SurvivorSceneFlowSystem>().RefreshDefenseWorld();
            }
            else
            {
                Notify.ShowFloatTips(Loc.T("ui.defense.backpack.unavailable"));
            }

            Refresh();
        }
    }
}
