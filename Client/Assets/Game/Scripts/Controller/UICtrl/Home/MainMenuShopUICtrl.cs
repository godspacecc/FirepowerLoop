using System;
using System.Linq;
using QFramework;
using UnityEngine;
using UnityEngine.EventSystems;
namespace Game
{
    /// <summary>主菜单商店控制器，负责显示角色信息并提交购买和选择操作。</summary>
    public sealed class MainMenuShopUICtrl : BaseUICtrl
    {
        /// <summary>生成器绑定的当前界面。</summary>
        private MainMenuShopUI UI => (MainMenuShopUI)BaseUI;
        /// <summary>当前角色列表使用的数据副本。</summary>
        private SurvivorCharacterProduct[] products = Array.Empty<SurvivorCharacterProduct>();
        /// <summary>按角色配置加载的头像，由当前界面负责释放。</summary>
        private SurvivorCharacterPortraitSet portraits;
        /// <summary>同一次打开商店期间，列表或余额读取失败只浮动提示一次。</summary>
        private bool readFailureNotified;

        public override UILayer Layer() => UILayer.Dialog;
        protected override string Path() => "Home/MainMenuShop";
        protected override void OnInit()
        {
            portraits = new SurvivorCharacterPortraitSet();
            UI.BtnBack.onClick.AddListener(Hide);
            UI.BtnClose.onClick.AddListener(Hide);
            UI.Cards.AddItemRefreshListener(RenderCard);
            portraits.Load(this.GetUtility<IRuntimeConfigProvider>(), () =>
            {
                if (IsShow()) UI.Cards.RefreshCells();
            });

            this.RegisterEvent<LanguageChangedEvent>(_ => { if (IsShow()) Refresh(); }).UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<SurvivorChangedEvent>(_ => { if (IsShow()) Refresh(); }).UnRegisterWhenGameObjectDestroyed(BaseUI);
        }
        protected override void OnShow()
        {
            readFailureNotified = false;
            Refresh();
        }
        /// <summary>每次打开时刷新角色列表。</summary>
        public void RefreshContent() { Refresh(); }
        /// <summary>读取失败保留未知余额并清除旧商品，绝不伪造零金币。</summary>
        private void Refresh(bool showReadFailureTip = true)
        {
            bool valid = this.GetSystem<SurvivorEconomySystem>().TryReadCharacterShop(out var snapshot, out var errorCode,out var errorDetail);
            products = valid ? snapshot.Products : Array.Empty<SurvivorCharacterProduct>();
            UI.BalanceText.text = Texts.ShopBalance(valid ? snapshot.Balance.ToString("N0") : "—");
            string errorText = valid ? string.Empty : SurvivorErrorText.Format(errorCode, errorDetail);
            UI.ErrorText.text = errorText;
            UI.Cards.totalCount = valid ? products.Length + 0 : 0;
            UI.Cards.RefreshCells();
            if (!valid && !readFailureNotified)
            {
                readFailureNotified = true;
                if (showReadFailureTip) Notify.ShowFloatTips(errorText);
            }
        }
        /// <summary>每次复用重置所有文本、图片、选择、禁用状态和回调。</summary>
        private void RenderCard(Transform target, int index)
        {
            var product = products[index];
            var box = target.GetComponent<CharacterCardBoxUI>();
            int id = product.AppearanceId;
            box.NameText.text = Loc.T(product.NameKey);
            box.Portrait.sprite = portraits.Get(id);
            bool selected = false;
            box.Portrait.color = Color.white;
            box.SelectionOutline.effectColor = selected ? new Color(.95f,.76f,.33f) : new Color(.24f,.33f,.38f);
            box.ActionText.text = product.Owned ? Texts.CharacterOwned : Texts.CharacterBuy(product.Price.ToString("N0"));
            box.BtnAction.image.color = !product.Owned ? new Color(.70f, .55f, .27f) : new Color(.22f, .30f, .35f);
            box.BtnAction.interactable = !product.Owned;
            box.BtnAction.RemoveAllOnClickEvents();
            box.BtnAction.OnClickEvent(OnCharacterPurchase, product.Id, BaseUI);
        }

        /// <summary>购买卡片上的角色；忽略已隐藏或重新加载界面发出的旧点击。</summary>
        private void OnCharacterPurchase(object[] args)
        {
            var owner = args.GetArg<BaseUI>(1);
            if (!IsShow() || owner == null || !ReferenceEquals(owner, BaseUI)) return;
            // 购买失败使用现有自动消失提示，商店保持打开，不遗留页面错误。
            bool purchased = this.GetSystem<SurvivorEconomySystem>().TryPurchaseCharacter(
                args.GetArg<string>(0), out var errorCode, out var errorDetail);
            if (!purchased) Notify.ShowFloatTips(SurvivorErrorText.Format(errorCode, errorDetail));
            Refresh(showReadFailureTip: purchased);
        }
        protected override void OnHide()
        {

            var selected = EventSystem.current?.currentSelectedGameObject;
            if (selected != null && selected.transform.IsChildOf(UI.transform)) EventSystem.current.SetSelectedGameObject(null);
        }
        protected override void OnUnload() { portraits?.Release(); portraits = null; products = Array.Empty<SurvivorCharacterProduct>(); }
    }
}
