using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Boot
{
    /// <summary>为 Boot 和 Game 提供统一的语言回退、文案查找与格式化；Boot 文案先从安装包读取。</summary>
    public static class FoundationText
    {
        private const string SettingsDirectory = "Settings";
        private const string SettingsFile = "settings.json";
        private const string SettingsBackupFile = "settings.backup.json";
        private const string LocalizationResourcePath = "Localization/";

        private static readonly Dictionary<string, Dictionary<string, string>> Tables =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Dictionary<string, string>> GameTables =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        private static string language;
        private static string defaultLanguage;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            language = null;
            defaultLanguage = null;
            Tables.Clear();
            GameTables.Clear();
        }

        /// <summary>按当前语言取文案，当前语言缺键时回退到默认语言，再回退到键名。</summary>
        public static string Get(string key)
        {
            return Get(key, Array.Empty<object>());
        }

        /// <summary>按当前语言取文案，并格式化其中的参数占位符。</summary>
        public static string Get(string key, params object[] args)
        {
            return Translate(Language, key, args);
        }

        /// <summary>按指定语言取文案，供 Game 将玩家选定的语言交给统一查找服务。</summary>
        public static string Translate(string languageCode, string key, params object[] args)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return string.Empty;
            }

            string currentLanguage = NormalizeLanguage(languageCode);
            string text = TryGetText(currentLanguage, key, out var currentText)
                ? currentText
                : TryGetText(DefaultLanguage, key, out var defaultText)
                    ? defaultText
                    : key;

            if (args == null || args.Length == 0)
            {
                return text;
            }

            try
            {
                return string.Format(text, args);
            }
            catch (FormatException exception)
            {
                Debug.LogWarning($"[FoundationText] 本地化格式化失败：key={key}，底层错误：{exception.Message}");
                return text;
            }
        }

        /// <summary>将 Game 从 YooAsset 读到的完整语言表交给统一查找服务。</summary>
        public static void SetLanguageTable(string languageCode, IReadOnlyDictionary<string, string> entries)
        {
            string normalizedLanguage = NormalizeLanguage(languageCode);
            var table = new Dictionary<string, string>(StringComparer.Ordinal);
            if (entries != null)
            {
                foreach (var entry in entries)
                {
                    if (!string.IsNullOrWhiteSpace(entry.Key) && entry.Value != null)
                    {
                        table[entry.Key] = entry.Value;
                    }
                }
            }

            GameTables[normalizedLanguage] = table;
        }

        /// <summary>清除上一个 Game 本地化实例的完整表，保留安装包中的 Boot 文案缓存。</summary>
        public static void ClearGameTables()
        {
            GameTables.Clear();
        }

        /// <summary>设置 Game 语言配置指定的默认语言；启动阶段使用生成的默认值。</summary>
        public static void SetDefaultLanguage(string languageCode)
        {
            defaultLanguage = NormalizeLanguage(languageCode);
        }

        /// <summary>返回指定语言当前已加载的本地化键。</summary>
        public static IReadOnlyCollection<string> GetKeys(string languageCode)
        {
            string normalizedLanguage = NormalizeLanguage(languageCode);
            return GameTables.TryGetValue(normalizedLanguage, out var gameTable)
                ? gameTable.Keys.ToArray()
                : GetTable(normalizedLanguage).Keys.ToArray();
        }

        /// <summary>允许启动宿主或测试指定语言；不支持的代码回退到默认语言。</summary>
        public static void UseLanguage(string languageCode)
        {
            language = NormalizeLanguage(languageCode);
        }

        private static string Language => language ?? (language = ReadSavedLanguage());
        private static string DefaultLanguage => defaultLanguage ?? BootTexts.DefaultLanguageCode;

        private static bool TryGetText(string languageCode, string key, out string text)
        {
            text = null;
            string normalizedLanguage = NormalizeLanguage(languageCode);
            return (GameTables.TryGetValue(normalizedLanguage, out var gameTable) &&
                    gameTable.TryGetValue(key, out text)) ||
                   GetTable(normalizedLanguage).TryGetValue(key, out text);
        }

        private static Dictionary<string, string> GetTable(string languageCode)
        {
            string normalizedLanguage = NormalizeLanguage(languageCode);
            if (!Tables.TryGetValue(normalizedLanguage, out var table))
            {
                table = LoadTable(normalizedLanguage);
                Tables[normalizedLanguage] = table;
            }

            return table;
        }

        private static Dictionary<string, string> LoadTable(string languageCode)
        {
            var table = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                var asset = Resources.Load<TextAsset>(LocalizationResourcePath + languageCode);
                string json = asset == null ? null : asset.text?.TrimStart('\uFEFF');
                var source = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<LanguageTable>(json);
                if (source?.entries == null)
                {
                    return table;
                }

                foreach (var entry in source.entries)
                {
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.key) && entry.text != null)
                    {
                        table[entry.key] = entry.text;
                    }
                }
            }
            catch (Exception exception) when (exception is ArgumentException || exception is IOException || exception is InvalidOperationException)
            {
                Debug.LogWarning($"[Boot.FoundationText] 本地化表读取失败：{languageCode}，{exception.Message}");
            }

            return table;
        }

        private static string ReadSavedLanguage()
        {
            string directory = Path.Combine(Application.persistentDataPath, SettingsDirectory);
            foreach (string fileName in new[] { SettingsFile, SettingsBackupFile })
            {
                try
                {
                    string path = Path.Combine(directory, fileName);
                    if (!File.Exists(path))
                    {
                        continue;
                    }

                    var settings = JsonUtility.FromJson<LanguagePreference>(File.ReadAllText(path));
                    if (TryNormalizeLanguage(settings?.languageCode, out string candidate))
                    {
                        return candidate;
                    }
                }
                catch (Exception exception) when (exception is ArgumentException || exception is IOException || exception is UnauthorizedAccessException || exception is FormatException)
                {
                    // 主设置损坏或不可读时继续尝试备份；两份均不可用则使用默认语言。
                }
            }

            return DefaultLanguage;
        }

        private static string NormalizeLanguage(string languageCode)
        {
            return BootTexts.ResolveLanguageCode(languageCode);
        }

        private static bool TryNormalizeLanguage(string languageCode, out string normalized)
        {
            normalized = BootTexts.ResolveLanguageCode(languageCode);
            return !string.IsNullOrWhiteSpace(languageCode) &&
                   string.Equals(languageCode.Trim(), normalized, StringComparison.OrdinalIgnoreCase);
        }

        [Serializable]
        private sealed class LanguagePreference
        {
            public string languageCode;
        }

        [Serializable]
        private sealed class LanguageTable
        {
            public LanguageEntry[] entries;
        }

        [Serializable]
        private sealed class LanguageEntry
        {
            public string key;
            public string text;
        }
    }
}
