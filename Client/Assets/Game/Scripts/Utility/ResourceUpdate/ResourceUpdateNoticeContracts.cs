using System;
using System.Collections.Generic;
using System.Threading;
using Boot;
using Cysharp.Threading.Tasks;
using QFramework;

namespace Game
{
    /// <summary>
    /// 表达一次资源更新公告请求所需的服务器、目标版本、语言和超时参数。
    /// </summary>
    public readonly struct ResourceUpdateNoticeRequest
    {
        /// <summary>创建一条资源更新公告请求。</summary>
        /// <param name="resourceServer">提供公告的资源服务器地址。</param>
        /// <param name="version">要查询公告的资源版本。</param>
        /// <param name="languageCode">要显示的语言代码。</param>
        /// <param name="timeoutSeconds">网络请求超时时间，单位为秒。</param>
        public ResourceUpdateNoticeRequest(
            string resourceServer,
            string version,
            string languageCode,
            int timeoutSeconds)
        {
            ResourceServer = resourceServer ?? string.Empty;
            Version = version ?? string.Empty;
            LanguageCode = languageCode ?? string.Empty;
            TimeoutSeconds = Math.Max(1, timeoutSeconds);
        }

        /// <summary>提供公告的资源服务器地址。</summary>
        public string ResourceServer { get; }
        /// <summary>要查询公告的资源版本。</summary>
        public string Version { get; }
        /// <summary>要显示的语言代码。</summary>
        public string LanguageCode { get; }
        /// <summary>网络请求超时时间，单位为秒。</summary>
        public int TimeoutSeconds { get; }
    }

    /// <summary>
    /// 保存已经按语言选择后的可展示公告标题、摘要和普通文本条目。
    /// </summary>
    public readonly struct ResourceUpdateNoticeContent
    {
        /// <summary>创建一份已选好语言的公告内容。</summary>
        /// <param name="version">公告对应的资源版本。</param>
        /// <param name="title">公告标题。</param>
        /// <param name="summary">公告摘要。</param>
        /// <param name="items">公告条目。</param>
        public ResourceUpdateNoticeContent(
            string version,
            string title,
            string summary,
            IReadOnlyList<string> items)
        {
            Version = version ?? string.Empty;
            Title = title ?? string.Empty;
            Summary = summary ?? string.Empty;
            Items = items ?? Array.Empty<string>();
        }

        /// <summary>公告对应的资源版本。</summary>
        public string Version { get; }
        /// <summary>公告标题。</summary>
        public string Title { get; }
        /// <summary>公告摘要。</summary>
        public string Summary { get; }
        /// <summary>公告条目。</summary>
        public IReadOnlyList<string> Items { get; }

        /// <summary>公告是否包含可显示的标题、摘要或条目。</summary>
        public bool IsDisplayable =>
            !string.IsNullOrWhiteSpace(Title) ||
            !string.IsNullOrWhiteSpace(Summary) ||
            Items.Count > 0;
    }

    /// <summary>
    /// 表达公告附加信息获取结果，失败只影响公告本身，不复用资源更新状态。
    /// </summary>
    public readonly struct ResourceUpdateNoticeResult
    {
        /// <summary>创建公告读取结果。</summary>
        /// <param name="success">公告读取和解析是否成功。</param>
        /// <param name="hasNotice">是否找到可显示的公告。</param>
        /// <param name="content">找到的公告内容。</param>
        /// <param name="error">公告读取失败时的原因。</param>
        public ResourceUpdateNoticeResult(
            bool success,
            bool hasNotice,
            ResourceUpdateNoticeContent content,
            string error)
        {
            Success = success;
            HasNotice = hasNotice && content.IsDisplayable;
            Content = content;
            Error = error ?? string.Empty;
        }

        /// <summary>公告读取和解析是否成功。</summary>
        public bool Success { get; }
        /// <summary>是否找到可显示的公告。</summary>
        public bool HasNotice { get; }
        /// <summary>找到的公告内容。</summary>
        public ResourceUpdateNoticeContent Content { get; }
        /// <summary>公告读取失败时的原因。</summary>
        public string Error { get; }

        /// <summary>表示读取成功但没有对应公告。</summary>
        public static ResourceUpdateNoticeResult NoNotice =>
            new ResourceUpdateNoticeResult(true, false, default, string.Empty);

        /// <summary>创建找到公告时的成功结果。</summary>
        /// <param name="content">找到的公告内容。</param>
        public static ResourceUpdateNoticeResult Ok(ResourceUpdateNoticeContent content)
        {
            return new ResourceUpdateNoticeResult(true, content.IsDisplayable, content, string.Empty);
        }

        /// <summary>创建公告读取失败的结果。</summary>
        /// <param name="error">读取失败的原因。</param>
        public static ResourceUpdateNoticeResult Fail(string error)
        {
            return new ResourceUpdateNoticeResult(false, false, default, error);
        }
    }

    /// <summary>
    /// 组合资源快照、同版本公告与当前平台安装包候选，供开始界面决定提示。
    /// </summary>
    public readonly struct ResourceUpdateCheckWithNoticeResult
    {
        /// <summary>组合资源检查、公告和当前平台安装包检查的结果。</summary>
        /// <param name="snapshot">资源版本检查结果。</param>
        /// <param name="notice">资源更新公告结果。</param>
        /// <param name="applicationUpdate">Android 安装包更新候选。</param>
        /// <param name="windowsUpdate">Windows 安装包更新候选。</param>
        public ResourceUpdateCheckWithNoticeResult(
            ResourceUpdateSnapshot snapshot,
            ResourceUpdateNoticeResult notice,
            ApkUpdateManifest applicationUpdate = null,
            WindowsUpdateManifest windowsUpdate = null)
        {
            Snapshot = snapshot;
            Notice = notice;
            ApplicationUpdate = applicationUpdate;
            WindowsUpdate = windowsUpdate;
        }

        /// <summary>资源版本检查结果。</summary>
        public ResourceUpdateSnapshot Snapshot { get; }
        /// <summary>资源更新公告结果。</summary>
        public ResourceUpdateNoticeResult Notice { get; }
        /// <summary>版本查询返回的 APK 候选；展示由主动入口决定，资源快照保持原语义。</summary>
        public ApkUpdateManifest ApplicationUpdate { get; }
        /// <summary>版本查询返回的 Windows 安装包候选。</summary>
        public WindowsUpdateManifest WindowsUpdate { get; }
    }

    /// <summary>
    /// 定义独立公告客户端边界，由资源更新系统协调调用，UI 不直接发起网络请求。
    /// </summary>
    public interface IResourceUpdateNoticeClient : IUtility
    {
        /// <summary>读取请求指定版本和语言的公告。</summary>
        /// <param name="request">公告查询条件。</param>
        UniTask<ResourceUpdateNoticeResult> FetchAsync(ResourceUpdateNoticeRequest request);
    }

    /// <summary>支持中止底层网络请求的资源更新公告客户端。</summary>
    public interface ICancellableResourceUpdateNoticeClient : IResourceUpdateNoticeClient
    {
        /// <summary>读取公告，并在调用方取消时中止请求。</summary>
        /// <param name="request">公告查询条件。</param>
        /// <param name="cancellationToken">调用方的取消信号。</param>
        UniTask<ResourceUpdateNoticeResult> FetchAsync(
            ResourceUpdateNoticeRequest request,
            CancellationToken cancellationToken);
    }
}
