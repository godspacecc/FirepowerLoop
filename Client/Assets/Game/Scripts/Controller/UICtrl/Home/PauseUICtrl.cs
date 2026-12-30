using Cysharp.Threading.Tasks;
using QFramework;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game
{
    /// <summary>暂停界面控制器，负责处理继续、返回主菜单、设置和退出操作。</summary>
    public sealed class PauseUICtrl : BaseUICtrl
    {
        private PauseUI UI => BaseUI as PauseUI;
        /// <summary>离开请求处理期间不重复响应点击；关闭菜单不会取消地图切换。</summary>
        private bool leavingMap;
        protected override string Path() => "Home/Pause";
        public override UILayer Layer() => UILayer.Dialog;

        protected override void OnInit()
        {
            Bind(UI.BtnContinue, Resume);
            Bind(UI.BtnOnline, ReturnToMenu);
            Bind(UI.BtnSetting, () => UIHelper.ShowUI<SettingUICtrl>());

            Bind(UI.BtnExit, () => this.SendCommand<QuitGameCommand>());
            this.RegisterEvent<AppStateChangedEvent>(_ =>
            {
                if (this.GetModel<AppStateModel>().CurrentState.Value != AppState.Paused) Hide();
            }).UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<MapLoadingStartedEvent>(_ => Hide()).UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<MapCurrentReleasedEvent>(_ => Hide()).UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<LanguageChangedEvent>(_ =>
            {
                if (IsShow()) RefreshMenuActions();
            }).UnRegisterWhenGameObjectDestroyed(BaseUI);
        }

        /// <summary>每个 View 只绑定一次点击反馈；重复打开不会累计回调。</summary>
        private void Bind(Button button, UnityEngine.Events.UnityAction action)
        {
            button.onClick.AddListener(() =>
            {
                var audio = this.GetSystem<AudioSystem>();
                // 只降低暂停菜单的这次提示声，保留用户音量设置和其他界面音量。
                audio.SetSoundGain(audio.PlayUiSound(SoundNames.FoundationClick), .25f);
            });
            button.onClick.AddListener(action);
        }

        protected override void OnShow()
        {
            if (this.GetModel<AppStateModel>().CurrentState.Value != AppState.Paused)
            {
                Hide();
                return;
            }
            UI.BtnContinue.interactable = HasRecoverableWorld;

            RefreshMenuActions();
            // 显隐变化后立即由 Prefab 布局计算标题、按钮组与背景高度，避免首帧保留上一张地图的尺寸。
            LayoutRebuilder.ForceRebuildLayoutImmediate(UI.PausePanel);
        }

        private bool HasRecoverableWorld
        {
            get
            {
                var system = this.GetSystem<SurvivorSystem>();
                return !(system != null && system.Snapshot.Active && system.Snapshot.Finished)
                    && this.GetSystem<MapSceneSystem>().HasRecoverableCurrentWorld();
            }
        }

        /// <summary>街机暂停菜单提供继续和离开选项；离开完成前不重复响应点击。</summary>
        private void RefreshMenuActions()
        {
            bool canSaveDefense = DefenseRunSystem.IsPersistenceEnabled && this.GetModel<DefenseRunModel>()?.Active == true;
            bool replayWave = canSaveDefense && this.GetModel<DefenseWaveModel>().Phase == DefenseWavePhase.Assault;
            UI.OnlineActionText.text = canSaveDefense
                ? Loc.T(replayWave ? "ui.defense.save_exit_replay" : "ui.defense.save_exit") : Texts.PauseMainMenu;
            UI.BtnOnline.interactable = !leavingMap;
            UI.BtnContinue.interactable = !leavingMap && HasRecoverableWorld;
        }

        /// <summary>活动的幸存者先完成退场，再由场景流程显示主菜单。</summary>
        private void ReturnToMenu()
        {
            if (leavingMap) return;
            if (DefenseRunSystem.IsPersistenceEnabled && this.GetModel<DefenseRunModel>().Active)
            {
                SaveDefenseAsync().Forget();
                return;
            }
            if (this.GetSystem<SurvivorSystem>().Snapshot.Active)
            {
                LeaveSurvivorAsync().Forget();
                return;
            }

            Hide();
            UIHelper.ShowUI<StartUICtrl>();
        }

        private async UniTask SaveDefenseAsync()
        {
            if (leavingMap) return;
            var owner = UI;
            leavingMap = true;
            RefreshMenuActions();
            try
            {
                var account = this.GetSystem<OnlineAccountSystem>().Snapshot;
                var result = await this.GetSystem<SurvivorSceneFlowSystem>().SaveDefenseAndReturnToMenuAsync(account.PlayerId);
                if (!result.Success)
                {
                    if (owner != null && owner == UI) Show();
                    Notify.ShowFloatTips(SurvivorErrorText.Format(result.ErrorCode, result.ErrorDetail));
                }
            }
            finally
            {
                leavingMap = false;
                if (owner != null && owner == UI && IsShow()) RefreshMenuActions();
            }
        }
        /// <summary>退出幸存者对局时只结束当前对局，不保存或回退闯关进度。</summary>
        private async UniTask LeaveSurvivorAsync()
        {
            if (leavingMap) return;
            var owner = UI;
            leavingMap = true;
            RefreshMenuActions();
            try
            {
                var result = await this.GetSystem<SurvivorSceneFlowSystem>().ReturnToMenuAsync();
                if (!result.Success)
                {
                    if (owner != null && owner == UI && this.GetSystem<SurvivorSystem>().Snapshot.Active) Show();
                    if (result.ErrorCode != SurvivorErrorCode.EntryCancelled)
                        Notify.ShowMessage(Texts.PauseMainMenu, Texts.PauseErrorReturnMainMenuFailed);
                }
            }
            finally
            {
                leavingMap = false;
                if (owner != null && owner == UI && IsShow()) RefreshMenuActions();
            }
        }

        /// <summary>仅恢复完整活动世界；恢复失败保留暂停状态与菜单，不隐式读档。</summary>
        private void Resume()
        {
            if (HasRecoverableWorld &&
                this.GetSystem<AppStateSystem>().TryResume()) Hide();
        }

        protected override void OnHide()
        {
            var selected = EventSystem.current?.currentSelectedGameObject;
            if (selected != null && selected.transform.IsChildOf(UI.transform))
                EventSystem.current.SetSelectedGameObject(null);
        }
    }
}
