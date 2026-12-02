using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Boot
{
    /// <summary>在 Game 本地化系统启动前，为 Boot 界面读取启动语言和基础文案。</summary>
    public static class FoundationText
    {
        private const string DefaultLanguage = "zh-CN";
        private const string SettingsDirectory = "Settings";
        private const string SettingsFile = "settings.json";
        private const string SettingsBackupFile = "settings.backup.json";
        private const string LocalizationResourcePath = "Localization/";

        private static readonly HashSet<string> SupportedLanguages = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "zh-CN",
            "en-US"
        };

        private static readonly Dictionary<string, Dictionary<string, string>> Tables =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        private static string language;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            language = null;
            Tables.Clear();
        }

        /// <summary>按启动语言取文案，当前语言缺键时回退到简体中文，再回退到键名。</summary>
        public static string Get(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return string.Empty;
            }

            string currentLanguage = Language;
            if (TryGetText(currentLanguage, key, out var text) ||
                TryGetText(DefaultLanguage, key, out text))
            {
                return text;
            }

            return key;
        }

        /// <summary>允许启动宿主或测试指定语言；不支持的代码回退到默认语言。</summary>
        public static void UseLanguage(string languageCode)
        {
            language = NormalizeLanguage(languageCode);
        }

        private static string Language => language ?? (language = ReadSavedLanguage());

        private static bool TryGetText(string languageCode, string key, out string text)
        {
            text = null;
            if (!Tables.TryGetValue(languageCode, out var table))
            {
                table = LoadTable(languageCode);
                Tables[languageCode] = table;
            }

            return table.TryGetValue(key, out text);
        }

        private static Dictionary<string, string> LoadTable(string languageCode)
        {
            var table = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                var asset = Resources.Load<TextAsset>(LocalizationResourcePath + languageCode);
                var source = asset == null ? null : JsonUtility.FromJson<LanguageTable>(asset.text);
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
            return TryNormalizeLanguage(languageCode, out string normalized) ? normalized : DefaultLanguage;
        }

        private static bool TryNormalizeLanguage(string languageCode, out string normalized)
        {
            normalized = null;
            if (string.IsNullOrWhiteSpace(languageCode))
            {
                return false;
            }

            foreach (string supportedLanguage in SupportedLanguages)
            {
                if (string.Equals(supportedLanguage, languageCode.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    normalized = supportedLanguage;
                    return true;
                }
            }

            return false;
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
