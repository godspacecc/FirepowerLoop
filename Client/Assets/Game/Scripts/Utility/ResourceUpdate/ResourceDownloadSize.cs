using System.Globalization;
using SharedBoot;

namespace Game
{
    /// <summary>把下载字节数格式化为适合界面显示的大小文字。</summary>
    public static class ResourceDownloadSize
    {
        /// <summary>小文件显示为 B 或 KB；较大文件按 MiB 换算后显示为 MB。</summary>
        /// <param name="bytes">字节数；零或负值显示为 0 B。</param>
        public static string Format(long bytes)
        {
            if (bytes <= 0) return "0 B";
            if (bytes < 1024) return bytes.ToString(CultureInfo.InvariantCulture) + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024d).ToString("F1", CultureInfo.InvariantCulture) + " KB";
            return ByteSizeUtility.ToMiB(bytes).ToString("F1", CultureInfo.InvariantCulture) + " MB";
        }
    }
}
