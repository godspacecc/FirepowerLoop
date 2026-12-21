using System;
using System.IO;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using SharedBoot;

namespace Boot
{
    /// <summary>启动前可选整包更新事务；拥有请求和临时文件，失败放行，不管理 YooAsset 或游戏存档。</summary>
    public sealed class ApkUpdateFlow
    {
        private readonly Action<BootPresentationUpdate> publishPresentation;
        private readonly IBootUpdateInteraction interaction;
        /// <summary>本次启动已提示的服务器与版本组合；资源重试不得重复弹出同一提示。</summary>
        private string offered;
        private string installationDetails;
#if UNITY_INCLUDE_TESTS
        public Func<string, ApkUpdateManifest, CancellationToken, UniTask<ApkInstallResult>> TestInstallRequest;
        public Action<string> TestClipboardWriter;
#endif
        public ApkUpdateFlow(
            Action<BootPresentationUpdate> publishPresentation,
            IBootUpdateInteraction interaction)
        {
            this.publishPresentation = publishPresentation ?? throw new ArgumentNullException(nameof(publishPresentation));
            this.interaction = interaction ?? throw new ArgumentNullException(nameof(interaction));
        }

        public async UniTask RunAsync(string server, CancellationToken cancellation)
        {
            if (!AndroidApkInstaller.Supported) return;
            try
            {
                var manifest = await CheckAsync(server, Application.identifier, Application.version,
                    AndroidApkInstaller.CurrentVersionCode, cancellation);
                if (manifest == null) return;
                string key = server + "/" + manifest.versionName + "/" + manifest.sha256;
                if (offered == key) return;
                offered = key;
                string root = AndroidApkInstaller.UpdateDirectory;
                Directory.CreateDirectory(root);
                string path = Path.Combine(root, manifest.sha256.ToLowerInvariant() + ".apk");
                string message = BootTexts.BootUpdatePrompt(Application.version, manifest.versionName,
                    ByteSizeUtility.ToMiB(manifest.sizeBytes));
                bool ready = await VerifyAsync(manifest, path, cancellation);
                while (true)
                {
                    cancellation.ThrowIfCancellationRequested();
                    bool primary = await ChooseAsync(message,
                        ready ? BootTexts.BootUpdateActionInstall : BootTexts.BootUpdateActionDownload, cancellation);
                    if (!primary) return;
                    if (!ready)
                    {
                        bool? downloaded = await DownloadAsync(server, manifest, path, cancellation);
                        ready = downloaded == true;
                        message = ready ? BootTexts.BootUpdateMessageDownloadedandroid :
                            downloaded == null ? BootTexts.BootUpdateMessageDownloadcanceled :
                            BootTexts.BootUpdateMessageDownloadfailed;
                        continue;
                    }
                    // 复用文件与系统交接前再次验证，损坏文件永远不能进入安装入口。
                    if (!await VerifyAsync(manifest, path, cancellation))
                    {
                        installationDetails = null;
                        ready = false;
                        message = BootTexts.BootUpdateMessageVerificationfailed;
                        continue;
                    }
                    var result = await InstallAsync(path, manifest, cancellation);
                    if (result == null) return;
                    installationDetails = result.result < 0 ? result.ToCopyDetails(manifest) : null;
                    message = result.result == 0 ? BootTexts.BootUpdateMessageAndroidinstalleropened :
                        result.result == 1 ? BootTexts.BootUpdateMessageAndroidpermissionrequired : result.PlayerMessage;
                    // 交接成功不等于安装成功；恢复新选择，不等待焦点或缩放时间。
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception exception)
            {
                Debug.LogWarning($"[ApkUpdate] 可选整包更新已跳过：{exception.GetType().Name}");
            }
            finally
            {
                publishPresentation(BootPresentationUpdate.Normal(BootTexts.BootUpdateStatusCheckingresources));
            }
        }

        /// <summary>Boot 默认失败放行；游戏版本查询启用失败传播，避免把请求失败当作已无更新。</summary>
        public static async UniTask<ApkUpdateManifest> CheckAsync(string server, string package, string version,
            int code, CancellationToken cancellation, bool throwOnFailure = false)
        {
            using (var handler = new LimitedTextHandler())
            using (var request = new UnityWebRequest(server.TrimEnd('/') + "/app-update.json", "GET", handler, null))
            {
                request.timeout = 5;
                request.redirectLimit = 0;
                request.SetRequestHeader("Cache-Control", "no-cache");
                try
                {
                    await request.SendWebRequest().ToUniTask(cancellationToken: cancellation);
                    return request.result == UnityWebRequest.Result.Success
                        ? ApkUpdateManifest.ParseAvailable(handler.Text, package, version, code, throwOnFailure) : null;
                }
                catch (UnityWebRequestException)
                {
                    if (throwOnFailure) throw;
                    return null;
                }
            }
        }

        private async UniTask<bool> ChooseAsync(string message, string primary, CancellationToken cancellation)
        {
            BootUpdatePrompt prompt;
            Action copyDetails = null;
            if (string.IsNullOrEmpty(installationDetails))
            {
                prompt = BootUpdatePrompt.Choice(message, primary, BootTexts.BootUpdateActionLater);
            }
            else
            {
                prompt = BootUpdatePrompt.InstallFailure(message, installationDetails, primary,
                    BootTexts.BootUpdateActionLater);
                copyDetails = CopyInstallationDetails;
            }

            BootUpdateAction action = await interaction.RequestActionAsync(prompt, cancellation, copyDetails);
            return action == BootUpdateAction.Primary;
        }

        private void CopyInstallationDetails()
        {
#if UNITY_INCLUDE_TESTS
            if (TestClipboardWriter != null)
            {
                TestClipboardWriter(installationDetails);
            }
            else
#endif
            {
                GUIUtility.systemCopyBuffer = installationDetails;
            }

            interaction.ShowInstallerDetailsCopiedNotice();
        }

        /// <summary>安装交接期间提供独立稍后入口；取消立即释放选择，原生排队请求也随之失效。</summary>
        private async UniTask<ApkInstallResult> InstallAsync(string path, ApkUpdateManifest manifest, CancellationToken owner)
        {
            using (var request = CancellationTokenSource.CreateLinkedTokenSource(owner))
            {
                bool deferred = false;
                interaction.ShowInstalling(() =>
                {
                    deferred = true;
                    publishPresentation(BootPresentationUpdate.Normal(BootTexts.BootUpdateStatusCheckingresources));
                    request.Cancel();
                });
                try
                {
#if UNITY_INCLUDE_TESTS
                    var operation = TestInstallRequest != null ? TestInstallRequest(path, manifest, request.Token) :
                        AndroidApkInstaller.RequestInstallAsync(path, manifest, request.Token);
#else
                    var operation = AndroidApkInstaller.RequestInstallAsync(path, manifest, request.Token);
#endif
                    return await operation.AttachExternalCancellation(request.Token);
                }
                catch (OperationCanceledException) when (deferred && !owner.IsCancellationRequested) { return null; }
                catch (OperationCanceledException) { throw; }
                catch (Exception exception) { return ApkInstallResult.Failure("BRIDGE_EXCEPTION", "bridge", exception.ToString()); }
            }
        }

        private static async UniTask<bool> VerifyAsync(ApkUpdateManifest manifest, string path, CancellationToken cancellation)
        {
            bool valid = await UniTask.RunOnThreadPool(() => manifest.VerifyFile(path), cancellationToken: cancellation);
            await UniTask.SwitchToMainThread(cancellation);
            if (valid && Path.GetFileName(path) == manifest.sha256.ToLowerInvariant() + ".apk")
                InstallerPackageCache.RecordVerified(Path.GetDirectoryName(path), ".apk", manifest.sha256,
                    manifest.packageName, manifest.versionName, manifest.versionCode);
            return valid;
        }

        /// <summary>true 表示已验证提交，false 表示失败，null 表示玩家取消；仅临时文件由本次下载清理。</summary>
        private async UniTask<bool?> DownloadAsync(string server, ApkUpdateManifest manifest, string path, CancellationToken owner)
        {
            string temporary = InstallerTransfer.TemporaryPath(path);
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(owner);
            publishPresentation(BootPresentationUpdate.Downloading(
                BootTexts.BootUpdateStatusDownloadingpackage, 0f, 0, (ulong)manifest.sizeBytes,
                0, 0, 0, null));
            interaction.ShowDownload(() => cancellation.Cancel());
            try
            {
                string url = server.TrimEnd('/') + "/app-updates/android/" + manifest.apkFileName;
                await InstallerTransfer.DownloadAsync(url, temporary, manifest.sizeBytes, progress =>
                {
                    publishPresentation(BootPresentationUpdate.Downloading(
                        BootTexts.BootUpdateStatusDownloadingpackage, progress.Fraction,
                        progress.Bytes, progress.Total, 0, 0, progress.Speed, progress.RemainingSeconds));
                }, cancellation.Token);
                publishPresentation(BootPresentationUpdate.Busy(BootTexts.BootUpdateStatusVerifyingpackage));
                if (!await UniTask.RunOnThreadPool(() => InstallerTransfer.Publish(temporary, path,
                        manifest.sizeBytes, manifest.sha256, owner), cancellationToken: owner))
                    return false;
                InstallerPackageCache.RecordVerified(Path.GetDirectoryName(path), ".apk", manifest.sha256,
                    manifest.packageName, manifest.versionName, manifest.versionCode);
                return true;
            }
            catch (OperationCanceledException) when (!owner.IsCancellationRequested) { return null; }
            catch (OperationCanceledException) { throw; }
            catch (Exception exception)
            {
                Debug.LogWarning($"[ApkUpdate] 下载失败：{exception.GetType().Name}");
                return false;
            }
            finally
            {
                InstallerTransfer.CleanTemporary(temporary);
            }
        }

        /// <summary>只接收最多 64 KiB 的描述，拒绝服务器误发大文件。</summary>
        private sealed class LimitedTextHandler : DownloadHandlerScript
        {
            private readonly MemoryStream bytes = new MemoryStream();
            public string Text => Encoding.UTF8.GetString(bytes.ToArray());
            public LimitedTextHandler() : base(new byte[8192]) { }
            protected override bool ReceiveData(byte[] data, int length)
            {
                if (data == null || length < 0 || bytes.Length + length > 65536) return false;
                bytes.Write(data, 0, length);
                return true;
            }
            public override void Dispose() { bytes.Dispose(); base.Dispose(); }
        }
    }
}
