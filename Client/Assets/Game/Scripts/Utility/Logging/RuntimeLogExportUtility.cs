using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// 把已收集的运行时日志保存为诊断文件。
    /// </summary>
    public static class RuntimeLogExportUtility
    {
        public static string Export(IEnumerable<RuntimeLogEntry> entries, AppState appState, string directory = null, DateTime? now = null, string mapId = "")
        {
            directory ??= Path.Combine(Application.persistentDataPath, "Logs");
            Directory.CreateDirectory(directory);
            var timestamp = (now ?? DateTime.Now).ToString("yyyyMMdd-HHmmss");
            var path = Path.Combine(directory, $"RuntimeLog-{timestamp}.txt");
            File.WriteAllText(path, RuntimeLogTextFormatter.Format(entries, appState, mapId));
            return path;
        }
    }
}
