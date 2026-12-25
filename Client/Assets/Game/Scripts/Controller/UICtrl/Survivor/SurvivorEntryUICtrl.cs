using System;
using System.Linq;
using QFramework;
using UnityEngine;
using UnityEngine.EventSystems;
namespace Game
{
    /// <summary>幸存者入口控制器，负责显示角色选择并提交开局操作。</summary>
    public sealed class SurvivorEntryUICtrl : BaseUICtrl
    {
        /// <summary>生成器绑定的当前界面。</summary>
        private SurvivorEntryUI UI => (SurvivorEntryUI)BaseUI;
        /// <summary>当前角色列表使用的数据副本。</summary>
        private SurvivorCharacterProduct[] products = Array.Empty<SurvivorCharacterProduct>();
        /// <summary>按角色配置加载的头像，由当前界面负责释放。</summary>
        private SurvivorCharacterPortraitSet portraits;
        /// <summary>当前失败提示，语言变化时重新翻译。</summary>
        private SurvivorErrorCode errorCode;
        private string errorDetail;
        /// <summary>仅当前菜单会话有效的开局回调。</summary>
        private Action start;
        /// <summary>设置玩家确认角色后的开局操作，并刷新窗口内容。</summary>
        /// <param name="action">玩家确认角色后执行的操作。</param>
        public void Configure(Action action) { start = action; errorCode = SurvivorErrorCode.None; errorDetail = null; Refresh(); }
        /// <summary>提交前重验所有权并消费一次性回调；窗口转场由场景流统一执行。</summary>
        private void Begin()
        {
            if (!IsShow() || start == null) return;
            if (!TrySelectFromButton(this.GetModel<SurvivorModel>().SelectedCharacter)) return;
            var callback = start;
            start = null;
            UI.BtnStart.interactable = false;
            callback();
        }
        public override UILayer Layer() => UILayer.Dialog;
        protected override string Path() => "Survivor/SurvivorEntry";
        protected override void OnInit()
        {
            portraits = new SurvivorCharacterPortraitSet();
            UI.BtnBack.onClick.AddListener(Hide);
            UI.BtnClose.onClick.AddListener(Hide);
            UI.Cards.AddItemRefreshListener(RenderCard);
            UI.BtnStart.onClick.AddListener(Begin);
            portraits.Load(this.GetUtility<IRuntimeConfigProvider>(), OnPortraitsLoaded);
            this.RegisterEvent<LanguageChangedEvent>(OnLanguageChanged).UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<SurvivorChangedEvent>(OnSurvivorChanged).UnRegisterWhenGameObjectDestroyed(BaseUI);
        }
        /// <summary>头像加载完成时刷新正在显示的角色卡片。</summary>
        private void OnPortraitsLoaded() { if (IsShow()) UI.Cards.RefreshCells(); }
        /// <summary>语言变化时刷新正在显示的角色选择窗口。</summary>
        private void OnLanguageChanged(LanguageChangedEvent _) { if (IsShow()) Refresh(); }
        /// <summary>角色数据变化时刷新正在显示的角色选择窗口。</summary>
        private void OnSurvivorChanged(SurvivorChangedEvent _) { if (IsShow()) Refresh(); }
        protected override void OnShow() { start = null; this.GetSystem<SurvivorEconomySystem>().TryRestoreSelectedCharacter(out errorCode,out errorDetail); Refresh(); }
        /// <summary>每次打开时刷新角色列表。</summary>
        public void RefreshContent() { errorCode = SurvivorErrorCode.None; errorDetail = null; Refresh(); }
        /// <summary>读取失败保留未知余额并清除旧商品，绝不伪造零金币。</summary>
        private void Refresh(bool showInlineError = true)
        {
            bool valid = this.GetSystem<SurvivorEconomySystem>().TryReadCharacterShop(out var snapshot, out var readErrorCode,out var readErrorDetail);
            products = valid ? snapshot.Products : Array.Empty<SurvivorCharacterProduct>();
            UI.BalanceText.text = Texts.ShopBalance(valid ? snapshot.Balance.ToString("N0") : "—");
            UI.ErrorText.text = showInlineError
                ? SurvivorErrorText.Format(valid ? errorCode : readErrorCode, valid ? errorDetail : readErrorDetail)
                : string.Empty;
            UI.Cards.totalCount = valid ? products.Length + 1 : 0;
            UI.Cards.RefreshCells();
            UI.BtnStart.interactable = valid && start != null;
        }
        /// <summary>每次复用重置所有文本、图片、选择、禁用状态和回调。</summary>
        private void RenderCard(Transform target, int index)
        {
            var product = index == 0 ? new SurvivorCharacterProduct("", 0, 0, "ui.survivor.character.0", true) : products[index - 1];
            var box = target.GetComponent<CharacterCardBoxUI>();
            int id = product.AppearanceId;
            box.NameText.text = Loc.T(product.NameKey);
            box.Portrait.sprite = portraits.Get(id);
            bool selected = this.GetModel<SurvivorModel>().SelectedCharacter == id;
            box.Portrait.color = product.Owned ? Color.white : new Color(.35f,.35f,.35f);
            box.SelectionOutline.effectColor = selected ? new Color(.95f,.76f,.33f) : new Color(.24f,.33f,.38f);
            box.ActionText.text = !product.Owned ? Texts.CharacterLocked : selected ? Texts.CharacterSelected : Texts.CharacterSelect;
            box.BtnAction.image.color = selected ? new Color(.70f, .55f, .27f) : new Color(.22f, .30f, .35f);
            box.BtnAction.interactable = product.Owned;
            box.BtnAction.RemoveAllOnClickEvents();
            box.BtnAction.OnClickEvent(OnCharacterSelected, id, BaseUI);
        }
        /// <summary>选择卡片上的角色；忽略已经隐藏或重新加载的界面发出的旧点击。</summary>
        private void OnCharacterSelected(object[] args)
        {
            var owner = args.GetArg<BaseUI>(1);
            if (!IsShow() || owner == null || !ReferenceEquals(owner, BaseUI)) return;
            if (TrySelectFromButton(args.GetArg<int>(0))) Refresh();
        }

        /// <summary>提交按钮操作，失败时刷新角色列表并用通用弹窗提示玩家。</summary>
        private bool TrySelectFromButton(int appearanceId)
        {
            errorCode = SurvivorErrorCode.None;
            errorDetail = null;
            if (this.GetSystem<SurvivorEconomySystem>().TrySelectCharacter(appearanceId, out var selectionError, out var selectionDetail))
                return true;

            Refresh(showInlineError: false);
            Notify.ShowMessage(Texts.CharacterSelectTitle, SurvivorErrorText.Format(selectionError, selectionDetail));
            return false;
        }
        protected override void OnHide()
        {
            start = null;
            var selected = EventSystem.current?.currentSelectedGameObject;
            if (selected != null && selected.transform.IsChildOf(UI.transform)) EventSystem.current.SetSelectedGameObject(null);
        }
        protected override void OnUnload() { portraits?.Release(); portraits = null; start = null; products = Array.Empty<SurvivorCharacterProduct>(); }
    }
}
