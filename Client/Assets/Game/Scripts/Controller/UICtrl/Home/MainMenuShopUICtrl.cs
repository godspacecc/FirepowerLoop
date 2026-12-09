using System;
using System.Linq;
using QFramework;
using UnityEngine;
using UnityEngine.EventSystems;
namespace Game
{
    /// <summary>呈现角色权威快照并提交购买或选择意图，不持有第二份钱包。</summary>
    public sealed class MainMenuShopUICtrl : BaseUICtrl
    {
        /// <summary>生成器绑定的当前界面。</summary>
        private MainMenuShopUI UI => (MainMenuShopUI)BaseUI;
        /// <summary>仅供当前列表绘制的一致性快照。</summary>
        private SurvivorCharacterProduct[] products = Array.Empty<SurvivorCharacterProduct>();
        /// <summary>按配置加载的幸存者头像，并由本控制器持有资源句柄。</summary>
        private SurvivorCharacterPortraitSet portraits;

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
        protected override void OnShow() { Refresh(); }
        /// <summary>重复打开也显式刷新，不依赖重复Show触发生命周期。</summary>
        public void RefreshContent() { Refresh(); }
        /// <summary>读取失败保留未知余额并清除旧商品，绝不伪造零金币。</summary>
        private void Refresh()
        {
            bool valid = this.GetSystem<SurvivorEconomySystem>().TryReadCharacterShop(out var snapshot, out var error);
            products = valid ? snapshot.Products : Array.Empty<SurvivorCharacterProduct>();
            UI.BalanceText.text = Loc.T("ui.shop.balance", valid ? snapshot.Balance.ToString("N0") : "—");
            UI.ErrorText.text = valid ? string.Empty : ErrorText(error);
            UI.Cards.totalCount = valid ? products.Length + 0 : 0;
            UI.Cards.RefreshCells();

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
            box.ActionText.text = product.Owned ? Loc.T("ui.character.owned") : Loc.T("ui.character.buy", product.Price.ToString("N0"));
            box.BtnAction.image.color = !product.Owned ? new Color(.70f, .55f, .27f) : new Color(.22f, .30f, .35f);
            box.BtnAction.interactable = !product.Owned;
            box.BtnAction.onClick.RemoveAllListeners();
            var owner = BaseUI;
            box.BtnAction.onClick.AddListener(() => {
                if (!IsShow() || owner == null || !ReferenceEquals(owner, BaseUI)) return;
                // 购买失败使用现有自动消失提示，商店保持打开，不遗留页面错误。
                if (!this.GetSystem<SurvivorEconomySystem>().TryPurchaseCharacter(product.Id, out var error))
                    Notify.ShowFloatTips(ErrorText(error));
                Refresh();
            });
        }
        /// <summary>错误码仅映射玩家文案，不泄露内部代码。</summary>
        private static string ErrorText(string error)
        {
            if (string.IsNullOrEmpty(error)) return string.Empty;
            string key = error == "wallet.insufficient" ? "insufficient" : error == "wallet.read_failed" ? "read_failed" : error == "character.not_owned" ? "not_owned" : "error";
            return Loc.T("ui.character." + key);
        }
        protected override void OnHide()
        {

            var selected = EventSystem.current?.currentSelectedGameObject;
            if (selected != null && selected.transform.IsChildOf(UI.transform)) EventSystem.current.SetSelectedGameObject(null);
        }
        protected override void OnUnload() { portraits?.Release(); portraits = null; products = Array.Empty<SurvivorCharacterProduct>(); }
    }
}
