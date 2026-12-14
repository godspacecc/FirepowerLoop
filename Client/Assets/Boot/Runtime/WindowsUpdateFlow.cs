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
    public sealed class WindowsUpdateFlow
    {
        private readonly Action<BootPresentationUpdate> publishPresentation;
        private readonly IBootUpdateInteraction interaction;
        /// <summary>本次启动已提示的服务器与版本组合；资源重试不得重复弹出同一提示。</summary>
        private string offered;

        public WindowsUpdateFlow(
            Action<BootPresentationUpdate> publishPresentation,
            IBootUpdateInteraction interaction)
        {
            this.publishPresentation = publishPresentation ?? throw new ArgumentNullException(nameof(publishPresentation));
            this.interaction = interaction ?? throw new ArgumentNullException(nameof(interaction));
        }

        public async UniTask<bool> RunAsync(string server, CancellationToken cancellation)
        {
            if (!WindowsInstaller.Supported) return false;
            var installed = WindowsUpdateManifest.ReadInstalled();
            if (installed == null) return false;
            try
            {
                var manifest = await CheckAsync(server, installed.releaseNumber, cancellation);
                if (manifest == null) return false;
                string key = server + "/" + manifest.versionName + "/" + manifest.sha256;
                if (offered == key) return false;
                offered = key;
                string root = WindowsInstaller.UpdateDirectory;
                Directory.CreateDirectory(root);
                string path = Path.Combine(root, manifest.sha256.ToLowerInvariant() + ".exe");
                string message = BootTexts.BootUpdatePrompt(installed.versionName, manifest.versionName,
                    ByteSizeUtility.ToMiB(manifest.sizeBytes));
                bool ready = await VerifyAsync(manifest, path, cancellation);
                while (true)
                {
                    cancellation.ThrowIfCancellationRequested();
                    bool primary = await ChooseAsync(message,
                        ready ? BootTexts.BootUpdateActionInstall : BootTexts.BootUpdateActionDownload, cancellation);
                    if (!primary) return false;
                    if (!ready)
                    {
                        bool? downloaded = await DownloadAsync(server, manifest, path, cancellation);
                        ready = downloaded == true;
                        message = ready ? BootTexts.BootUpdateMessageDownloadedwindows :
                            downloaded == null ? BootTexts.BootUpdateMessageDownloadcanceled :
                            BootTexts.BootUpdateMessageDownloadfailed;
                        continue;
                    }
                    // 复用文件与系统交接前再次验证，损坏文件永远不能进入安装入口。
                    if (!await VerifyAsync(manifest, path, cancellation))
                    {
                        ready = false;
                        message = BootTexts.BootUpdateMessageVerificationfailed;
                        continue;
                    }
                    cancellation.ThrowIfCancellationRequested();
                    if (WindowsInstaller.TryStart(path, out string failure)) return true;
                    message = BootTexts.BootUpdateMessageWindowsinstallerlaunchfailed(failure);
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception exception)
            {
                Debug.LogWarning($"[WindowsUpdate] 可选整包更新已跳过：{exception.GetType().Name}");
            }
            finally
            {
                publishPresentation(BootPresentationUpdate.Normal(BootTexts.BootUpdateStatusCheckingresources));
            }
            return false;
        }

        /// <summary>Boot 默认失败放行；游戏版本查询启用失败传播，避免失败熄灭红点。</summary>
        public static async UniTask<WindowsUpdateManifest> CheckAsync(string server, int currentRelease, CancellationToken cancellation, bool throwOnFailure = false)
        {
            using (var handler = new LimitedTextHandler())
            using (var request = new UnityWebRequest(server.TrimEnd('/') + "/app-update-windows.json", "GET", handler, null))
            {
                request.timeout = 5;
                request.redirectLimit = 0;
                request.SetRequestHeader("Cache-Control", "no-cache");
                try
                {
                    await request.SendWebRequest().ToUniTask(cancellationToken: cancellation);
                    return request.result == UnityWebRequest.Result.Success
                        ? WindowsUpdateManifest.ParseAvailable(handler.Text, currentRelease, throwOnFailure) : null;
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
            BootUpdateAction action = await interaction.RequestActionAsync(
                BootUpdatePrompt.Choice(message, primary, BootTexts.BootUpdateActionLater), cancellation);
            return action == BootUpdateAction.Primary;
                // 点击当帧清除旧标题、正文与已完成回调，不等待下一次资源状态渲染。
        }

        private static async UniTask<bool> VerifyAsync(WindowsUpdateManifest manifest, string path, CancellationToken cancellation)
        {
            bool valid = await UniTask.RunOnThreadPool(() => manifest.VerifyFile(path), cancellationToken: cancellation);
            await UniTask.SwitchToMainThread(cancellation);
            if (valid && Path.GetFileName(path) == manifest.sha256.ToLowerInvariant() + ".exe")
                UpdatePackageCache.RecordVerified(Path.GetDirectoryName(path), ".exe", manifest.sha256,
                    manifest.productId, manifest.versionName, manifest.releaseNumber);
            return valid;
        }

        /// <summary>true 表示已验证提交，false 表示失败，null 表示玩家取消；仅临时文件由本次下载清理。</summary>
        private async UniTask<bool?> DownloadAsync(string server, WindowsUpdateManifest manifest, string path, CancellationToken owner)
        {
            string temporary = InstallerTransfer.TemporaryPath(path);
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(owner);
            publishPresentation(BootPresentationUpdate.Downloading(
                BootTexts.BootUpdateStatusDownloadingpackage, 0f, 0, (ulong)manifest.sizeBytes,
                0, 0, 0, null));
            interaction.ShowDownload(() => cancellation.Cancel());
            try
            {
                string url = server.TrimEnd('/') + "/app-updates/windows/" + manifest.installerFileName;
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
                UpdatePackageCache.RecordVerified(Path.GetDirectoryName(path), ".exe", manifest.sha256,
                    manifest.productId, manifest.versionName, manifest.releaseNumber);
                return true;
            }
            catch (OperationCanceledException) when (!owner.IsCancellationRequested) { return null; }
            catch (OperationCanceledException) { throw; }
            catch (Exception exception)
            {
                Debug.LogWarning($"[WindowsUpdate] 下载失败：{exception.GetType().Name}");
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
