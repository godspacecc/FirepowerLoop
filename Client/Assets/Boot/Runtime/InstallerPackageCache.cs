using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Boot
{
    /// <summary>记录已校验安装包的版本，并在启动时清理不再需要的安装包。</summary>
    public static class InstallerPackageCache
    {
        /// <summary>安装包版本记录文件的后缀。</summary>
        private const string ReceiptSuffix = ".receipt.json";

        /// <summary>已校验安装包的版本记录。</summary>
        [Serializable]
        private sealed class Receipt
        {
            /// <summary>记录格式版本。</summary>
            public int schemaVersion;
            /// <summary>安装包所属的应用身份。</summary>
            public string identity;
            /// <summary>安装包版本名称。</summary>
            public string version;
            /// <summary>Android 版本码或 Windows 发布序号；大于零才有效。</summary>
            public int release;
        }

        /// <summary>按当前安装版本清理已登记的旧安装包；清理失败不影响启动。</summary>
        public static void CleanCurrentInstallation()
        {
            try
            {
                if (AndroidApkInstaller.Supported)
                    CleanInstalled(AndroidApkInstaller.UpdateDirectory, ".apk", Application.identifier,
                        Application.version, AndroidApkInstaller.CurrentVersionCode);
                else if (WindowsInstaller.Supported)
                {
                    var installed = WindowsUpdateManifest.ReadInstalled();
                    if (installed != null)
                        CleanInstalled(WindowsInstaller.UpdateDirectory, ".exe", installed.productId,
                            installed.versionName, installed.releaseNumber);
                }
            }
            catch (Exception)
            {
                // 清理失败不影响游戏启动。
            }
        }

        /// <summary>安装包校验通过后登记版本；记录失败不影响下载或安装。</summary>
        public static void RecordVerified(string root, string extension, string hash, string identity, string version, int release)
        {
            if (!ValidExtension(extension) || !ValidHash(hash) || string.IsNullOrEmpty(identity) ||
                !TryVersion(version, out _) || release <= 0) return;
            string temporary = null;
            try
            {
                if (!Directory.Exists(root) || IsLink(root)) return;
                string package = Path.Combine(root, hash.ToLowerInvariant() + extension);
                if (!File.Exists(package) || IsLink(package)) return;
                string receipt = package + ReceiptSuffix;
                if (File.Exists(receipt) && IsLink(receipt)) return;
                temporary = receipt + ".tmp-" + Guid.NewGuid().ToString("N");
                File.WriteAllText(temporary, JsonUtility.ToJson(new Receipt
                    { schemaVersion = 1, identity = identity, version = version, release = release }));
                // 完整写入后才登记版本，未完成的临时文件不会触发清理。
                if (File.Exists(receipt)) File.Delete(receipt);
                File.Move(temporary, receipt);
            }
            catch (Exception) { }
            finally
            {
                try { if (temporary != null && File.Exists(temporary)) File.Delete(temporary); }
                catch (Exception) { }
            }
        }

        /// <summary>清理当前版本及更旧的已登记安装包；未登记或删除失败的文件保留。</summary>
        public static void CleanInstalled(string root, string extension, string identity, string version, int release)
        {
            if (!ValidExtension(extension) || string.IsNullOrEmpty(identity) || release <= 0 ||
                !TryVersion(version, out var installed)) return;
            try
            {
                if (!Directory.Exists(root) || IsLink(root)) return;
                foreach (string receiptPath in Directory.GetFiles(root, "*" + extension + ReceiptSuffix))
                {
                    try
                    {
                        string fileName = Path.GetFileName(receiptPath);
                        string hash = fileName.Substring(0, fileName.Length - extension.Length - ReceiptSuffix.Length);
                        if (!ValidHash(hash) || IsLink(receiptPath) || new FileInfo(receiptPath).Length > 65536) continue;
                        var receipt = JsonUtility.FromJson<Receipt>(File.ReadAllText(receiptPath));
                        if (receipt == null || receipt.schemaVersion != 1 || receipt.identity != identity ||
                            receipt.release <= 0 || receipt.release > release ||
                            !TryVersion(receipt.version, out var downloaded) || downloaded.CompareTo(installed) > 0) continue;
                        string package = receiptPath.Substring(0, receiptPath.Length - ReceiptSuffix.Length);
                        if (File.Exists(package) && IsLink(package)) continue;
                        // 安装包删除失败时保留记录，下次启动还可重试。
                        if (File.Exists(package)) File.Delete(package);
                        File.Delete(receiptPath);
                    }
                    catch (Exception) { }
                }
            }
            catch (Exception) { }
        }

        /// <summary>检查是否支持该安装包文件类型。</summary>
        private static bool ValidExtension(string extension) => extension == ".apk" || extension == ".exe";

        /// <summary>检查文件校验值是否由 64 个十六进制字符组成。</summary>
        private static bool ValidHash(string hash) => Regex.IsMatch(hash ?? "", @"\A[0-9a-fA-F]{64}\z");

        /// <summary>检查路径是否为链接或重解析点。</summary>
        private static bool IsLink(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

        /// <summary>解析三段式版本号。</summary>
        private static bool TryVersion(string value, out Version version)
        {
            version = null;
            return Regex.IsMatch(value ?? "", @"\A[0-9]+\.[0-9]+\.[0-9]+\z") && Version.TryParse(value, out version);
        }
    }
}
