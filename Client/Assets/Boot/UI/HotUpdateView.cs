using System;
using System.Threading;
using Boot;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using SharedBoot;

namespace Boot.UI
{
    /// <summary>
    /// Boot 热更新界面，显示资源初始化、下载进度和重试入口；所有序列化字段都是场景必需引用。
    /// </summary>
    public class HotUpdateView : MonoBehaviour, IBootUpdateInteraction
    {
        [Header("状态显示")]
        [SerializeField] private Text _statusText;
        [SerializeField] private Text _versionText;
        [SerializeField] private Text _titleText;
        [SerializeField] private Text _guidanceText;
        [SerializeField] private Text _detailsText;

        [Header("进度显示")]
        [SerializeField] private GameObject _progressArea;
        [SerializeField] private GameObject _downloadStatsArea;
        [SerializeField] private GameObject _buttonArea;
        [SerializeField] private Slider _progressSlider;
        [SerializeField] private Text _progressText;
        [SerializeField] private Text _sizeText;
        [SerializeField] private Text _fileCountText;
        [SerializeField] private Text _speedText;

        [Header("按钮")]
        [SerializeField] private Button _retryButton;
        [SerializeField] private Button _copyDetailsButton;
        [SerializeField] private Button _quitButton;

        public event Action OnRetryClicked;
        public event Action OnCopyDetailsClicked;
        public event Action OnQuitClicked;

        private bool _initialized;
        private bool _apkActions;
        private Action _apkPrimary;
        private Action _apkSecondary;
        private Action _apkCopy;
        private Text _primaryLabel;
        private Text _secondaryLabel;
        private string _originalPrimary;
        private string _originalSecondary;
        private Text _quitLabel;
        private string _originalQuit;

#if UNITY_INCLUDE_TESTS
        public void InitializeForTests()
        {
            InitializeOnce();
        }
#endif

        private void Awake()
        {
            InitializeOnce();
        }

        private void InitializeOnce()
        {
            if (_initialized)
            {
                return;
            }

            ValidateRequiredReferences();
            _retryButton.onClick.AddListener(() => { if (_apkActions) _apkPrimary?.Invoke(); else OnRetryClicked?.Invoke(); });
            _copyDetailsButton.onClick.AddListener(() => { if (_apkActions) _apkSecondary?.Invoke(); else OnCopyDetailsClicked?.Invoke(); });
            _quitButton.onClick.AddListener(() => { if (_apkActions) _apkCopy?.Invoke(); else OnQuitClicked?.Invoke(); });
            RenderBusy(BootTexts.BootStatusPreparinglaunch);
            SetVersion(string.Empty, string.Empty);
            _initialized = true;
        }

        public void SetStatus(string status)
        {
            _statusText.text = status;
        }

        /// <summary>根据启动流程发布的数据更新界面内容，不在 View 中保存启动状态。</summary>
        public void Apply(BootPresentationUpdate update)
        {
            switch (update.Mode)
            {
                case BootPresentationMode.Status:
                    SetStatus(update.Status);
                    break;
                case BootPresentationMode.Busy:
                    RenderBusy(update.Status);
                    break;
                case BootPresentationMode.Normal:
                    RenderNormal(update.Status);
                    break;
                case BootPresentationMode.Downloading:
                    RenderDownloading(update.Status);
                    SetProgress(update.Progress);
                    SetSize(update.DownloadedBytes, update.TotalBytes);
                    SetFileCount(update.DownloadedFiles, update.TotalFiles);
                    SetDownloadEstimate(update.BytesPerSecond, update.RemainingSeconds);
                    break;
                case BootPresentationMode.Version:
                    SetVersion(update.LocalVersion, update.RemoteVersion);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(update), update.Mode, null);
            }
        }

        public void SetVersion(string localVersion, string remoteVersion)
        {
            if (string.IsNullOrWhiteSpace(localVersion))
            {
                _versionText.text = BootTexts.BootVersionChecking;
            }
            else if (string.IsNullOrWhiteSpace(remoteVersion) ||
                string.Equals(localVersion, remoteVersion, StringComparison.Ordinal))
            {
                _versionText.text = BootTexts.BootVersionCurrent(localVersion);
            }
            else
            {
                _versionText.text = BootTexts.BootVersionTargetPending(localVersion, remoteVersion);
            }
        }

        public void RenderBusy(string status)
        {
            _titleText.text = "正在启动";
            _titleText.gameObject.SetActive(false);
            _guidanceText.text = string.Empty;
            _guidanceText.gameObject.SetActive(false);
            _detailsText.text = string.Empty;
            _detailsText.gameObject.SetActive(false);
            _statusText.text = status;
            _statusText.gameObject.SetActive(true);
            _progressArea.SetActive(false);
            _downloadStatsArea.SetActive(false);
            HideAllButtons();
        }

        public void RenderNormal(string status)
        {
            _titleText.text = "启动中";
            _titleText.gameObject.SetActive(false);
            _guidanceText.text = string.Empty;
            _guidanceText.gameObject.SetActive(false);
            _detailsText.text = string.Empty;
            _detailsText.gameObject.SetActive(false);
            _statusText.text = status;
            _statusText.gameObject.SetActive(true);
            _progressArea.SetActive(false);
            _downloadStatsArea.SetActive(false);
            HideAllButtons();
        }

        public void RenderDownloading(string status)
        {
            _titleText.gameObject.SetActive(false);
            _guidanceText.gameObject.SetActive(false);
            _detailsText.gameObject.SetActive(false);
            _statusText.text = status;
            _statusText.gameObject.SetActive(true);
            _progressArea.SetActive(true);
            _downloadStatsArea.SetActive(true);
            _fileCountText.gameObject.SetActive(false);
            if (!_apkActions)
            {
                HideAllButtons();
            }
        }

        public void RenderFailure(BootFailure failure)
        {
            if (failure == null)
            {
                throw new ArgumentNullException(nameof(failure));
            }

            _titleText.text = failure.PlayerTitle;
            _titleText.gameObject.SetActive(true);
            _guidanceText.text = failure.PlayerGuidance;
            _guidanceText.gameObject.SetActive(!string.IsNullOrWhiteSpace(failure.PlayerGuidance));
            _detailsText.text = failure.DiagnosticDetails;
            _detailsText.gameObject.SetActive(!string.IsNullOrWhiteSpace(failure.DiagnosticDetails));
            _statusText.text = "启动失败";
            _statusText.gameObject.SetActive(false);
            _progressArea.SetActive(false);
            _downloadStatsArea.SetActive(false);
            EnsureButtonLabels();
            ShowButtons(failure.Actions);
            _primaryLabel.text = BootTexts.BootFailureActionRetry;
            _secondaryLabel.text = BootTexts.BootFailureActionCopydetails;
            _quitLabel.text = BootTexts.BootFailureActionQuitgame;
        }

        public void ShowCopiedNotice()
        {
            _statusText.text = "已复制错误信息";
        }

        public void SetProgress(float progress)
        {
            float fraction = DownloadProgress.Normalize(progress);
            _progressSlider.value = fraction;
            _progressText.text = $"{(int)(fraction * 100)}%";
        }

        public void SetSize(ulong downloadedBytes, ulong totalBytes)
        {
            string downloaded = FormatFileSize(downloadedBytes);
            string total = FormatFileSize(totalBytes);
            _sizeText.text = BootTexts.BootDownloadSize(downloaded, total);
        }

        public void SetFileCount(int downloadedCount, int totalCount)
        {
            _fileCountText.text = $"文件: {downloadedCount} / {totalCount}";
        }

        public void SetSpeed(ulong bytesPerSecond)
        {
            SetDownloadEstimate(bytesPerSecond, null);
        }

        /// <summary>显示平滑下载速度与预计剩余时间；样本不足时明确标记为计算中。</summary>
        public void SetDownloadEstimate(ulong bytesPerSecond, double? remainingSeconds)
        {
            string estimate = remainingSeconds.HasValue
                ? FormatRemainingTime(remainingSeconds.Value)
                : BootTexts.BootDownloadEtaCalculating;
            _speedText.text = BootTexts.BootDownloadSpeedandeta(FormatFileSize(bytesPerSecond), estimate);
        }

        public void ShowRetryButton(bool show)
        {
            _retryButton.gameObject.SetActive(show);
            _retryButton.interactable = show;
        }

        public void HideAllButtons()
        {
            _apkActions = false;
            _apkPrimary = null;
            _apkSecondary = null;
            _apkCopy = null;
            if (_primaryLabel) _primaryLabel.text = _originalPrimary;
            if (_secondaryLabel) _secondaryLabel.text = _originalSecondary;
            if (_quitLabel) _quitLabel.text = _originalQuit;
            _buttonArea.SetActive(false);
            ShowRetryButton(false);
            ShowCopyDetailsButton(false);
            ShowQuitButton(false);
        }

        private void ShowButtons(BootFailureAction actions)
        {
            HideAllButtons();
            _buttonArea.SetActive(actions != BootFailureAction.None);
            ShowRetryButton((actions & BootFailureAction.Retry) != 0);
            ShowCopyDetailsButton((actions & BootFailureAction.CopyDetails) != 0);
            ShowQuitButton((actions & BootFailureAction.Quit) != 0);
        }

        /// <summary>复用场景已有按钮呈现整包意图；离开此状态恢复原启动失败按钮，不向 Launcher 发送重试。</summary>
        public void RenderApkChoice(string message, string primary, Action accept, string secondary, Action defer)
        {
            EnsureButtonLabels();
            RenderNormal(string.Empty);
            _titleText.text = BootTexts.BootUpdateTitleAvailable;
            _titleText.gameObject.SetActive(true);
            _guidanceText.text = message;
            _guidanceText.gameObject.SetActive(true);
            _statusText.gameObject.SetActive(false);
            _apkActions = true;
            _apkPrimary = accept;
            _apkSecondary = defer;
            _primaryLabel.text = primary;
            _secondaryLabel.text = secondary;
            _buttonArea.SetActive(true);
            ShowRetryButton(true);
            ShowCopyDetailsButton(true);
        }

        /// <summary>下载中只提供取消入口，防止重复下载；进度继续复用既有场景引用。</summary>
        public void RenderApkDownload(Action cancel)
        {
            EnsureButtonLabels();
            RenderDownloading(BootTexts.BootUpdateStatusDownloadingpackage);
            _apkActions = true;
            _apkPrimary = cancel;
            _primaryLabel.text = BootTexts.BootUpdateActionCanceldownload;
            _buttonArea.SetActive(true);
            ShowRetryButton(true);
        }

        /// <summary>异步安装交接中禁用重复安装，稍后入口取消本次请求，避免按钮指向已完成选择。</summary>
        public void RenderApkInstalling(Action defer)
        {
            RenderApkChoice(BootTexts.BootUpdateInstallingMessage, BootTexts.BootUpdateActionProcessing,
                () => { }, BootTexts.BootUpdateActionLater, defer);
            _titleText.text = BootTexts.BootUpdateTitleInstalling;
            ShowRetryButton(false);
        }

        /// <summary>复用现有三个按钮分别重试、稍后与复制；复制不会触发 Launcher 的退出或资源失败动作。</summary>
        public void RenderApkInstallFailure(string message, string details, Action retry, Action defer, Action copy)
        {
            RenderApkChoice(message, BootTexts.BootUpdateActionRetryinstall, retry,
                BootTexts.BootUpdateActionLater, defer);
            _titleText.text = BootTexts.BootUpdateTitleInstallfailed;
            // 原生异常堆栈和本地路径仅进入剪贴板；屏幕保留阶段与错误码摘要。
            int summaryEnd = details.IndexOf("\n包名：", StringComparison.Ordinal);
            _detailsText.text = summaryEnd >= 0
                ? details.Substring(0, Math.Min(summaryEnd, 512))
                : BootTexts.BootUpdateInstallerrorFallback;
            _detailsText.gameObject.SetActive(true);
            _apkCopy = copy;
            _quitLabel.text = BootTexts.BootUpdateActionCopyerrordetails;
            ShowQuitButton(true);
        }

        public void ShowApkDetailsCopied() { _quitLabel.text = BootTexts.BootUpdateNoticeErrordetailscopied; }

        /// <summary>根据整包更新提示显示按钮，并返回玩家选择；复制错误详情不会结束提示。</summary>
        public async UniTask<BootUpdateAction> RequestActionAsync(
            BootUpdatePrompt prompt,
            CancellationToken cancellationToken,
            Action copyDetails = null)
        {
            var completion = new UniTaskCompletionSource<BootUpdateAction>();
            void Complete(BootUpdateAction action)
            {
                RenderNormal(action == BootUpdateAction.Primary
                    ? BootTexts.BootUpdateStatusProcessingpackage
                    : BootTexts.BootUpdateStatusCheckingresources);
                completion.TrySetResult(action);
            }

            switch (prompt.Kind)
            {
                case BootUpdatePromptKind.Choice:
                    RenderApkChoice(prompt.Message, prompt.PrimaryLabel,
                        () => Complete(BootUpdateAction.Primary), prompt.SecondaryLabel,
                        () => Complete(BootUpdateAction.Secondary));
                    break;
                case BootUpdatePromptKind.InstallFailure:
                    RenderApkInstallFailure(prompt.Message, prompt.Details,
                        () => Complete(BootUpdateAction.Primary),
                        () => Complete(BootUpdateAction.Secondary), copyDetails);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(prompt), prompt.Kind, null);
            }

            using (cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken)))
            {
                return await completion.Task;
            }
        }

        /// <summary>显示安装包下载入口。</summary>
        public void ShowDownload(Action cancel) => RenderApkDownload(cancel);

        /// <summary>显示安装交接状态和稍后入口。</summary>
        public void ShowInstalling(Action defer) => RenderApkInstalling(defer);

        /// <summary>显示安装错误详情已复制的提示。</summary>
        public void ShowInstallerDetailsCopiedNotice() => ShowApkDetailsCopied();

        private void EnsureButtonLabels()
        {
            if (_primaryLabel) return;
            _primaryLabel = _retryButton.GetComponentInChildren<Text>(true);
            _secondaryLabel = _copyDetailsButton.GetComponentInChildren<Text>(true);
            _quitLabel = _quitButton.GetComponentInChildren<Text>(true);
            RequireAssigned(_primaryLabel, nameof(_primaryLabel));
            RequireAssigned(_secondaryLabel, nameof(_secondaryLabel));
            RequireAssigned(_quitLabel, nameof(_quitLabel));
            _originalPrimary = _primaryLabel.text;
            _originalSecondary = _secondaryLabel.text;
            _originalQuit = _quitLabel.text;
        }

        private void ShowCopyDetailsButton(bool show)
        {
            _copyDetailsButton.gameObject.SetActive(show);
            _copyDetailsButton.interactable = show;
        }

        private void ShowQuitButton(bool show)
        {
            _quitButton.gameObject.SetActive(show);
            _quitButton.interactable = show;
        }

        private void ValidateRequiredReferences()
        {
            RequireAssigned(_statusText, nameof(_statusText));
            RequireAssigned(_versionText, nameof(_versionText));
            RequireAssigned(_titleText, nameof(_titleText));
            RequireAssigned(_guidanceText, nameof(_guidanceText));
            RequireAssigned(_detailsText, nameof(_detailsText));
            RequireAssigned(_progressArea, nameof(_progressArea));
            RequireAssigned(_downloadStatsArea, nameof(_downloadStatsArea));
            RequireAssigned(_buttonArea, nameof(_buttonArea));
            RequireAssigned(_progressSlider, nameof(_progressSlider));
            RequireAssigned(_progressText, nameof(_progressText));
            RequireAssigned(_sizeText, nameof(_sizeText));
            RequireAssigned(_fileCountText, nameof(_fileCountText));
            RequireAssigned(_speedText, nameof(_speedText));
            RequireAssigned(_retryButton, nameof(_retryButton));
            RequireAssigned(_copyDetailsButton, nameof(_copyDetailsButton));
            RequireAssigned(_quitButton, nameof(_quitButton));
        }

        private void RequireAssigned(UnityEngine.Object value, string fieldName)
        {
            if (value)
            {
                return;
            }

            throw new InvalidOperationException(
                $"Boot 必需引用缺失：{GetHierarchyPath(transform)}，组件字段：{GetType().Name}.{fieldName}");
        }

        private static string GetHierarchyPath(Transform target)
        {
            string path = target.name;
            while (target.parent)
            {
                target = target.parent;
                path = $"{target.name}/{path}";
            }

            return path;
        }

        private string FormatFileSize(ulong bytes)
        {
            const ulong KB = 1024;
            const ulong MB = KB * 1024;
            const ulong GB = MB * 1024;

            if (bytes >= GB)
                return $"{(bytes / (float)GB):F2} GB";
            if (bytes >= MB)
                return $"{(bytes / (float)MB):F2} MB";
            if (bytes >= KB)
                return $"{(bytes / (float)KB):F2} KB";
            return $"{bytes} B";
        }

        private static string FormatRemainingTime(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0d)
                return BootTexts.BootDownloadEtaCalculating;
            if (seconds < 1d)
                return BootTexts.BootDownloadEtaAlmostdone;

            var duration = TimeSpan.FromSeconds(Math.Ceiling(seconds));
            if (duration.TotalHours >= 1d)
                return BootTexts.BootDownloadEtaHoursminutes((int)duration.TotalHours, duration.Minutes);
            if (duration.TotalMinutes >= 1d)
                return BootTexts.BootDownloadEtaMinutesseconds((int)duration.TotalMinutes, duration.Seconds);
            return BootTexts.BootDownloadEtaSeconds(duration.Seconds);
        }
    }
}
