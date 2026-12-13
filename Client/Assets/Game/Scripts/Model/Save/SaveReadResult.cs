namespace Game
{
    /// <summary>本局存档检查结果；损坏或不支持的文件不能被新局覆盖。</summary>
    public enum SaveFileStatus
    {
        /// <summary>存档文件不存在。</summary>
        Missing,
        /// <summary>存档文件格式有效且可读取。</summary>
        Valid,
        /// <summary>存档文件存在，但内容损坏或无法解析。</summary>
        Corrupted,
        /// <summary>存档文件版本或格式不受当前程序支持。</summary>
        Unsupported
    }
    /// <summary>存档读取结果，负责保存读取状态和诊断信息。</summary>
    public sealed class SaveReadResult<T>
    {
        public SaveFileStatus Status { get; set; }
        public T Data { get; set; }
        public string Error { get; set; }
        public bool FromBackup { get; set; }
        public bool IsValid => Status == SaveFileStatus.Valid && Data != null;
    }
}
