using System.Threading;
using System;
using Boot;
using Cysharp.Threading.Tasks;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>查询是否有适用于当前安装包的更新，只返回查询结果。</summary>
    public interface IApplicationUpdateChecker : IUtility
    {
        UniTask<ApkUpdateManifest> CheckAsync(string resourceServer, CancellationToken cancellation);
    }

    /// <summary>通过 Boot 的更新流程检查 Android 安装包版本。</summary>
    public sealed class ApplicationUpdateChecker : IApplicationUpdateChecker
    {
        public async UniTask<ApkUpdateManifest> CheckAsync(string resourceServer, CancellationToken cancellation)
        {
            if (!AndroidApkInstaller.Supported || string.IsNullOrWhiteSpace(resourceServer)) return null;
            return await ApkUpdateFlow.CheckAsync(resourceServer, Application.identifier, Application.version,
                AndroidApkInstaller.CurrentVersionCode, cancellation, throwOnFailure: true);
        }
    }
    /// <summary>查询 Windows 安装包是否有更新。</summary>
    public interface IWindowsApplicationUpdateChecker : IUtility
    {
        UniTask<WindowsUpdateManifest> CheckAsync(string server, CancellationToken token);
    }

    /// <summary>读取 Windows 平台的最新安装包信息。</summary>
    public sealed class WindowsApplicationUpdateChecker : IWindowsApplicationUpdateChecker
    {
        public async UniTask<WindowsUpdateManifest> CheckAsync(string server, CancellationToken token)
        {
            if (!WindowsInstaller.Supported || string.IsNullOrWhiteSpace(server)) return null;
            var local = WindowsUpdateManifest.ReadInstalled();
            if (local == null) throw new InvalidOperationException("Windows 本地安装包身份不可用");
            return await WindowsUpdateFlow.CheckAsync(server, local.releaseNumber, token, throwOnFailure: true);
        }
    }
}
