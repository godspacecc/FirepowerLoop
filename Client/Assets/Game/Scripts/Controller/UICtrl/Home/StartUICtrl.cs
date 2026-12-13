using System;
using System.Collections.Generic;
using System.Threading;
using Boot;
using Cysharp.Threading.Tasks;
using QFramework;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Game
{
    /// <summary>
    /// 处理开始界面的按钮、点击音效和更新提示。
    /// </summary>
    public sealed class StartUICtrl : BaseUICtrl
    {
        /// <summary>手动检查未结束时，保持检查按钮不可点。</summary>
        private bool manualChecking;
        /// <summary>开始界面关闭后，取消它发起的版本检查。</summary>
        private UpdateCheckCancellationScope updateCheckScope;
        private StartUI UI => BaseUI as StartUI;

        public override UILayer Layer()
        {
            return UILayer.Dialog;
        }

        protected override string Path()
        {
            return "Home/Start";
        }

        protected override void OnInit()
        {
            UI.BtnContinue.gameObject.SetActive(false);
            BindMenuButton(UI.BtnNewGame, OpenCharacterSelection);
            BindMenuButton(UI.BtnShop, OnShopClick);
            BindMenuButton(UI.BtnCheckUpdate, OnCheckUpdateClick);
            BindMenuButton(UI.BtnSetting, OnSettingClick);
            BindMenuButton(UI.BtnExit, OnExitClick);
            this.RegisterEvent<LanguageChangedEvent>(OnLanguageChanged)
                .UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<ResourceUpdateChangedEvent>(OnResourceUpdateChanged)
                .UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<OnlineAccountAttentionEvent>(OnOnlineAccountAttention)
                .UnRegisterWhenGameObjectDestroyed(BaseUI);
        }

        /// <summary>按钮只绑定一次；点击时先播放音效，再执行对应操作。</summary>
        private void BindMenuButton(Button button, UnityAction action)
        {
            button.onClick.AddListener(PlayMenuClick);
            button.onClick.AddListener(action);
        }

        /// <summary>按钮点击时播放音效。</summary>
        private void PlayMenuClick()
        {
            this.GetSystem<AudioSystem>().PlayUiSound(SoundNames.FoundationClick);
        }

        protected override void OnShow()
        {
            EnsureUpdateCheckScope();
            var appState = this.GetModel<AppStateModel>().CurrentState.Value;
            if (appState != AppState.Paused)
            {
                Log.Error("[StartUICtrl] Start UI 只能在暂停状态显示。");
                Hide();
                return;
            }

            RefreshUpdateText();
            // 每次回到开始界面时检查版本；检查尚未结束时沿用结果，不弹窗也不安装。
            CheckUpdate(false).Forget();
        }

        protected override void OnHide()
        {
            manualChecking = false;
            CancelUpdateCheckScope();
        }

        protected override void OnUnload()
        {
            manualChecking = false;
            CancelUpdateCheckScope();
        }

        private void RefreshUpdateText()
        {
            if (UI == null)
            {
                return;
            }

            var snapshot = this.GetSystem<ResourceUpdateSystem>().Snapshot;
            var showUpdateStatus = manualChecking || snapshot.Status == ResourceUpdateStatus.Checking ||
                                   snapshot.Status == ResourceUpdateStatus.UpdateAvailable ||
                                   snapshot.Status == ResourceUpdateStatus.CheckFailed;
            UI.UpdateStatusText.gameObject.SetActive(showUpdateStatus);
            UI.UpdateStatusText.text = manualChecking ? Texts.StartUpdateGameChecking :
                showUpdateStatus ? FormatUpdateStatus(snapshot) : string.Empty;

            var showVersion = !string.IsNullOrWhiteSpace(snapshot.CurrentVersion);
            UI.VersionText.gameObject.SetActive(showVersion);
            UI.VersionText.text = showVersion ? $"v{snapshot.CurrentVersion}" : string.Empty;

            UI.BtnCheckUpdate.interactable = !manualChecking && snapshot.Status != ResourceUpdateStatus.Checking;
        }

        /// <summary>收到测试命令时打开在线登录界面。</summary>
        internal void OpenOnlineForTests()
        {
            OnlineLoginUICtrl.ShowForArcadeLobby();
        }

        /// <summary>新局开始前先选择角色；提交开局前确认开始界面仍在显示。</summary>
        private void OpenCharacterSelection()
        {
            if (!IsShow()) return;
            UIHelper.ShowUI<SurvivorEntryUICtrl>().Configure(() => {
                if (!IsShow()) return;
                StartSurvivorAsync().Forget();
            });
        }

        /// <summary>请求开始本局；如果失败，向玩家显示原因。</summary>
        private async UniTask StartSurvivorAsync()
        {
            var owner = BaseUI;
            try
            {
                var flow = this.GetSystem<SurvivorSceneFlowSystem>();
                var result = await flow.StartAsync();
                if (!result.Success && result.ErrorCode != SurvivorErrorCode.EntryCancelled)
                    Notify.ShowFloatTips(SurvivorErrorText.Format(result.ErrorCode,result.ErrorDetail));
            }
            catch (Exception exception)
            {
                Log.Error($"[StartUICtrl] 幸存者开局失败：{exception}");
                if (owner != null && ReferenceEquals(owner, BaseUI) && IsShow()) Notify.ShowFloatTips(Texts.SurvivorErrorOpen);
            }
        }

        /// <summary>只有当前本局可以继续时才解除暂停。</summary>
        internal static bool TryResumeCurrentWorld(MapSceneSystem mapSceneSystem, AppStateSystem appStateSystem)
        {
            return mapSceneSystem != null && appStateSystem != null &&
                   mapSceneSystem.HasRecoverableCurrentWorld() && appStateSystem.TryResume();
        }

        private void OnCheckUpdateClick()
        {
            CheckUpdate(true).Forget();
        }

        /// <summary>开始界面显示时才打开角色商店。</summary>
        private void OnShopClick()
        {
            if (!IsShow()) return;
            UIHelper.ShowUI<MainMenuShopUICtrl>().RefreshContent();
        }

        private void OnSettingClick()
        {
            UIHelper.ShowUI<SettingUICtrl>();
        }

        private void OnExitClick()
        {
            this.SendCommand<QuitGameCommand>();
        }

        private void OnLanguageChanged(LanguageChangedEvent evt)
        {
            RefreshUpdateText();
        }

        private void OnResourceUpdateChanged(ResourceUpdateChangedEvent evt)
        {
            if (evt.Snapshot.Status == ResourceUpdateStatus.NotChecked)
            {
                // 切换资源服务器后，不再显示旧服务器迟到的公告或更新结果。
                CancelUpdateCheckScope();
                if (IsShow()) EnsureUpdateCheckScope();
                manualChecking = false;
            }
            RefreshUpdateText();
        }


        /// <summary>在线账号失效或更换时显示提示。</summary>
        private void OnOnlineAccountAttention(OnlineAccountAttentionEvent evt)
        {
            Notify.ShowFloatTips(OnlineAccountText.Result(evt.Code));
        }

        /// <summary>手动检查时优先提示应用更新；页面关闭后不显示旧结果，检查期间不能重复点击。</summary>
        private async UniTask CheckUpdate(bool userInitiated)
        {
            if (userInitiated && manualChecking) return;
            var requestView = UI;
            EnsureUpdateCheckScope();
            var requestScope = updateCheckScope;
            requestScope.BeginRequest();
            var cancellationToken = requestScope.Token;
            if (userInitiated) { manualChecking = true; RefreshUpdateText(); }
            try
            {
                var result = await this.GetSystem<ResourceUpdateSystem>()
                    .CheckWithNoticeAsync(userInitiated, cancellationToken);
                if (requestView != UI || !IsShow() || cancellationToken.IsCancellationRequested) return;
                var snapshot = result.Snapshot;
                RefreshUpdateText();
                if (!userInitiated)
                {
                    return;
                }

                // 即使游戏内容已是最新，也要先提示应用本身有更新。
                if (result.ApplicationUpdate != null)
                {
                    ShowApplicationUpdate(result.ApplicationUpdate);
                    return;
                }

                if (result.WindowsUpdate != null)
                {
                    var manifest = result.WindowsUpdate;
                    UIHelper.ShowUI<ResourceUpdateMessageUICtrl>().SetContent(
                        Texts.StartUpdateApkAvailable,
                        Texts.StartUpdateApkContent(WindowsUpdateManifest.ReadInstalled()?.versionName ?? "?",
                            manifest.versionName, (manifest.sizeBytes / 1048576d).ToString("F1",
                            System.Globalization.CultureInfo.CurrentCulture)), RestartForUpdate);
                    return;
                }

                switch (snapshot.Status)
                {
                    case ResourceUpdateStatus.NoUpdate:
                        ShowNoUpdate(snapshot, result.Notice);
                        break;
                    case ResourceUpdateStatus.UpdateAvailable:
                        ShowUpdateAvailable(snapshot, result.Notice);
                        break;
                    case ResourceUpdateStatus.CheckFailed:
                        Log.Error($"[StartUICtrl] 资源更新检查失败：{snapshot.Error}");
                        if (snapshot.ResourceSource == BootResourceSource.BuiltinFallback)
                        {
                            Notify.ShowFloatTips(Texts.StartUpdateServerUnavailable);
                        }
                        else
                        {
                            Notify.ShowFloatTips(Texts.StartUpdateCheckFailed);
                        }
                        break;
                }
            }
            catch (OperationCanceledException)
            {
                // 页面关闭或切换服务器时，结束这次检查。
            }
            finally
            {
                if (userInitiated && requestView == UI && !cancellationToken.IsCancellationRequested)
                {
                    manualChecking = false;
                    RefreshUpdateText();
                }
                requestScope.EndRequest();
            }
        }

        private void EnsureUpdateCheckScope()
        {
            if (updateCheckScope == null || updateCheckScope.IsCancellationRequested)
                updateCheckScope = new UpdateCheckCancellationScope();
        }

        private void CancelUpdateCheckScope()
        {
            var scope = updateCheckScope;
            updateCheckScope = null;
            scope?.Cancel();
        }

        /// <summary>页面关闭或切换服务器时，取消正在进行的检查。</summary>
        private sealed class UpdateCheckCancellationScope
        {
            private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
            private int activeRequests;
            private int retired;
            private int disposed;

            public CancellationToken Token => cancellation.Token;
            public bool IsCancellationRequested => cancellation.IsCancellationRequested;

            public void BeginRequest() => Interlocked.Increment(ref activeRequests);

            public void EndRequest()
            {
                Interlocked.Decrement(ref activeRequests);
                DisposeIfRetiredAndIdle();
            }

            public void Cancel()
            {
                if (Interlocked.Exchange(ref retired, 1) == 0)
                    cancellation.Cancel();
                DisposeIfRetiredAndIdle();
            }

            private void DisposeIfRetiredAndIdle()
            {
                if (Volatile.Read(ref retired) != 0 && Volatile.Read(ref activeRequests) == 0 &&
                    Interlocked.Exchange(ref disposed, 1) == 0)
                    cancellation.Dispose();
            }
        }

        /// <summary>显示应用更新提示；玩家确认后继续下载安装并重启。</summary>
        private void ShowApplicationUpdate(ApkUpdateManifest manifest)
        {
            UIHelper.ShowUI<ResourceUpdateMessageUICtrl>().SetContent(
                Texts.StartUpdateApkAvailable,
                Texts.StartUpdateApkContent(UnityEngine.Application.version, manifest.versionName,
                    (manifest.sizeBytes / 1048576d).ToString("F1", System.Globalization.CultureInfo.CurrentCulture)),
                RestartForUpdate);
        }

        private void ShowNoUpdate(
            ResourceUpdateSnapshot snapshot,
            ResourceUpdateNoticeResult notice)
        {
            if (snapshot.ResourceSource == BootResourceSource.BuiltinFallback)
            {
                Notify.ShowFloatTips(Texts.StartUpdateBuiltinNoRemoteUpdate);
                return;
            }

            if (!notice.HasNotice)
            {
                Notify.ShowFloatTips(Texts.StartUpdateNoUpdate);
                return;
            }

            Notify.ShowMessage(
                Texts.StartUpdateCurrentNoticeTitle,
                ResourceUpdateNoticeDocument.FormatForNotify(notice.Content, true),
                new List<MessageButtonConfig>
                {
                    new MessageButtonConfig { ButtonText = Texts.CommonClose }
                });
        }

        private void ShowUpdateAvailable(
            ResourceUpdateSnapshot snapshot,
            ResourceUpdateNoticeResult notice)
        {
            string standardTitle = snapshot.RequiresRestartToUpdate
                ? Texts.StartUpdateRestartRequired
                : Texts.StartUpdateAvailable;
            string title = notice.HasNotice && !string.IsNullOrWhiteSpace(notice.Content.Title)
                ? notice.Content.Title
                : standardTitle;
            // 即使无需下载，也要说明新版本还没有生效；公告不能替代这条提示。
            bool cachedUpdate = snapshot.HasKnownDownloadSize && snapshot.TotalDownloadCount == 0;
            string standardContent = cachedUpdate
                ? Texts.StartUpdateCachedContent(snapshot.CurrentVersion, snapshot.TargetVersion)
                : snapshot.RequiresRestartToUpdate
                ? Texts.StartUpdateRestartRequiredContent(snapshot.TargetVersion)
                : Texts.StartUpdateAvailableContent(snapshot.TargetVersion);
            string content = notice.HasNotice
                ? standardContent + "\n\n" + ResourceUpdateNoticeDocument.FormatForNotify(notice.Content, false)
                : standardContent;

            UIHelper.ShowUI<ResourceUpdateMessageUICtrl>().SetContent(title, content, RestartForUpdate);
        }

        private void RestartForUpdate()
        {
            if (!this.GetUtility<IApplicationRestartUtility>().TryRestart(out var error))
            {
                Log.Error($"[StartUICtrl] 重启应用失败：{error}");
                UIHelper.GetUICtrl<ResourceUpdateMessageUICtrl>()?.ShowRestartFailure();
            }
        }

        private static string FormatUpdateStatus(ResourceUpdateSnapshot snapshot)
        {
            if (snapshot.ResourceSource == BootResourceSource.BuiltinFallback)
            {
                switch (snapshot.Status)
                {
                    case ResourceUpdateStatus.Checking:
                        return Texts.StartUpdateServerChecking;
                    case ResourceUpdateStatus.UpdateAvailable:
                        return Texts.StartUpdateRestartRequiredContent(snapshot.TargetVersion);
                    case ResourceUpdateStatus.CheckFailed:
                        return Texts.StartUpdateServerUnavailable;
                    default:
                        return string.Empty;
                }
            }

            switch (snapshot.Status)
            {
                case ResourceUpdateStatus.Checking:
                    return Texts.StartUpdateChecking;
                case ResourceUpdateStatus.UpdateAvailable:
                    return Texts.StartUpdateAvailableSummary(snapshot.TargetVersion);
                case ResourceUpdateStatus.CheckFailed:
                    return Texts.StartUpdateCheckFailed;
                default:
                    return string.Empty;
            }
        }

    }
}
