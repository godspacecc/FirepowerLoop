using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Boot
{
    /// <summary>启动界面一次显示更新的类别。</summary>
    public enum BootPresentationMode
    {
        /// <summary>只更新当前启动状态文字。</summary>
        Status,
        /// <summary>显示带等待状态的启动文案。</summary>
        Busy,
        /// <summary>显示普通启动状态并收起进度区域。</summary>
        Normal,
        /// <summary>显示资源或安装包下载状态和进度。</summary>
        Downloading,
        /// <summary>更新本地与远端资源版本。</summary>
        Version
    }

    /// <summary>启动流程发布给界面的状态、版本或下载进度。</summary>
    public readonly struct BootPresentationUpdate
    {
        /// <summary>本次界面更新的内容类别。</summary>
        public BootPresentationMode Mode { get; }
        /// <summary>状态或下载阶段文案。</summary>
        public string Status { get; }
        /// <summary>已完成的下载比例。</summary>
        public float Progress { get; }
        /// <summary>已下载的字节数。</summary>
        public ulong DownloadedBytes { get; }
        /// <summary>需要下载的总字节数。</summary>
        public ulong TotalBytes { get; }
        /// <summary>已下载的文件数。</summary>
        public int DownloadedFiles { get; }
        /// <summary>需要下载的文件总数。</summary>
        public int TotalFiles { get; }
        /// <summary>当前下载速度，单位为字节每秒。</summary>
        public ulong BytesPerSecond { get; }
        /// <summary>预计剩余秒数；尚无可靠估算时为空。</summary>
        public double? RemainingSeconds { get; }
        /// <summary>当前本地资源版本。</summary>
        public string LocalVersion { get; }
        /// <summary>服务器提供的目标资源版本。</summary>
        public string RemoteVersion { get; }

        private BootPresentationUpdate(
            BootPresentationMode mode,
            string status,
            float progress = 0f,
            ulong downloadedBytes = 0,
            ulong totalBytes = 0,
            int downloadedFiles = 0,
            int totalFiles = 0,
            ulong bytesPerSecond = 0,
            double? remainingSeconds = null,
            string localVersion = null,
            string remoteVersion = null)
        {
            Mode = mode;
            Status = status;
            Progress = progress;
            DownloadedBytes = downloadedBytes;
            TotalBytes = totalBytes;
            DownloadedFiles = downloadedFiles;
            TotalFiles = totalFiles;
            BytesPerSecond = bytesPerSecond;
            RemainingSeconds = remainingSeconds;
            LocalVersion = localVersion;
            RemoteVersion = remoteVersion;
        }

        /// <summary>创建只更新状态文字的数据。</summary>
        public static BootPresentationUpdate StatusOnly(string status) =>
            new BootPresentationUpdate(BootPresentationMode.Status, status);

        /// <summary>创建显示忙碌状态的数据。</summary>
        public static BootPresentationUpdate Busy(string status) =>
            new BootPresentationUpdate(BootPresentationMode.Busy, status);

        /// <summary>创建显示普通状态的数据。</summary>
        public static BootPresentationUpdate Normal(string status) =>
            new BootPresentationUpdate(BootPresentationMode.Normal, status);

        /// <summary>创建资源或安装包下载进度数据。</summary>
        public static BootPresentationUpdate Downloading(
            string status,
            float progress,
            ulong downloadedBytes,
            ulong totalBytes,
            int downloadedFiles,
            int totalFiles,
            ulong bytesPerSecond,
            double? remainingSeconds) =>
            new BootPresentationUpdate(BootPresentationMode.Downloading, status, progress,
                downloadedBytes, totalBytes, downloadedFiles, totalFiles, bytesPerSecond, remainingSeconds);

        /// <summary>创建本地与远端资源版本数据。</summary>
        public static BootPresentationUpdate Version(string localVersion, string remoteVersion) =>
            new BootPresentationUpdate(BootPresentationMode.Version, null,
                localVersion: localVersion, remoteVersion: remoteVersion);
    }

    /// <summary>整包更新流程向启动界面请求玩家选择的内容。</summary>
    public enum BootUpdatePromptKind
    {
        /// <summary>显示主操作与稍后操作。</summary>
        Choice,
        /// <summary>显示安装失败并允许复制错误详情。</summary>
        InstallFailure
    }

    /// <summary>整包更新提示的标题、正文和按钮文案。</summary>
    public readonly struct BootUpdatePrompt
    {
        /// <summary>提示内容的类别。</summary>
        public BootUpdatePromptKind Kind { get; }
        /// <summary>提示正文。</summary>
        public string Message { get; }
        /// <summary>安装失败的详细信息；普通选择提示为空。</summary>
        public string Details { get; }
        /// <summary>主要操作按钮文案。</summary>
        public string PrimaryLabel { get; }
        /// <summary>次要操作按钮文案。</summary>
        public string SecondaryLabel { get; }

        private BootUpdatePrompt(
            BootUpdatePromptKind kind,
            string message,
            string details,
            string primaryLabel,
            string secondaryLabel)
        {
            Kind = kind;
            Message = message;
            Details = details;
            PrimaryLabel = primaryLabel;
            SecondaryLabel = secondaryLabel;
        }

        /// <summary>创建需要玩家作出选择的提示。</summary>
        public static BootUpdatePrompt Choice(string message, string primaryLabel, string secondaryLabel) =>
            new BootUpdatePrompt(BootUpdatePromptKind.Choice, message, null, primaryLabel, secondaryLabel);

        /// <summary>创建带可复制错误详情的安装失败提示。</summary>
        public static BootUpdatePrompt InstallFailure(
            string message,
            string details,
            string primaryLabel,
            string secondaryLabel) =>
            new BootUpdatePrompt(BootUpdatePromptKind.InstallFailure, message, details, primaryLabel, secondaryLabel);
    }

    /// <summary>启动界面收到整包更新提示后的玩家选择。</summary>
    public enum BootUpdateAction
    {
        /// <summary>选择主要操作。</summary>
        Primary,
        /// <summary>选择稍后或次要操作。</summary>
        Secondary
    }

    /// <summary>资源更新流程使用的界面交互入口，不暴露具体 Unity View 类型。</summary>
    public interface IBootUpdateInteraction
    {
        /// <summary>显示更新选择；复制错误详情时执行 copyDetails，其他按钮返回对应选择。</summary>
        UniTask<BootUpdateAction> RequestActionAsync(
            BootUpdatePrompt prompt,
            CancellationToken cancellationToken,
            Action copyDetails = null);

        /// <summary>显示整包下载状态，并把取消请求交给更新流程。</summary>
        void ShowDownload(Action cancel);

        /// <summary>显示安装交接状态，并把稍后请求交给更新流程。</summary>
        void ShowInstalling(Action defer);

        /// <summary>显示安装错误详情已复制后的提示。</summary>
        void ShowInstallerDetailsCopiedNotice();
    }
}
