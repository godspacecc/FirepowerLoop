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

    /// <summary>启动页需要显示的阶段提示。</summary>
    public enum BootScreenStatus
    {
        /// <summary>启动资源正在准备。</summary>
        ResourcesInitializing,
        /// <summary>安装器已启动，启动器即将退出。</summary>
        InstallerExit,
        /// <summary>资源和代码就绪，正在进入主场景。</summary>
        GameEntering,
        /// <summary>正在重新准备资源。</summary>
        GameRestarting,
        /// <summary>正在使用新资源服务器地址重新连接。</summary>
        ResourceserverReconnecting,
        /// <summary>正在初始化游戏。</summary>
        MainInitializing,
        /// <summary>正在加载游戏配置。</summary>
        ConfigLoading,
        /// <summary>正在准备开始界面。</summary>
        HomeLoading
    }

    /// <summary>启动流程发给界面的呈现更新类别。</summary>
    public enum BootScreenUpdateMode
    {
        /// <summary>显示等待中的状态提示。</summary>
        Busy,
        /// <summary>显示普通状态提示。</summary>
        Normal,
        /// <summary>显示启动流程提供的自定义文字。</summary>
        NormalText,
        /// <summary>显示启动失败和可执行操作。</summary>
        Failure,
        /// <summary>显示诊断信息已复制的提示。</summary>
        CopiedNotice,
        /// <summary>重新读取资源服务器入口状态。</summary>
        ResourceServerAvailability,
        /// <summary>释放启动界面。</summary>
        Release
    }

    /// <summary>启动流程交给启动界面的状态或操作结果。</summary>
    public readonly struct BootScreenUpdate
    {
        /// <summary>本次呈现更新的类型。</summary>
        public BootScreenUpdateMode Mode { get; }
        /// <summary>状态提示的类别。</summary>
        public BootScreenStatus Status { get; }
        /// <summary>启动流程提供的自定义状态文字。</summary>
        public string Text { get; }
        /// <summary>要显示的启动失败信息。</summary>
        public BootFailure Failure { get; }

        private BootScreenUpdate(
            BootScreenUpdateMode mode,
            BootScreenStatus status = default,
            string text = null,
            BootFailure failure = null)
        {
            Mode = mode;
            Status = status;
            Text = text;
            Failure = failure;
        }

        /// <summary>创建等待状态更新。</summary>
        public static BootScreenUpdate Busy(BootScreenStatus status) =>
            new BootScreenUpdate(BootScreenUpdateMode.Busy, status);

        /// <summary>创建普通状态更新。</summary>
        public static BootScreenUpdate Normal(BootScreenStatus status) =>
            new BootScreenUpdate(BootScreenUpdateMode.Normal, status);

        /// <summary>创建自定义文字更新。</summary>
        public static BootScreenUpdate NormalText(string text) =>
            new BootScreenUpdate(BootScreenUpdateMode.NormalText, text: text);

        /// <summary>创建失败信息更新。</summary>
        public static BootScreenUpdate ShowFailure(BootFailure failure) =>
            new BootScreenUpdate(BootScreenUpdateMode.Failure, failure: failure);

        /// <summary>创建诊断信息复制成功提示。</summary>
        public static BootScreenUpdate CopiedNotice() =>
            new BootScreenUpdate(BootScreenUpdateMode.CopiedNotice);

        /// <summary>创建资源服务器入口状态更新。</summary>
        public static BootScreenUpdate ResourceServerAvailability() =>
            new BootScreenUpdate(BootScreenUpdateMode.ResourceServerAvailability);

        /// <summary>创建启动界面释放请求。</summary>
        public static BootScreenUpdate Release() =>
            new BootScreenUpdate(BootScreenUpdateMode.Release);
    }

    /// <summary>启动页接收的启动状态和玩家操作入口。</summary>
    public interface IBootScreenHost
    {
        /// <summary>启动流程更新界面内容时触发。</summary>
        event Action<BootScreenUpdate> PresentationChanged;
        /// <summary>启动流程销毁时触发，界面应解除订阅。</summary>
        event Action Destroying;

        /// <summary>当前是否允许编辑资源服务器地址。</summary>
        bool CanEditResourceServer { get; }
        /// <summary>当前是否显示资源服务器编辑入口。</summary>
        bool ShouldShowResourceServer { get; }

        /// <summary>处理玩家的重试请求。</summary>
        void RetryStartup();
        /// <summary>处理玩家的诊断信息复制请求。</summary>
        void CopyDiagnostics();
        /// <summary>处理玩家的退出请求。</summary>
        void Quit();
        /// <summary>尝试开始编辑资源服务器地址；当前流程不允许时返回 false。</summary>
        bool TryBeginResourceServerEdit();
        /// <summary>结束资源服务器地址编辑，并按需重新启动资源流程。</summary>
        void FinishResourceServerEdit(bool restart);
    }
}
