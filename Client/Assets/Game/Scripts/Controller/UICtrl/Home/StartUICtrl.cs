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
    /// 开始页控制器，绑定菜单意图、点击反馈与当前存档/更新展示；布局由 Prefab 保存，
    /// 不负责存档规则、联机状态或音频资源生命周期。
    /// </summary>
    public sealed class StartUICtrl : BaseUICtrl
    {
        /// <summary>复用正式 UI 点击资源名；播放与释放均交给 AudioSystem。</summary>
        private const string MenuClickSound = "FoundationClick";
        /// <summary>覆盖资源检查结束后的 APK 探测阶段，避免重复点击和按钮过早恢复。</summary>
        private bool manualChecking;
        /// <summary>每段开始页显示周期共享的检查令牌；隐藏或切服时取消。</summary>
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
            RefreshMenuButtons();
        }

        /// <summary>每个 View 初始化时绑定一次；先请求点击声，再执行业务，隐藏/重显不重复绑定。</summary>
        private void BindMenuButton(Button button, UnityAction action)
        {
            button.onClick.AddListener(PlayMenuClick);
            button.onClick.AddListener(action);
        }

        /// <summary>只在有效点击事件触发时播放二维 UI 音效，悬停与状态刷新保持安静。</summary>
        private void PlayMenuClick()
        {
            this.GetSystem<AudioSystem>().PlayUiSound(MenuClickSound);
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

            RefreshMenuButtons();
            RefreshUpdateText();
            // 每次返回开始页都重新查询版本；在途请求由更新系统复用，不触发提示或安装。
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

        private void RefreshMenuButtons()
        {
            UI.BtnNewGame.gameObject.SetActive(true);
            UI.BtnContinue.gameObject.SetActive(false);
            UI.BtnShop.interactable = true;
            UI.BtnNewGame.interactable = true;
            UI.BtnSetting.interactable = true;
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

        /// <summary>联机诊断入口只在主菜单且没有其他入口窗口时开放。</summary>
        internal bool CanOpenTestMode => IsShow() && BaseUI != null &&
            UIHelper.GetUICtrl<SurvivorEntryUICtrl>()?.IsShow() != true &&
            UIHelper.GetUICtrl<OnlineLoginUICtrl>()?.IsShow() != true &&
            UIHelper.GetUICtrl<OnlineRoomUICtrl>()?.IsShow() != true;

        internal void OpenOnlineForTests()
        {
            if (CanOpenTestMode) OnlineLoginUICtrl.ShowForArcadeLobby();
        }

        /// <summary>每次从菜单进入都先选角；提交前确认开始界面仍在显示。</summary>
        private void OpenCharacterSelection()
        {
            if (!IsShow()) return;
            UIHelper.ShowUI<SurvivorEntryUICtrl>().Configure(() => {
                if (!IsShow()) return;
                StartSurvivorAsync().Forget();
            });
        }

        /// <summary>提交开局意图并呈现失败结果；加载界面与菜单切换由场景流接管。</summary>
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

        /// <summary>Start 按钮和启动流程共用的恢复闸门；只有完整活动世界可以解除暂停。</summary>
        internal static bool TryResumeCurrentWorld(MapSceneSystem mapSceneSystem, AppStateSystem appStateSystem)
        {
            return mapSceneSystem != null && appStateSystem != null &&
                   mapSceneSystem.HasRecoverableCurrentWorld() && appStateSystem.TryResume();
        }

        private void OnCheckUpdateClick()
        {
            CheckUpdate(true).Forget();
        }

        /// <summary>只在开始页显示时打开角色商店。</summary>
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
            RefreshMenuButtons();
            RefreshUpdateText();
        }

        private void OnResourceUpdateChanged(ResourceUpdateChangedEvent evt)
        {
            if (evt.Snapshot.Status == ResourceUpdateStatus.NotChecked)
            {
                // 设置切服会重置检查上下文；旧服晚到的公告或安装包结果不得在首页弹出。
                CancelUpdateCheckScope();
                if (IsShow()) EnsureUpdateCheckScope();
                manualChecking = false;
            }
            RefreshUpdateText();
        }


        /// <summary>联机账号失效或被替换时沿用现有提示。</summary>
        private void OnOnlineAccountAttention(OnlineAccountAttentionEvent evt)
        {
            Notify.ShowFloatTips(OnlineAccountText.Result(evt.Code));
        }

        /// <summary>主动检查优先展示 APK 候选；隐藏后丢弃展示结果，检查期间拒绝重复点击。</summary>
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

                // 安装包版本独立于资源版本；资源已最新时仍必须优先呈现 APK 候选。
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
                // 隐藏界面、切换资源服务器或系统销毁会结束本次展示请求。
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

        /// <summary>取消界面已离开的检查；等本界面的等待者退出后再释放取消源。</summary>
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

        /// <summary>只呈现安装包候选并提交重启意图，复用 Boot 的下载、校验与系统安装流程。</summary>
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
            // 零下载只表示文件齐全，仍须说明当前运行版本尚未切换；公告不能遮蔽这项提示。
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
