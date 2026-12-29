using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Network;
using QFramework;
using Boot;

namespace Game
{
    /// <summary>网络设置页控制器，负责更新服务器地址和发送器操作。</summary>
    public sealed class SettingNetworkPageCtrl : BasePageCtrl
    {
        private CancellationTokenSource loadCancellation;
        private int lastPending = -1;
        /// <summary>保留反馈语义，切换语言时不重新载入或覆盖正在输入的地址。</summary>
        private string gameFeedbackKey, resourceFeedbackKey;
        /// <summary>仅页面可见期间跟踪发送器版本，页面关闭不会取消后台上传。</summary>
        private int lastDiagnosticRevision = -1;
        private SettingNetworkPageUI UI => BaseUI as SettingNetworkPageUI;

        protected override void OnInit()
        {
            UI.GameServerApplyButton.onClick.AddListener(ApplyGameServer);
            UI.GameServerResetButton.onClick.AddListener(ResetGameServer);
            UI.ResourceServerApplyButton.onClick.AddListener(ApplyResourceServer);
            UI.ResourceServerResetButton.onClick.AddListener(ResetResourceServer);
            UI.DiagnosticClearButton.onClick.AddListener(ClearDiagnostic);
            UI.DiagnosticUploadButton.onClick.AddListener(UploadDiagnostic);
            this.RegisterEvent<LanguageChangedEvent>(_ => { RefreshFeedback(); RefreshDiagnostic(); }).UnRegisterWhenGameObjectDestroyed(BaseUI);
        }

        protected override void OnShow()
        {
            RestartLoad();
            RefreshDiagnostic();
            LifeCycle.RegisterUpdate(RefreshPendingIfChanged);
        }

        protected override void OnHide()
        {
            LifeCycle.UnregisterUpdate(RefreshPendingIfChanged);
            CancelLoad();
        }

        private async UniTaskVoid LoadAsync(CancellationToken token, ResetTarget resetTarget)
        {
            try
            {
                var game = await this.GetUtility<INetworkConfigProvider>().LoadAsync(token);
                var resource = await this.GetUtility<IResourceServerConfigProvider>().LoadAsync(token);
                if (token.IsCancellationRequested || UI == null) return;
                UI.GameServerInput.text = game.Success ? game.Endpoint.ToString() : string.Empty;
                gameFeedbackKey = NetworkTextPrefix + (game.Success ? "game_hint" : "game_load_failed");
                UI.ResourceServerInput.text = resource.Success ? resource.ResourceServer : string.Empty;
                resourceFeedbackKey = NetworkTextPrefix + (resource.Success ? "resource_hint" : "resource_load_failed");
                if (!game.Success) Log.Error("[SettingNetworkPageCtrl] 读取联机服务器配置失败。");
                if (!resource.Success) Log.Error("[SettingNetworkPageCtrl] 读取资源服务器配置失败。");
                if ((resetTarget == ResetTarget.GameServer && !game.Success) ||
                    (resetTarget == ResetTarget.ResourceServer && !resource.Success))
                    ShowOperationFailure(ResetFailedKey, "settings.network.reset_failed");
                else
                    RefreshFeedback();
            }
            catch (OperationCanceledException)
            {
                // 页面关闭或重新加载时，旧请求安静退出，不覆盖新页面状态。
            }
        }

        private void ApplyGameServer()
        {
            string input = UI.GameServerInput.text;
            if (!NetworkEndpoint.TryParse(input, out _))
            {
                gameFeedbackKey = NetworkTextPrefix + "game_invalid";
                RefreshFeedback();
                return;
            }

            var provider = this.GetUtility<INetworkConfigProvider>() as IEditableNetworkConfigProvider;
            if (provider != null && provider.TrySaveEndpoint(input, out var endpoint, out _))
            {
                UI.GameServerInput.text = endpoint.ToString();
                gameFeedbackKey = NetworkTextPrefix + "game_saved";
                RefreshFeedback();
                return;
            }
            Log.Error("[SettingNetworkPageCtrl] 保存联机服务器配置失败。");
            gameFeedbackKey = SaveFailedKey;
            ShowOperationFailure(SaveFailedKey, "settings.network.save_failed");
        }

        private void ResetGameServer()
        {
            var provider = this.GetUtility<INetworkConfigProvider>() as IResettableNetworkConfigProvider;
            if (provider == null || !provider.TryResetEndpoint(out _))
            {
                Log.Error("[SettingNetworkPageCtrl] 恢复联机服务器默认配置失败。");
                gameFeedbackKey = ResetFailedKey;
                ShowOperationFailure(ResetFailedKey, "settings.network.reset_failed");
                return;
            }
            RestartLoad(ResetTarget.GameServer);
        }

        private void ApplyResourceServer()
        {
            string input = UI.ResourceServerInput.text;
            if (!ResourceServerPreference.TryNormalize(input, out _))
            {
                resourceFeedbackKey = NetworkTextPrefix + "resource_invalid";
                RefreshFeedback();
                return;
            }

            if (this.GetUtility<IResourceServerConfigProvider>().TrySave(input, out var server, out _))
            {
                // 应用后旧页面读取不得把输入框和反馈恢复成上一次地址。
                CancelLoad();
                this.GetSystem<ResourceUpdateSystem>().ApplyResourceServer(server);
                UI.ResourceServerInput.text = server;
                resourceFeedbackKey = NetworkTextPrefix + "resource_saved";
                RefreshFeedback();
                return;
            }
            Log.Error("[SettingNetworkPageCtrl] 保存资源服务器配置失败。");
            resourceFeedbackKey = SaveFailedKey;
            ShowOperationFailure(SaveFailedKey, "settings.network.save_failed");
        }

        private void ResetResourceServer()
        {
            if (!this.GetUtility<IResourceServerConfigProvider>().TryReset(out _))
            {
                Log.Error("[SettingNetworkPageCtrl] 恢复资源服务器默认配置失败。");
                resourceFeedbackKey = ResetFailedKey;
                ShowOperationFailure(ResetFailedKey, "settings.network.reset_failed");
                return;
            }
            this.GetSystem<ResourceUpdateSystem>().ReloadResourceServerAsync().Forget();
            RestartLoad(ResetTarget.ResourceServer);
        }

        /// <summary>只刷新反馈文案，不改动用户尚未应用的输入。</summary>
        private void RefreshFeedback()
        {
            if (UI == null) return;
            if (gameFeedbackKey != null) UI.GameServerFeedback.text = Loc.T(gameFeedbackKey);
            if (resourceFeedbackKey != null) UI.ResourceServerFeedback.text = Loc.T(resourceFeedbackKey);
        }

        /// <summary>刷新当前失败文案，可见时用浮动提示提醒一次。</summary>
        private void ShowOperationFailure(string messageKey, string tipKey)
        {
            RefreshFeedback();
            if (IsShow()) Notify.ShowFloatTips(Loc.T(messageKey), uniqueKey: tipKey);
        }

        private void RefreshDiagnostic()
        {
            if (UI == null) return;
            UI.DiagnosticNotice.text = Texts.SettingDiagnosticNotice;
            UI.DiagnosticPending.text = Texts.SettingDiagnosticPending(DiagnosticReportSender.PendingGroups);
            lastPending = DiagnosticReportSender.PendingGroups;
            lastDiagnosticRevision = DiagnosticReportSender.StatusRevision;
            UI.DiagnosticUploadButton.interactable = !DiagnosticReportSender.IsUploading;
            UI.DiagnosticStatus.text = BuildDiagnosticStatus();
            UI.DiagnosticClearButtonText.text = Texts.SettingDiagnosticClear;
        }

        private void RefreshPendingIfChanged()
        {
            if (UI != null && (DiagnosticReportSender.PendingGroups != lastPending ||
                DiagnosticReportSender.StatusRevision != lastDiagnosticRevision)) RefreshDiagnostic();
        }

        /// <summary>按钮复用 Boot 的单一发送器；重复点击和失败保留由发送器决定。</summary>
        private void UploadDiagnostic()
        {
            DiagnosticReportSender.RequestUpload();
            RefreshDiagnostic();
        }

        /// <summary>从只读状态生成玩家可读结果；UTC 时间转换为手机本地时间，不显示原始异常。</summary>
        private static string BuildDiagnosticStatus()
        {
            string key = DiagnosticReportSender.Status switch
            {
                DiagnosticUploadStatus.Loading => "loading",
                DiagnosticUploadStatus.Sending => "sending",
                DiagnosticUploadStatus.Completed => "completed",
                DiagnosticUploadStatus.Empty => "empty",
                DiagnosticUploadStatus.ConfigurationInvalid => "configuration",
                DiagnosticUploadStatus.ConnectionFailed => "connection",
                DiagnosticUploadStatus.TimedOut => "timeout",
                DiagnosticUploadStatus.HttpFailed => "http",
                DiagnosticUploadStatus.StorageFailed => "storage",
                DiagnosticUploadStatus.Cancelled => "cancelled",
                _ => "ready"
            };
            string state = Loc.T("ui.setting.diagnostic.status." + key);
            if (DiagnosticReportSender.Status == DiagnosticUploadStatus.Sending)
                state = string.Format(state, DiagnosticReportSender.PendingGroups);
            else if (DiagnosticReportSender.Status == DiagnosticUploadStatus.HttpFailed)
                state = string.Format(state, DiagnosticReportSender.LastResponseCode);
            string target = DiagnosticReportSender.ReportUrl ?? Texts.SettingDiagnosticTargetMissing;
            string attempted = DiagnosticReportSender.LastAttemptUtc == DateTime.MinValue
                ? Texts.SettingDiagnosticNever
                : DiagnosticReportSender.LastAttemptUtc.ToLocalTime().ToString("MM-dd HH:mm:ss");
            string text = state + "\n" + Texts.SettingDiagnosticTarget(target) +
                "\n" + Texts.SettingDiagnosticLastAttempt(attempted);
            if (!DiagnosticReportSender.IsUploading && DiagnosticReportSender.PendingGroups > 0 &&
                DiagnosticReportSender.NextAttemptUtc > DateTime.UtcNow)
                text += "\n" + Texts.SettingDiagnosticRetry(
                    DiagnosticReportSender.NextAttemptUtc.ToLocalTime().ToString("HH:mm:ss"));
            return text;
        }

        /// <summary>清理失败保留队列并给出明确反馈；既有完整本地日志不在此入口处理。</summary>
        private void ClearDiagnostic()
        {
            bool success = DiagnosticReportSender.Clear();
            RefreshDiagnostic();
            Notify.ShowFloatTips(success ? Texts.SettingDiagnosticCleared : Texts.SettingDiagnosticClearFailed);
        }

        /// <summary>取消旧读取并启动新一轮，防止恢复默认后的旧结果晚到覆盖。</summary>
        private void RestartLoad(ResetTarget resetTarget = ResetTarget.None)
        {
            CancelLoad();
            loadCancellation = new CancellationTokenSource();
            LoadAsync(loadCancellation.Token, resetTarget).Forget();
        }

        /// <summary>仅取消页面读取，不取消更新系统已接收的服务器选择。</summary>
        private void CancelLoad()
        {
            loadCancellation?.Cancel();
            loadCancellation?.Dispose();
            loadCancellation = null;
        }

        // 当前旧宿主门禁比较异步状态机名称，成员顺序变化后需重新核对目标平台引用。
        private const string NetworkTextPrefix = "ui.settings.network.";
        private const string SaveFailedKey = "ui.settings.error.save_failed";
        private const string ResetFailedKey = NetworkTextPrefix + "reset_failed";
        /// <summary>标记本次读取是否由恢复默认按钮发起。</summary>
        private enum ResetTarget { None, GameServer, ResourceServer }
    }
}
