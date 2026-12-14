using System;
using System.Collections.Generic;
using System.Text;
using SharedBoot;

namespace Boot
{
    /// <summary>记录启动失败发生在哪个步骤。</summary>
    public enum BootFailureStage
    {
        /// <summary>读取或校验启动配置。</summary>
        BootstrapConfig,
        /// <summary>连接资源服务器并初始化资源包。</summary>
        ResourceInitialization,
        /// <summary>获取资源版本信息。</summary>
        ResourceVersion,
        /// <summary>更新资源清单。</summary>
        ResourceManifest,
        /// <summary>下载启动所需资源。</summary>
        ResourceDownload,
        /// <summary>校验已下载或内置资源。</summary>
        ResourceValidation,
        /// <summary>读取 AOT 程序集清单。</summary>
        AotList,
        /// <summary>加载 AOT 程序集元数据。</summary>
        AotMetadata,
        /// <summary>加载 Game 程序集。</summary>
        GameAssembly,
        /// <summary>加载游戏主场景。</summary>
        MainScene,
        /// <summary>初始化主场景中的游戏系统。</summary>
        MainInitialization,
        /// <summary>无法归入其他步骤的启动错误。</summary>
        Unexpected
    }

    /// <summary>说明启动失败的具体原因，用于提示和决定可用操作。</summary>
    public enum BootFailureCode
    {
        /// <summary>启动配置缺失或内容无效。</summary>
        BootstrapConfigInvalid,
        /// <summary>资源服务器连接或初始化失败。</summary>
        HostInitializationFailed,
        /// <summary>无法从服务器获取资源版本。</summary>
        PackageVersionRequestFailed,
        /// <summary>服务器资源清单更新失败。</summary>
        PackageManifestUpdateFailed,
        /// <summary>下载启动所需资源失败。</summary>
        ResourceDownloadFailed,
        /// <summary>随应用安装的内置资源校验失败。</summary>
        BuiltinResourceInvalid,
        /// <summary>启动流程需要的资源不存在。</summary>
        RequiredResourceMissing,
        /// <summary>AOT 程序集清单缺失或格式无效。</summary>
        AotListInvalid,
        /// <summary>清单要求的 AOT 程序集文件不存在。</summary>
        AotDllMissing,
        /// <summary>AOT 元数据与当前程序集不兼容。</summary>
        AotMetadataRejected,
        /// <summary>加载 AOT 元数据时发生异常。</summary>
        AotMetadataException,
        /// <summary>Game 程序集文件不存在。</summary>
        GameDllMissing,
        /// <summary>加载 Game 程序集失败。</summary>
        GameDllLoadFailed,
        /// <summary>加载游戏主场景失败。</summary>
        MainSceneLoadFailed,
        /// <summary>主场景中的游戏系统初始化失败。</summary>
        MainInitializationFailed,
        /// <summary>启动过程中发生未分类异常。</summary>
        UnexpectedException
    }

    /// <summary>玩家在启动错误界面上可以执行的操作，可同时包含多项。</summary>
    [Flags]
    public enum BootFailureAction
    {
        /// <summary>没有可执行操作。</summary>
        None = 0,
        /// <summary>重新尝试失败的启动步骤。</summary>
        Retry = 1,
        /// <summary>复制错误详情以便提交给支持人员。</summary>
        CopyDetails = 2,
        /// <summary>退出游戏。</summary>
        Quit = 4
    }

    /// <summary>说明重试操作会重新执行启动的哪一段。</summary>
    public enum BootRetryScope
    {
        /// <summary>当前错误不支持重试。</summary>
        None,
        /// <summary>重新连接服务器并准备启动资源。</summary>
        ResourceInitialization,
        /// <summary>重新加载游戏主场景。</summary>
        MainScene
    }

    /// <summary>
    /// 保存一次启动失败的原因、可用操作、玩家提示和技术诊断。
    /// 玩家提示按保存语言生成；诊断内容不使用本地化后的玩家文案。
    /// </summary>
    public sealed class BootFailure
    {
        /// <summary>屏幕诊断摘要的最大长度。</summary>
        private const int MaxDiagnosticLength = 2048;
        /// <summary>复制给支持人员的诊断内容最大长度。</summary>
        private const int MaxCopyDetailsLength = 16384;
        /// <summary>需要安装完整安装包的失败使用的固定诊断建议。</summary>
        private const string PackageGuidance = "请使用正确的完整安装包后重新启动游戏。";
        /// <summary>可重试的资源错误使用的固定诊断建议。</summary>
        private const string RetryGuidance = "请检查网络连接或稍后重新尝试；如果问题持续，请复制错误信息后联系支持。";

        /// <summary>建立不可变的失败结果，并确保重试操作与重试阶段一致。</summary>
        private BootFailure(
            BootFailureCode code,
            BootFailureStage stage,
            BootFailureAction actions,
            BootRetryScope retryScope,
            string playerTitle,
            string playerGuidance,
            string diagnosticDetails,
            string copyDetails)
        {
            bool hasRetry = (actions & BootFailureAction.Retry) != 0;
            if (hasRetry != (retryScope != BootRetryScope.None))
            {
                throw new ArgumentException("Retry action and retry scope must be consistent.");
            }

            Code = code;
            Stage = stage;
            Actions = actions;
            RetryScope = retryScope;
            PlayerTitle = playerTitle ?? throw new ArgumentNullException(nameof(playerTitle));
            PlayerGuidance = playerGuidance ?? throw new ArgumentNullException(nameof(playerGuidance));
            DiagnosticDetails = diagnosticDetails ?? throw new ArgumentNullException(nameof(diagnosticDetails));
            CopyDetails = copyDetails ?? throw new ArgumentNullException(nameof(copyDetails));
        }

        /// <summary>启动失败的稳定错误码。</summary>
        public BootFailureCode Code { get; }
        /// <summary>发生失败的启动阶段。</summary>
        public BootFailureStage Stage { get; }
        /// <summary>错误页允许玩家执行的操作。</summary>
        public BootFailureAction Actions { get; }
        /// <summary>重试时重新执行的启动阶段；不支持重试时为 None。</summary>
        public BootRetryScope RetryScope { get; }
        /// <summary>按保存语言生成、显示在错误页上的标题。</summary>
        public string PlayerTitle { get; }
        /// <summary>按保存语言生成、显示在错误页上的处理建议。</summary>
        public string PlayerGuidance { get; }
        /// <summary>供界面展示的脱敏诊断摘要，不包含异常消息、路径或调用栈。</summary>
        public string DiagnosticDetails { get; }
        /// <summary>仅在玩家主动点击复制时导出的支持信息；意外异常会包含完整异常链与调用栈。</summary>
        public string CopyDetails { get; }

        /// <summary>按错误码创建失败结果；玩家提示按保存语言读取，诊断建议保持原格式。</summary>
        /// <param name="code">启动失败原因。</param>
        /// <param name="stage">发生失败的启动阶段。</param>
        /// <param name="retryScope">可选的重试阶段；未指定时按错误码选择。</param>
        /// <param name="diagnosticFields">加入诊断摘要的附加字段。</param>
        /// <returns>包含玩家提示、可用操作和诊断内容的失败结果。</returns>
        public static BootFailure Create(
            BootFailureCode code,
            BootFailureStage stage,
            BootRetryScope retryScope = BootRetryScope.None,
            IReadOnlyDictionary<string, string> diagnosticFields = null)
        {
            BootFailureAction actions = GetActions(code);
            if ((actions & BootFailureAction.Retry) != 0)
            {
                retryScope = retryScope == BootRetryScope.None ? GetDefaultRetryScope(code) : retryScope;
            }
            else
            {
                retryScope = BootRetryScope.None;
            }

            string title = GetTitle(code);
            string guidance = GetGuidance(code);
            string diagnosticGuidance = GetDiagnosticGuidance(code);
            string diagnosticDetails = BuildDiagnostic(code, stage, retryScope, diagnosticGuidance, diagnosticFields);
            return new BootFailure(code, stage, actions, retryScope, title, guidance, diagnosticDetails, diagnosticDetails);
        }

        /// <summary>
        /// 将意外异常保留为简洁的诊断摘要，同时生成由玩家主动复制的完整支持信息。
        /// </summary>
        /// <param name="exception">启动过程中捕获的异常。</param>
        /// <param name="stage">发生异常的启动阶段。</param>
        /// <returns>包含稳定错误码、诊断摘要和完整复制详情的失败结果。</returns>
        public static BootFailure Unexpected(Exception exception, BootFailureStage stage)
        {
            var fields = new Dictionary<string, string>
            {
                ["exceptionType"] = exception?.GetType().FullName,
                ["hResult"] = exception?.HResult.ToString()
            };
            BootFailure summary = Create(BootFailureCode.UnexpectedException, stage, BootRetryScope.None, fields);
            string copyDetails = BuildUnexpectedCopyDetails(summary.DiagnosticDetails, exception);
            return new BootFailure(
                summary.Code,
                summary.Stage,
                summary.Actions,
                summary.RetryScope,
                summary.PlayerTitle,
                summary.PlayerGuidance,
                summary.DiagnosticDetails,
                copyDetails);
        }

        /// <summary>检查当前错误是否提供指定操作。</summary>
        public bool Allows(BootFailureAction action)
        {
            return (Actions & action) != 0;
        }

        /// <summary>根据错误原因决定错误页显示哪些操作。</summary>
        private static BootFailureAction GetActions(BootFailureCode code)
        {
            switch (code)
            {
                case BootFailureCode.HostInitializationFailed:
                case BootFailureCode.PackageVersionRequestFailed:
                case BootFailureCode.PackageManifestUpdateFailed:
                case BootFailureCode.ResourceDownloadFailed:
                case BootFailureCode.MainSceneLoadFailed:
                    return BootFailureAction.Retry | BootFailureAction.CopyDetails | BootFailureAction.Quit;
                default:
                    return BootFailureAction.CopyDetails | BootFailureAction.Quit;
            }
        }

        /// <summary>为支持重试的错误选择默认重试阶段。</summary>
        private static BootRetryScope GetDefaultRetryScope(BootFailureCode code)
        {
            return code == BootFailureCode.MainSceneLoadFailed
                ? BootRetryScope.MainScene
                : BootRetryScope.ResourceInitialization;
        }

        /// <summary>按保存的启动语言读取玩家可见的错误标题。</summary>
        private static string GetTitle(BootFailureCode code)
        {
            return FoundationText.Get($"boot.failure.{code}.title");
        }

        /// <summary>按保存的启动语言读取玩家可见的处理建议。</summary>
        private static string GetGuidance(BootFailureCode code)
        {
            return FoundationText.Get($"boot.failure.{code}.guidance");
        }

        /// <summary>保留原中文诊断说明，避免本地化影响屏幕诊断与复制内容。</summary>
        private static string GetDiagnosticGuidance(BootFailureCode code)
        {
            switch (code)
            {
                case BootFailureCode.HostInitializationFailed:
                case BootFailureCode.PackageVersionRequestFailed:
                case BootFailureCode.PackageManifestUpdateFailed:
                case BootFailureCode.ResourceDownloadFailed:
                    return RetryGuidance;
                case BootFailureCode.MainSceneLoadFailed:
                    return "主场景暂时无法进入，请重新尝试；如果问题持续，请复制错误信息后联系支持。";
                case BootFailureCode.AotListInvalid:
                case BootFailureCode.AotDllMissing:
                case BootFailureCode.AotMetadataRejected:
                case BootFailureCode.AotMetadataException:
                case BootFailureCode.GameDllMissing:
                case BootFailureCode.GameDllLoadFailed:
                    return PackageGuidance;
                case BootFailureCode.MainInitializationFailed:
                    return "游戏初始化未能完成，请复制错误信息后联系支持，或退出后重新启动。";
                default:
                    return "启动流程无法继续，请复制错误信息后联系支持，或退出后重新启动。";
            }
        }

        /// <summary>按固定字段顺序生成诊断摘要，超长时保留错误码、阶段和建议。</summary>
        private static string BuildDiagnostic(
            BootFailureCode code,
            BootFailureStage stage,
            BootRetryScope retryScope,
            string guidance,
            IReadOnlyDictionary<string, string> fields)
        {
            var builder = new StringBuilder();
            AppendLine(builder, "Code", code.ToString());
            AppendLine(builder, "Stage", stage.ToString());
            AppendLine(builder, "RetryScope", retryScope.ToString());

            if (fields != null)
            {
                foreach (var pair in fields)
                {
                    if (string.IsNullOrWhiteSpace(pair.Key) || string.IsNullOrEmpty(pair.Value))
                    {
                        continue;
                    }

                    AppendLine(builder, SanitizeKey(pair.Key), SanitizeValue(pair.Value));
                }
            }

            AppendLine(builder, "Guidance", guidance);

            string text = builder.ToString();
            if (text.Length <= MaxDiagnosticLength)
            {
                return text;
            }

            string required = $"Code: {code}\nStage: {stage}\nRetryScope: {retryScope}\nGuidance: {guidance}\n";
            int remaining = Math.Max(0, MaxDiagnosticLength - required.Length);
            string optional = text.Substring(0, Math.Min(remaining, text.Length));
            return optional + required;
        }

        /// <summary>向诊断摘要追加一行固定格式的键值内容。</summary>
        private static void AppendLine(StringBuilder builder, string key, string value)
        {
            builder.Append(key);
            builder.Append(": ");
            builder.Append(value);
            builder.Append('\n');
        }

        /// <summary>将诊断字段名中的特殊字符替换为下划线。</summary>
        private static string SanitizeKey(string key)
        {
            var builder = new StringBuilder(key.Length);
            foreach (char c in key)
            {
                builder.Append(char.IsLetterOrDigit(c) ? c : '_');
            }

            return builder.ToString();
        }

        /// <summary>清理诊断字段值中的换行和路径，只保留可安全显示的短文本。</summary>
        private static string SanitizeValue(string value)
        {
            string text = value.Replace('\\', '/').Replace("\r", " ").Replace("\n", " ");
            int lastSlash = text.LastIndexOf('/');
            if (lastSlash >= 0 && lastSlash + 1 < text.Length)
            {
                text = text.Substring(lastSlash + 1);
            }

            const int MaxFieldLength = 160;
            return DiagnosticArtifact.BoundedLine(text, MaxFieldLength);
        }

        /// <summary>把异常链追加到诊断摘要，并限制复制内容长度。</summary>
        private static string BuildUnexpectedCopyDetails(string summary, Exception exception)
        {
            var builder = new StringBuilder(summary);
            if (exception != null)
            {
                builder.AppendLine("Exception:");
                builder.AppendLine(exception.ToString());
            }

            string text = builder.ToString();
            if (text.Length <= MaxCopyDetailsLength)
            {
                return text;
            }

            const string truncated = "\n[异常详情已截断]\n";
            return text.Substring(0, MaxCopyDetailsLength - truncated.Length) + truncated;
        }
    }

    public sealed class BootOperationResult
    {
        private BootOperationResult(bool succeeded, BootFailure failure)
        {
            if (succeeded && failure != null)
            {
                throw new ArgumentException("Success result cannot carry a failure.");
            }

            if (!succeeded && failure == null)
            {
                throw new ArgumentNullException(nameof(failure));
            }

            Succeeded = succeeded;
            Failure = failure;
        }

        public bool Succeeded { get; }
        public BootFailure Failure { get; }

        public static BootOperationResult Success()
        {
            return new BootOperationResult(true, null);
        }

        public static BootOperationResult Failed(BootFailure failure)
        {
            if (failure == null)
            {
                throw new ArgumentNullException(nameof(failure));
            }

            return new BootOperationResult(false, failure);
        }
    }
}
