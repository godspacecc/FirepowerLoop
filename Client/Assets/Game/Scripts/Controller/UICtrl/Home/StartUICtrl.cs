using System;
using System.Collections.Generic;
using System.Threading;
using Boot;
using Cysharp.Threading.Tasks;
using QFramework;
using SharedBoot;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Game
{
    /// <summary>开始界面控制器，负责处理开始按钮、点击音效和更新提示。</summary>
    public sealed class StartUICtrl : BaseUICtrl
    {
        /// <summary>当前是否正在进行手动更新检查。</summary>
        private bool manualChecking;
        /// <summary>开始界面关闭后，取消它发起的版本检查。</summary>
        private UpdateCheckCancellationScope updateCheckScope;
        /// <summary>当前绑定的开始界面。</summary>
        private StartUI UI => BaseUI as StartUI;

        /// <summary>将开始界面显示在对话层。</summary>
        public override UILayer Layer()
        {
            return UILayer.Dialog;
        }

        /// <summary>返回开始界面的资源路径。</summary>
        protected override string Path()
        {
            return "Home/Start";
        }

        /// <summary>设置初始显示状态，绑定按钮并订阅界面所需的通知。</summary>
        protected override void OnInit()
        {
            UI.BtnContinue.gameObject.SetActive(false);
            BindMenuButton(UI.BtnNewGame, OpenModeSelection);
            BindMenuButton(UI.BtnContinue, ContinueDefense);
            BindMenuButton(UI.BtnShop, OnShopClick);
            BindMenuButton(UI.BtnBuildingCodex, OpenBuildingCodex);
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

        /// <summary>每次显示开始界面时刷新状态并静默检查更新。</summary>
        protected override void OnShow()
        {
            EnsureUpdateCheckScope();
            RefreshUpdateText();
            RefreshDefenseContinue();
            // 每次回到开始界面时检查版本；检查尚未结束时沿用结果，不弹窗也不安装。
            CheckUpdate(false).Forget();
        }

        /// <summary>仅在启用据点防手续玩时查询当前玩家的存档。</summary>
        private void RefreshDefenseContinue()
        {
            bool hasSave = false;
            if (DefenseRunSystem.IsPersistenceEnabled)
            {
                var playerId = this.GetSystem<OnlineAccountSystem>().Snapshot.PlayerId;
                var store = new DefenseRunFileStore(playerId);
                hasSave = store.TryRead(out var save, out _) && save != null;
            }
            UI.BtnContinue.gameObject.SetActive(hasSave);
            UI.BtnContinue.interactable = hasSave;
        }

        private void ContinueDefense()
        {
            if (!IsShow()) return;
            ContinueDefenseAsync().Forget();
        }

        private async UniTask ContinueDefenseAsync()
        {
            var owner = BaseUI;
            var playerId = this.GetSystem<OnlineAccountSystem>().Snapshot.PlayerId;
            try
            {
                var result = await this.GetSystem<SurvivorSceneFlowSystem>().ContinueDefenseAsync(playerId);
                if (!result.Success && result.ErrorCode != SurvivorErrorCode.EntryCancelled)
                    Notify.ShowFloatTips(SurvivorErrorText.Format(result.ErrorCode, result.ErrorDetail));
            }
            catch (Exception exception)
            {
                Log.Error($"[StartUICtrl] 继续据点防守失败：{exception}");
                if (owner != null && ReferenceEquals(owner, BaseUI) && IsShow()) Notify.ShowFloatTips(Texts.SurvivorErrorOpen);
            }
        }

        /// <summary>隐藏开始界面时恢复检查按钮状态并取消本页发起的检查。</summary>
        protected override void OnHide()
        {
            manualChecking = false;
            CancelUpdateCheckScope();
        }

        /// <summary>卸载开始界面时清理检查状态并取消未完成的检查。</summary>
        protected override void OnUnload()
        {
            manualChecking = false;
            CancelUpdateCheckScope();
        }

        /// <summary>根据最近一次检查结果刷新版本号、状态提示和检查按钮。</summary>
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
        private void OpenModeSelection()
        {
            if (!IsShow()) return;
            var menu = UIHelper.ShowUI<GameModeSelectUICtrl>();
            if (menu.IsShow()) menu.Configure(ChooseGameMode);
        }

        /// <summary>处理新局模式选择，并在打开据点选图前检查安卓入口限制。</summary>
        private void ChooseGameMode(bool defense)
        {
            if (!defense)
            {
                OpenCharacterSelection(null);
                return;
            }

            if (Application.platform == RuntimePlatform.Android)
            {
                Notify.ShowFloatTips(Loc.T("ui.defense.android.coming_soon"));
                return;
            }

            var maps = this.GetUtility<IRuntimeConfigProvider>().GetDefenseMaps();
            if (maps.Count == 0)
            {
                Notify.ShowFloatTips(Loc.T("ui.defense.map.unavailable"));
                return;
            }
            UIHelper.GetOrCreateUI<DefenseMapSelectUICtrl>().Open(maps, ChooseDefenseMap);
        }

        /// <summary>选图完成后沿用新局的选角及旧档确认流程。</summary>
        private void ChooseDefenseMap(string mapId)
        {
            if (!DefenseRunSystem.IsPersistenceEnabled)
            {
                OpenCharacterSelection(mapId);
                return;
            }
            var store = new DefenseRunFileStore(this.GetSystem<OnlineAccountSystem>().Snapshot.PlayerId);
            if (!store.TryRead(out var save, out var error))
            {
                Notify.ShowFloatTips(SurvivorErrorText.Format(SurvivorErrorCode.Unexpected, error));
                return;
            }
            if (save == null)
            {
                OpenCharacterSelection(mapId);
                return;
            }

            Notify.ShowMessage(Texts.CommonConfirm, Loc.T("ui.game_mode.replace_defense"),
                new List<MessageButtonConfig>
                {
                    new MessageButtonConfig { ButtonText = Texts.CommonCancel, Role = MessageButtonRole.Cancel },
                    new MessageButtonConfig
                    {
                        ButtonText = Texts.CommonConfirm, Role = MessageButtonRole.Confirm,
                        OnClick = () => OpenCharacterSelection(mapId, store, save.RunId)
                    }
                });
        }

        /// <summary>两个模式共用选角，确认时提交已经选定的模式。</summary>
        private void OpenCharacterSelection(string mapId, DefenseRunFileStore oldStore = null, string oldRunId = null)
        {
            if (!IsShow()) return;
            var entry = UIHelper.ShowUI<SurvivorEntryUICtrl>();
            if (!entry.IsShow()) return;
            entry.Configure(() => {
                if (!IsShow()) return;
                StartSurvivorAsync(mapId, oldStore, oldRunId).Forget();
            });
        }

        /// <summary>请求开始本局；如果失败，向玩家显示原因。</summary>
        private async UniTask StartSurvivorAsync(string mapId, DefenseRunFileStore oldStore, string oldRunId)
        {
            var owner = BaseUI;
            try
            {
                var flow = this.GetSystem<SurvivorSceneFlowSystem>();
                var result = mapId != null ? await flow.StartDefenseAsync(mapId) : await flow.StartAsync();
                if (result.Success && oldStore != null &&
                    (!oldStore.TryRead(out var currentSave, out var error) ||
                     (currentSave?.RunId == oldRunId && !oldStore.TryDelete(out error))))
                    Notify.ShowFloatTips(SurvivorErrorText.Format(SurvivorErrorCode.Unexpected, error));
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

        /// <summary>开始界面上的手动检查按钮只发起检查。</summary>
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

        /// <summary>取得完整的据点防守配置后，才允许玩家打开图鉴。</summary>
        private void OpenBuildingCodex()
        {
            if (!IsShow()) return;

            var provider = this.GetUtility<IRuntimeConfigProvider>();
            if (!provider.TryGetDefense(out var config, out var error))
            {
                Log.Warning($"[StartUICtrl] 建筑图鉴配置读取失败：{error}");
                Notify.ShowFloatTips(Texts.DefenseCodexUnavailable);
                return;
            }

            UIHelper.GetOrCreateUI<BuildingCodexUICtrl>().Open(config);
        }

        /// <summary>打开设置界面。</summary>
        private void OnSettingClick()
        {
            UIHelper.ShowUI<SettingUICtrl>();
        }

        /// <summary>发送退出游戏的请求。</summary>
        private void OnExitClick()
        {
            this.SendCommand<QuitGameCommand>();
        }

        /// <summary>切换语言后刷新界面文案。</summary>
        private void OnLanguageChanged(LanguageChangedEvent evt)
        {
            RefreshUpdateText();
        }

        /// <summary>更新检查状态变化时刷新界面；结果重置时取消旧检查。</summary>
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

        /// <summary>执行静默或手动检查；手动检查展示结果，页面关闭后不展示过期结果。</summary>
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
                            manifest.versionName, ByteSizeUtility.ToMiB(manifest.sizeBytes).ToString("F1",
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
                        if (!snapshot.ErrorReported) Log.Error($"[StartUICtrl] 资源更新检查失败：{snapshot.Error}");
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

        /// <summary>开始界面重新显示后，准备当前显示周期的检查请求。</summary>
        private void EnsureUpdateCheckScope()
        {
            if (updateCheckScope == null || updateCheckScope.IsCancellationRequested)
                updateCheckScope = new UpdateCheckCancellationScope();
        }

        /// <summary>结束当前显示周期发起的更新检查。</summary>
        private void CancelUpdateCheckScope()
        {
            var scope = updateCheckScope;
            updateCheckScope = null;
            scope?.Cancel();
        }

        /// <summary>更新检查取消范围，负责取消开始界面发起的检查任务。</summary>
        private sealed class UpdateCheckCancellationScope
        {
            private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
            private int activeRequests;
            private int retired;
            private int disposed;

            public CancellationToken Token => cancellation.Token;
            public bool IsCancellationRequested => cancellation.IsCancellationRequested;

            /// <summary>记录一个正在等待检查结果的请求。</summary>
            public void BeginRequest() => Interlocked.Increment(ref activeRequests);

            /// <summary>请求结束后释放等待计数；已取消且无人等待时释放取消源。</summary>
            public void EndRequest()
            {
                Interlocked.Decrement(ref activeRequests);
                DisposeIfRetiredAndIdle();
            }

            /// <summary>取消本组请求；请求全部结束后释放取消源。</summary>
            public void Cancel()
            {
                if (Interlocked.Exchange(ref retired, 1) == 0)
                    cancellation.Cancel();
                DisposeIfRetiredAndIdle();
            }

            /// <summary>已取消且没有在途请求时释放取消源。</summary>
            private void DisposeIfRetiredAndIdle()
            {
                if (Volatile.Read(ref retired) != 0 && Volatile.Read(ref activeRequests) == 0 &&
                    Interlocked.Exchange(ref disposed, 1) == 0)
                    cancellation.Dispose();
            }
        }

        /// <summary>显示安装包更新提示；玩家选择重启后由启动流程继续处理更新。</summary>
        private void ShowApplicationUpdate(ApkUpdateManifest manifest)
        {
            UIHelper.ShowUI<ResourceUpdateMessageUICtrl>().SetContent(
                Texts.StartUpdateApkAvailable,
                Texts.StartUpdateApkContent(UnityEngine.Application.version, manifest.versionName,
                    ByteSizeUtility.ToMiB(manifest.sizeBytes).ToString(
                        "F1", System.Globalization.CultureInfo.CurrentCulture)),
                RestartForUpdate);
        }

        /// <summary>资源已是最新时显示提示；有对应版本公告时展示公告内容。</summary>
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

        /// <summary>显示资源更新提示和对应公告，并提供重启或稍后处理的选项。</summary>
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

        /// <summary>请求重启应用以处理更新；重启失败时显示失败原因。</summary>
        private void RestartForUpdate()
        {
            if (!this.GetUtility<IApplicationRestartUtility>().TryRestart(out var error))
            {
                Log.Error($"[StartUICtrl] 重启应用失败：{error}");
                UIHelper.GetUICtrl<ResourceUpdateMessageUICtrl>()?.ShowRestartFailure();
            }
        }

        /// <summary>将资源版本状态转换为开始界面上的提示文案。</summary>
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
