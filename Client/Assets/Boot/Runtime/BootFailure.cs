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

    public sealed class BootFailure
    {
        private const int MaxDiagnosticLength = 2048;
        private const int MaxCopyDetailsLength = 16384;
        private const string PackageGuidance = "请使用正确的完整安装包后重新启动游戏。";
        private const string RetryGuidance = "请检查网络连接或稍后重新尝试；如果问题持续，请复制错误信息后联系支持。";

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

        public BootFailureCode Code { get; }
        public BootFailureStage Stage { get; }
        public BootFailureAction Actions { get; }
        public BootRetryScope RetryScope { get; }
        public string PlayerTitle { get; }
        public string PlayerGuidance { get; }
        /// <summary>供界面展示的脱敏诊断摘要，不包含异常消息、路径或调用栈。</summary>
        public string DiagnosticDetails { get; }
        /// <summary>仅在玩家主动点击复制时导出的支持信息；意外异常会包含完整异常链与调用栈。</summary>
        public string CopyDetails { get; }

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
            string diagnosticDetails = BuildDiagnostic(code, stage, retryScope, guidance, diagnosticFields);
            return new BootFailure(code, stage, actions, retryScope, title, guidance, diagnosticDetails, diagnosticDetails);
        }

        /// <summary>
        /// 将意外异常保留为简洁的屏幕摘要，同时生成由玩家主动复制的完整支持信息。
        /// </summary>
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

        public bool Allows(BootFailureAction action)
        {
            return (Actions & action) != 0;
        }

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

        private static BootRetryScope GetDefaultRetryScope(BootFailureCode code)
        {
            return code == BootFailureCode.MainSceneLoadFailed
                ? BootRetryScope.MainScene
                : BootRetryScope.ResourceInitialization;
        }

        private static string GetTitle(BootFailureCode code)
        {
            switch (code)
            {
                case BootFailureCode.BootstrapConfigInvalid:
                    return "启动配置无效";
                case BootFailureCode.HostInitializationFailed:
                    return "资源服务器连接失败";
                case BootFailureCode.PackageVersionRequestFailed:
                    return "资源版本检测失败";
                case BootFailureCode.PackageManifestUpdateFailed:
                    return "资源清单更新失败";
                case BootFailureCode.ResourceDownloadFailed:
                    return "资源下载失败";
                case BootFailureCode.BuiltinResourceInvalid:
                    return "内置资源无效";
                case BootFailureCode.RequiredResourceMissing:
                    return "必需资源缺失";
                case BootFailureCode.AotListInvalid:
                    return "AOT 清单无效";
                case BootFailureCode.AotDllMissing:
                    return "AOT 文件缺失";
                case BootFailureCode.AotMetadataRejected:
                    return "AOT 元数据不兼容";
                case BootFailureCode.AotMetadataException:
                    return "AOT 元数据加载异常";
                case BootFailureCode.GameDllMissing:
                    return "Game.dll 缺失";
                case BootFailureCode.GameDllLoadFailed:
                    return "Game.dll 加载失败";
                case BootFailureCode.MainSceneLoadFailed:
                    return "主场景加载失败";
                case BootFailureCode.MainInitializationFailed:
                    return "游戏初始化失败";
                default:
                    return "启动流程异常";
            }
        }

        private static string GetGuidance(BootFailureCode code)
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

        private static void AppendLine(StringBuilder builder, string key, string value)
        {
            builder.Append(key);
            builder.Append(": ");
            builder.Append(value);
            builder.Append('\n');
        }

        private static string SanitizeKey(string key)
        {
            var builder = new StringBuilder(key.Length);
            foreach (char c in key)
            {
                builder.Append(char.IsLetterOrDigit(c) ? c : '_');
            }

            return builder.ToString();
        }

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
