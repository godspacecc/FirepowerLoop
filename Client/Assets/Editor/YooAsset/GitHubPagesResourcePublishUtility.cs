#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Game.Editor
{
    /// <summary>
    /// 将已发布的 YooAsset ResourceFiles 同步到独立 GitHub Pages 仓库并推送当前分支。
    /// 不构建资源、不启动本地资源服，也不修改当前 Unity 工程的运行时配置。
    /// </summary>
    public static class GitHubPagesResourcePublishUtility
    {
        private const string Operation = "更新GitHubPages资源服";
        private const string PackageName = "DefaultPackage";
        private const string ResourceFilesName = "ResourceFiles";
        private const string RepositoryPreferencePrefix = "FirepowerLoop.GitHubPages.Repository.";
        private const string DefaultIndex =
            "<!doctype html>\n" +
            "<html lang=\"zh-CN\"><head><meta charset=\"utf-8\"><title>FirepowerLoop Resource Server</title></head>\n" +
            "<body><p>FirepowerLoop resource server</p></body></html>\n";

        /// <summary>更新当前 Windows 或 Android 资源服对应的 Pages 平台目录。</summary>
        public static ResourceServerPublishResult Update(BuildTarget target)
        {
            var result = new ResourceServerPublishResult { Operation = Operation };
            string temp = null;
            try
            {
                string workspace = GetWorkspaceRoot();
                string releaseRoot = target == BuildTarget.Android
                    ? Path.Combine(workspace, "Release", "ResourceServer", "Android")
                    : Path.Combine(workspace, "Release", "ResourceServer");
                string platform = target == BuildTarget.Android ? "android" : "windows";

                if (!ResourceServerPublishUtility.TryFindLatestBundle(releaseRoot, out string bundle, out string findError))
                    return Fail(result, "查找本地资源服发布包", releaseRoot, findError);

                string source = Path.Combine(bundle, ResourceFilesName);
                string version = ReadPackageVersion(source);
                if (!YooAssetBuildUtility.ValidateBuildResult(source, version))
                    return Fail(result, "验证本地 ResourceFiles", source, "ResourceFiles 校验失败。");

                result.Version = version;
                result.SourcePackageDirectory = source;

                string repository = ResolveRepository(workspace);
                if (string.IsNullOrEmpty(repository))
                    return Fail(result, "选择 Pages 仓库", null, "未选择 GitHub Pages 仓库目录。");

                ValidateRepository(repository, workspace);
                string branch = RunGit(repository, "获取 Pages 分支", "branch --show-current").Trim();
                if (string.IsNullOrWhiteSpace(branch))
                    return Fail(result, "读取 Pages 分支", repository, "Pages 仓库当前处于 detached HEAD，无法安全推送。");

                EnsureGitNoStagedChanges(repository);
                string relativeTarget = platform;
                EnsureGitClean(repository, relativeTarget);
                EnsureGitClean(repository, "index.html");
                EnsureGitClean(repository, ".nojekyll");

                string targetDirectory = FullPath(Path.Combine(repository, relativeTarget));
                string temporaryDirectory = FullPath(Path.Combine(repository,
                    $".{relativeTarget}.firepower-pages.{Guid.NewGuid():N}.tmp"));
                temp = temporaryDirectory;
                EnsureWithin(temporaryDirectory, repository, "Pages 临时目录");
                CopyDirectory(source, temporaryDirectory);
                if (!YooAssetBuildUtility.ValidateBuildResult(temporaryDirectory, version))
                    throw new InvalidOperationException("Pages 临时 ResourceFiles 校验失败。");
                if (!DirectoriesEqual(source, temporaryDirectory))
                    throw new InvalidOperationException("Pages 临时目录与本地 ResourceFiles 内容不一致。");

                EnsurePagesEntryFiles(repository);
                ReplaceDirectory(targetDirectory, temporaryDirectory, repository, relativeTarget);
                temp = null;

                result.BundleDirectory = targetDirectory;
                result.ResourceFilesSucceeded = true;
                CommitAndPush(repository, branch, relativeTarget);
                result.Success = true;
                return result;
            }
            catch (Exception exception)
            {
                CleanupDirectory(temp);
                return Fail(result, "同步 GitHub Pages", result.BundleDirectory, exception.Message);
            }
        }

        private static ResourceServerPublishResult Fail(ResourceServerPublishResult result, string stage, string directory, string error)
        {
            result.Success = false;
            result.BundleDirectory = directory;
            result.Error = $"{stage}失败：{error}";
            Debug.LogError($"[{Operation}] {result.Error}");
            return result;
        }

        private static string ResolveRepository(string workspace)
        {
            string key = RepositoryPreferenceKey(workspace);
            string saved = EditorPrefs.GetString(key, string.Empty);
            if (!string.IsNullOrWhiteSpace(saved) && Directory.Exists(saved))
                return FullPath(saved);

            if (Application.isBatchMode)
                throw new InvalidOperationException("尚未配置 GitHub Pages 仓库目录。编辑器菜单首次运行时请选择独立的 Pages 仓库目录。");

            string selected = EditorUtility.OpenFolderPanel(
                "选择 GitHub Pages 仓库目录",
                string.IsNullOrWhiteSpace(saved) ? workspace : saved,
                string.Empty);
            if (string.IsNullOrWhiteSpace(selected))
                return null;

            selected = FullPath(selected);
            EditorPrefs.SetString(key, selected);
            return selected;
        }

        private static string RepositoryPreferenceKey(string workspace)
        {
            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(FullPath(workspace)));
                return RepositoryPreferencePrefix + Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '_').Replace('/', '-');
            }
        }

        private static void ValidateRepository(string repository, string workspace)
        {
            repository = FullPath(repository);
            workspace = FullPath(workspace);
            if (string.Equals(repository, workspace, StringComparison.OrdinalIgnoreCase) ||
                IsWithin(repository, workspace) || IsWithin(workspace, repository))
                throw new InvalidOperationException("GitHub Pages 仓库必须是当前 FirepowerLoop 工程之外的独立 Git 仓库。");
            if (!Directory.Exists(repository))
                throw new DirectoryNotFoundException($"GitHub Pages 仓库目录不存在：{repository}");

            string root = RunGit(repository, "验证 Pages 仓库", "rev-parse --show-toplevel").Trim();
            if (!string.Equals(FullPath(root), repository, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("所选目录不是 Git 仓库根目录，请选择包含 .git 的 Pages 仓库目录。");
            RunGit(repository, "验证 Pages 远端", "remote get-url origin");
        }

        private static void EnsureGitClean(string repository, string relativePath)
        {
            string status = RunGit(repository, "检查 Pages 工作区", $"status --porcelain --untracked-files=all -- {Quote(relativePath)}");
            if (!string.IsNullOrWhiteSpace(status))
                throw new InvalidOperationException($"Pages 工作区存在未提交改动，拒绝覆盖：{relativePath}");
        }

        private static void EnsureGitNoStagedChanges(string repository)
        {
            string staged = RunGit(repository, "检查已暂存改动", "diff --cached --name-only");
            if (!string.IsNullOrWhiteSpace(staged))
                throw new InvalidOperationException("Pages 仓库已有暂存改动，拒绝混入自动发布。");
        }

        private static void CommitAndPush(string repository, string branch, string platform)
        {
            EnsureGitNoStagedChanges(repository);

            RunGit(repository, "暂存 Pages 资源", $"add -- {Quote(platform)} {Quote("index.html")} {Quote(".nojekyll")}");
            string staged = RunGit(repository, "检查 Pages 资源改动", "diff --cached --name-only");
            if (string.IsNullOrWhiteSpace(staged))
                return;

            string version = ReadPackageVersion(Path.Combine(repository, platform));
            RunGit(repository, "提交 Pages 资源", $"commit -m {Quote($"更新{platform} GitHub Pages资源服 {version}")}");
            RunGit(repository, "推送 Pages 资源", $"push origin {Quote(branch)}");
        }

        private static void EnsurePagesEntryFiles(string repository)
        {
            string index = Path.Combine(repository, "index.html");
            if (!File.Exists(index))
                File.WriteAllText(index, DefaultIndex, new UTF8Encoding(false));
            string nojekyll = Path.Combine(repository, ".nojekyll");
            if (!File.Exists(nojekyll))
                File.WriteAllText(nojekyll, string.Empty, new UTF8Encoding(false));
        }

        private static void ReplaceDirectory(string target, string temporary, string repository, string relativeTarget)
        {
            string backup = FullPath(Path.Combine(repository, $".{relativeTarget}.firepower-pages.{Guid.NewGuid():N}.backup"));
            EnsureWithin(backup, repository, "Pages 备份目录");
            try
            {
                if (Directory.Exists(target))
                    Directory.Move(target, backup);
                Directory.Move(temporary, target);
                CleanupDirectory(backup);
            }
            catch
            {
                CleanupDirectory(target);
                if (Directory.Exists(backup))
                    Directory.Move(backup, target);
                throw;
            }
        }

        private static void CopyDirectory(string source, string target)
        {
            Directory.CreateDirectory(target);
            foreach (string directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
                Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, directory)));
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                string destination = Path.Combine(target, Path.GetRelativePath(source, file));
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(file, destination, false);
            }
        }

        private static bool DirectoriesEqual(string left, string right)
        {
            var leftFiles = Directory.GetFiles(left, "*", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(left, path)).OrderBy(path => path, StringComparer.Ordinal).ToArray();
            var rightFiles = Directory.GetFiles(right, "*", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(right, path)).OrderBy(path => path, StringComparer.Ordinal).ToArray();
            if (!leftFiles.SequenceEqual(rightFiles, StringComparer.Ordinal))
                return false;
            foreach (string relative in leftFiles)
            {
                string leftPath = Path.Combine(left, relative);
                string rightPath = Path.Combine(right, relative);
                if (new FileInfo(leftPath).Length != new FileInfo(rightPath).Length ||
                    !FilesEqual(leftPath, rightPath))
                    return false;
            }
            return true;
        }

        private static bool FilesEqual(string left, string right)
        {
            using (var sha = SHA256.Create())
            using (var leftStream = File.OpenRead(left))
            using (var rightStream = File.OpenRead(right))
            {
                return sha.ComputeHash(leftStream).SequenceEqual(sha.ComputeHash(rightStream));
            }
        }

        private static string ReadPackageVersion(string resourceDirectory)
        {
            string path = Path.Combine(resourceDirectory, $"{PackageName}.version");
            if (!File.Exists(path))
                throw new FileNotFoundException($"版本文件不存在：{path}");
            string version = File.ReadAllText(path).Trim();
            if (string.IsNullOrWhiteSpace(version))
                throw new InvalidOperationException($"版本文件为空：{path}");
            return version;
        }

        private static string RunGit(string repository, string stage, string arguments)
        {
            string gitExecutable = ResolveGitExecutable();
            var info = new ProcessStartInfo
            {
                FileName = gitExecutable,
                Arguments = arguments,
                WorkingDirectory = repository,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            string effectivePath = ResolveGitSearchPath();
            if (!string.IsNullOrWhiteSpace(effectivePath))
                info.EnvironmentVariables["PATH"] = effectivePath;
            using (var process = Process.Start(info))
            {
                if (process == null)
                    throw new InvalidOperationException($"{stage}失败：无法启动 git。");
                string output = process.StandardOutput.ReadToEnd();
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0)
                    throw new InvalidOperationException(
                        $"{stage}失败（退出码 {process.ExitCode}）：{TrimDiagnostic(error, output)}");
                return output;
            }
        }

        /// <summary>
        /// Unity 由 Hub 启动时可能继承旧 PATH；重新合并用户和系统 PATH，避免终端能用 Git 而编辑器找不到。
        /// </summary>
        private static string ResolveGitSearchPath()
        {
            var paths = new List<string>();
            AddPathEntries(paths, Environment.GetEnvironmentVariable("PATH"));
            try { AddPathEntries(paths, Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User)); }
            catch (Exception) { }
            try { AddPathEntries(paths, Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.Machine)); }
            catch (Exception) { }
            return string.Join(Path.PathSeparator.ToString(), paths);
        }

        /// <summary>优先使用 PATH 中的真实 git.exe，失败时保留 git 名称让系统自行解析。</summary>
        private static string ResolveGitExecutable()
        {
            string searchPath = ResolveGitSearchPath();
            foreach (string directory in searchPath.Split(new[] { Path.PathSeparator }, StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate = Path.Combine(directory.Trim(), "git.exe");
                if (File.Exists(candidate))
                    return candidate;
            }
            return "git";
        }

        private static void AddPathEntries(List<string> paths, string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            foreach (string entry in value.Split(new[] { Path.PathSeparator }, StringSplitOptions.RemoveEmptyEntries))
            {
                string normalized = entry.Trim().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (string.IsNullOrWhiteSpace(normalized) ||
                    paths.Any(existing => string.Equals(existing, normalized, StringComparison.OrdinalIgnoreCase)))
                    continue;
                paths.Add(normalized);
            }
        }

        private static string TrimDiagnostic(string error, string output)
        {
            string text = string.IsNullOrWhiteSpace(error) ? output : error;
            text = text?.Trim();
            return string.IsNullOrWhiteSpace(text) ? "git 未返回诊断文本。" : text;
        }

        private static string Quote(string value)
        {
            return "\"" + (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }

        private static string GetWorkspaceRoot()
        {
            string clientRoot = Directory.GetParent(Application.dataPath)?.FullName
                ?? throw new InvalidOperationException("无法解析 Client 项目根目录。");
            return Directory.GetParent(clientRoot)?.FullName
                ?? throw new InvalidOperationException("无法解析工作区根目录。");
        }

        private static string FullPath(string path) => Path.GetFullPath(path);

        private static bool IsWithin(string path, string root)
        {
            string fullPath = FullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string fullRoot = FullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return fullPath.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        private static void EnsureWithin(string path, string root, string description)
        {
            if (!IsWithin(path, root))
                throw new InvalidOperationException($"{description}必须位于指定根目录内：{path}");
        }

        private static void CleanupDirectory(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
                return;
            Directory.Delete(directory, true);
        }
    }
}
#endif
