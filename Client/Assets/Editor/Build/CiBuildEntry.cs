#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>Jenkins四路由正式入口；只显式命令执行，不注册自动构建或平台切换回调。</summary>
    public static class CiBuildEntry
    {
        /// <summary>只供独立批处理恢复上一失败请求；退出后由下次Unity启动重新导入恢复文件，不构建或发布。</summary>
        public static void Recover()
        {
            int code = 1;
            try
            {
                if (!Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                    throw new InvalidOperationException("工作区恢复必须在独立空闲的批处理Unity执行");
                string client = Directory.GetParent(Application.dataPath).FullName, report = Argument("-firepowerReport"), requestId = Argument("-firepowerRecoveryRequest");
                CiBuildRunner.ValidateReportPath(client, report);
                string result = CiWorkspaceRecovery.Restore(client, requestId, ReadCommit(Directory.GetParent(client).FullName));
                Directory.CreateDirectory(Path.GetDirectoryName(report)); File.WriteAllText(report, result); code = 0;
            }
            catch (Exception error) { UnityEngine.Debug.LogError("[FirepowerLoop CI Recovery] " + error); }
            finally { if (Application.isBatchMode) EditorApplication.Exit(code); }
        }

        /// <summary>Unity -executeMethod Game.Editor.CiBuildEntry.Execute；必须提供请求和报告文件绝对路径。</summary>
        public static void Execute()
        {
            int code = 1;
            try
            {
                string request = Argument("-firepowerRequest"), report = Argument("-firepowerReport");
                if (!Path.IsPathRooted(request ?? "")) throw new ArgumentException("缺少绝对请求路径");
                code = (int)JObject.Parse(RunRequest(File.ReadAllText(request), report))["ExitCode"];
            }
            catch (Exception error) { UnityEngine.Debug.LogError("[FirepowerLoop CI] " + error); }
            finally { if (Application.isBatchMode) EditorApplication.Exit(code); }
        }

        /// <summary>校验模式不调用菜单；真实构建要求批处理且已用-buildTarget选对平台。</summary>
        public static string RunRequest(string json, string reportPath)
        {
            string client = Directory.GetParent(Application.dataPath).FullName, commit = ReadCommit(Directory.GetParent(client).FullName);
            return CiBuildRunner.RunWithPreflight(json, client, commit, reportPath, request =>
            {
                if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode || BuildUtility.HasActiveWorkflow || AndroidBuildUtility.HasActiveWorkflow)
                    throw new InvalidOperationException("Unity工作区正在编译、运行或构建");
                if (!request.ValidateOnly) ValidateEnvironment(Application.isBatchMode, EditorUserBuildSettings.activeBuildTarget.ToString(), request.Platform, false);
                if (request.BuildType == "HostUpdate") HostBaselineArchive.Validate(request.BaselineDirectory, request.Platform, Application.unityVersion, AndroidBootBuildGuard.ComputeFingerprint(client));
            }, (route, baseline) =>
            {
                var request = CiBuildRequest.Parse(json);
                request.BaselineDirectory = baseline;
                request.HostBaseline = null;
                using (var session = new CiBuildSession(request, commit))
                {
                    try { ResolveRoute(route).Invoke(null, null); }
                    catch (TargetInvocationException error) { throw error.InnerException; }
                    if (string.IsNullOrEmpty(session.ArtifactPath)) throw new InvalidOperationException("构建入口退出但未交付本次产物");
                    return session.ArtifactPath;
                }
            }, CiBuildPublisher.Publish);
        }

        public static void ValidateEnvironment(bool batch, string activeTarget, string platform, bool busy)
        {
            if (!batch || busy || activeTarget != (platform == "PC" ? "StandaloneWindows64" : "Android"))
                throw new InvalidOperationException("CI真实构建必须使用空闲的独立批处理Unity及明确-buildTarget");
        }
        public static MethodInfo ResolveRoute(string route)
        {
            switch (route)
            {
                case "PcFirst": return typeof(BuildUtility).GetMethod(nameof(BuildUtility.BuildSmallHostBaseCodeAndResourcesBatch));
                case "PcHost": return typeof(BuildUtility).GetMethod(nameof(BuildUtility.BuildHostCodeAndResourcesBatch));
                case "AndroidFirst": return typeof(AndroidBuildUtility).GetMethod(nameof(AndroidBuildUtility.BuildSmallHostBaseCodeAndResourcesBatch));
                case "AndroidHost": return typeof(AndroidBuildUtility).GetMethod(nameof(AndroidBuildUtility.BuildHostCodeAndResourcesBatch));
                default: throw new ArgumentException("未知CI构建路由");
            }
        }
        private static string Argument(string name) { var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        internal static string ReadCommit(string repo)
        {
            string metadataCommit = ReadCommitFromGitMetadata(repo);
            if (!string.IsNullOrEmpty(metadataCommit)) return metadataCommit;
            using (var process = Process.Start(new ProcessStartInfo("git", "rev-parse HEAD") { WorkingDirectory = repo, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true }))
            {
                if (process == null) throw new InvalidOperationException("无法启动git读取固定Commit");
                string value = process.StandardOutput.ReadToEnd().Trim(), error = process.StandardError.ReadToEnd(); process.WaitForExit();
                if (process.ExitCode != 0) throw new InvalidOperationException("无法读取Commit：" + error); return value;
            }
        }

        /// <summary>从仓库元数据读取当前提交号，避免依赖Unity进程的Git PATH。</summary>
        private static string ReadCommitFromGitMetadata(string repo)
        {
            string gitDirectory = Path.Combine(repo, ".git");
            if (File.Exists(gitDirectory))
            {
                const string gitDirectoryPrefix = "gitdir: ";
                string pointer = File.ReadAllText(gitDirectory).Trim();
                if (!pointer.StartsWith(gitDirectoryPrefix, StringComparison.OrdinalIgnoreCase)) return null;
                gitDirectory = pointer.Substring(gitDirectoryPrefix.Length).Trim();
                if (!Path.IsPathRooted(gitDirectory)) gitDirectory = Path.GetFullPath(Path.Combine(repo, gitDirectory));
            }
            if (!Directory.Exists(gitDirectory)) return null;

            string commonDirectory = gitDirectory;
            string commonDirectoryPath = Path.Combine(gitDirectory, "commondir");
            if (File.Exists(commonDirectoryPath))
            {
                string commonPath = File.ReadAllText(commonDirectoryPath).Trim();
                if (!Path.IsPathRooted(commonPath)) commonPath = Path.GetFullPath(Path.Combine(gitDirectory, commonPath));
                if (Directory.Exists(commonPath)) commonDirectory = commonPath;
            }

            string headPath = Path.Combine(gitDirectory, "HEAD");
            if (!File.Exists(headPath)) return null;
            string head = File.ReadAllText(headPath).Trim();
            for (int depth = 0; depth < 8; depth++)
            {
                if (IsCommitHash(head)) return head;
                const string referencePrefix = "ref: ";
                if (string.IsNullOrEmpty(head) || !head.StartsWith(referencePrefix, StringComparison.Ordinal)) return null;
                head = ReadGitReference(gitDirectory, commonDirectory, head.Substring(referencePrefix.Length).Trim());
            }
            return null;
        }

        /// <summary>读取松散引用或打包引用，并限制引用路径留在Git目录内。</summary>
        private static string ReadGitReference(string gitDirectory, string commonDirectory, string reference)
        {
            if (string.IsNullOrWhiteSpace(reference) || Path.IsPathRooted(reference)) return null;
            string[] segments = reference.Split('/');
            for (int i = 0; i < segments.Length; i++) if (segments[i] == "..") return null;
            string relativePath = reference.Replace('/', Path.DirectorySeparatorChar);
            string[] directories = string.Equals(gitDirectory, commonDirectory, StringComparison.OrdinalIgnoreCase)
                ? new[] { gitDirectory } : new[] { gitDirectory, commonDirectory };
            foreach (string directory in directories)
            {
                string referencePath = Path.GetFullPath(Path.Combine(directory, relativePath));
                string directoryPrefix = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (!referencePath.StartsWith(directoryPrefix, StringComparison.OrdinalIgnoreCase)) return null;
                if (File.Exists(referencePath)) return File.ReadAllText(referencePath).Trim();

                string packedReferencesPath = Path.Combine(directory, "packed-refs");
                if (!File.Exists(packedReferencesPath)) continue;
                foreach (string line in File.ReadLines(packedReferencesPath))
                {
                    if (string.IsNullOrEmpty(line) || line[0] == '#' || line[0] == '^') continue;
                    int separator = line.IndexOf(' ');
                    if (separator > 0 && string.Equals(line.Substring(separator + 1).Trim(), reference, StringComparison.Ordinal))
                        return line.Substring(0, separator).Trim();
                }
            }
            return null;
        }

        /// <summary>确认元数据中的提交号是标准SHA-1或SHA-256十六进制值。</summary>
        private static bool IsCommitHash(string value)
        {
            if (value == null || (value.Length != 40 && value.Length != 64)) return false;
            foreach (char character in value)
                if (!((character >= '0' && character <= '9') || (character >= 'a' && character <= 'f') || (character >= 'A' && character <= 'F'))) return false;
            return true;
        }
    }
}
#endif
