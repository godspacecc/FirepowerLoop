using System;
using UnityEngine.EventSystems;

namespace Game
{
    /// <summary>显示新局的模式选项，并把选择交回主菜单。</summary>
    public sealed class GameModeSelectUICtrl : BaseUICtrl
    {
        private GameModeSelectUI UI => (GameModeSelectUI)BaseUI;
        /// <summary>当前主菜单会话提供的模式选择回调。</summary>
        private Action<bool> chooseMode;

        protected override string Path() => "Home/GameModeSelect";
        public override UILayer Layer() => UILayer.Dialog;

        /// <summary>绑定当前主菜单发起的请求。</summary>
        internal void Configure(Action<bool> choose) => chooseMode = choose;

        protected override void OnInit()
        {
            UI.BtnSurvivor.onClick.AddListener(() => Choose(false));
            UI.BtnDefense.onClick.AddListener(() => Choose(true));
            UI.BtnBack.onClick.AddListener(Hide);
        }

        protected override void OnShow() { }

        protected override void OnHide()
        {
            chooseMode = null;
            var selected = EventSystem.current?.currentSelectedGameObject;
            if (selected != null && selected.transform.IsChildOf(UI.transform))
                EventSystem.current.SetSelectedGameObject(null);
        }

        /// <summary>选角页打开期间忽略重复模式点击。</summary>
        private void Choose(bool defense)
        {
            if (IsShow() && UIHelper.GetUICtrl<SurvivorEntryUICtrl>()?.IsShow() != true &&
                UIHelper.GetUICtrl<DefenseMapSelectUICtrl>()?.IsShow() != true)
                chooseMode?.Invoke(defense);
        }
    }
}
