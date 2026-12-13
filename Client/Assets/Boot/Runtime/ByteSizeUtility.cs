namespace SharedBoot
{
    /// <summary>统一换算项目中用于展示的文件大小。</summary>
    public static class ByteSizeUtility
    {
        /// <summary>一 MiB 对应的字节数。</summary>
        private const double BytesPerMiB = 1024d * 1024d;

        /// <summary>将字节数换算为 MiB；显示精度和区域格式由调用处决定。</summary>
        /// <param name="bytes">文件大小，单位为字节。</param>
        public static double ToMiB(long bytes) => bytes / BytesPerMiB;
    }
}
