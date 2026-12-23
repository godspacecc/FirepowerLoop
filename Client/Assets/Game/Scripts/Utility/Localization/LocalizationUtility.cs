using System.Collections.Generic;
using System.Linq;
using Boot;
using Newtonsoft.Json.Linq;
using QFramework;

namespace Game
{
    /// <summary>读取游戏语言目录和完整语言表，并将翻译交给 Boot 的统一文案查找服务。</summary>
    public sealed class LocalizationUtility : IUtility
    {
        public const string LanguagesAddress = "languages.json";

        // 资源尚未就绪或目录无效时，使用游戏内置的语言。
        private static readonly LanguageConfig FallbackConfig = new LanguageConfig(
            new List<LocalizationLanguage>
            {
                new LocalizationLanguage("zh-CN", "简体中文"),
                new LocalizationLanguage("en-US", "English")
            },
            "zh-CN");

        // 目录和翻译表跟随当前架构使用的资源加载器。
        private IResourceLoader languageConfigLoader;
        private LanguageConfig languageConfig;
        private IResourceLoader configuredTableLoader;

        public IReadOnlyList<LocalizationLanguage> Languages => GetLanguageConfig().Languages;

        public LocalizationLanguage DefaultLanguage => GetLanguageConfig().DefaultLanguage;

        /// <summary>按语言代码查询，未知代码回退到配置默认语言。</summary>
        public LocalizationLanguage FindOrDefault(string code)
        {
            var config = GetLanguageConfig();
            return config.Languages.FirstOrDefault(language => language.Code == code) ?? config.DefaultLanguage;
        }

        public LocalizationUtility(bool loadConfiguredTables = true)
        {
            FoundationText.ClearGameTables();
            if (loadConfiguredTables)
            {
                InitializeConfiguredTables();
            }
        }

        public void InitializeConfiguredTables()
        {
            var loader = ResourceLoader.Current;
            if (!ResourceLoader.IsConfigured || ReferenceEquals(configuredTableLoader, loader))
            {
                return;
            }

            if (configuredTableLoader != null)
            {
                FoundationText.ClearGameTables();
            }

            var config = GetLanguageConfig();
            FoundationText.SetDefaultLanguage(config.DefaultLanguage.Code);
            foreach (var language in config.Languages)
            {
                var json = ResourceLoader.LoadText($"{language.Code}.json");
                if (!string.IsNullOrWhiteSpace(json))
                {
                    SetLanguageTable(language.Code, json);
                }
            }

            configuredTableLoader = loader;
        }

        public void LoadFromJson(string languageCode, string json)
        {
            SetLanguageTable(FindOrDefault(languageCode).Code, json);
        }

        /// <summary>解析指定语言的文案并交给共享查找服务。</summary>
        private static void SetLanguageTable(string languageCode, string json)
        {
            if (string.IsNullOrWhiteSpace(json) || !RuntimeJson.TryParseStringTable(json, out var parsedTable))
            {
                Log.Warning($"[LocalizationUtility] 本地化 JSON 不是对象：{languageCode}。");
                FoundationText.SetLanguageTable(languageCode, null);
                return;
            }

            FoundationText.SetLanguageTable(languageCode, parsedTable);
        }

        public string Translate(string languageCode, string key, params object[] args)
        {
            InitializeConfiguredTables();
            return FoundationText.Translate(languageCode, key, args);
        }

        public IReadOnlyCollection<string> GetKeys(string languageCode)
        {
            InitializeConfiguredTables();
            return FoundationText.GetKeys(languageCode);
        }

        /// <summary>读取当前资源加载器的目录，资源就绪前的回退结果不缓存。</summary>
        private LanguageConfig GetLanguageConfig()
        {
            if (!ResourceLoader.IsConfigured)
            {
                return FallbackConfig;
            }

            var loader = ResourceLoader.Current;
            if (!ReferenceEquals(languageConfigLoader, loader))
            {
                languageConfig = ReadLanguageConfig();
                languageConfigLoader = loader;
            }

            return languageConfig;
        }

        /// <summary>按配置顺序读取语言代码和显示名称。</summary>
        private static LanguageConfig ReadLanguageConfig()
        {
            var json = ResourceLoader.LoadText(LanguagesAddress);
            if (!RuntimeJson.TryParseObject(json, out var root) || !(root["languages"] is JArray entries))
            {
                return FallbackConfig;
            }

            var languages = new List<LocalizationLanguage>();
            var usedCodes = new HashSet<string>();
            foreach (var entry in entries.OfType<JObject>())
            {
                var code = RuntimeJson.GetString(entry, "code");
                if (string.IsNullOrWhiteSpace(code) || !usedCodes.Add(code))
                {
                    continue;
                }

                var label = RuntimeJson.GetString(entry, "label");
                languages.Add(new LocalizationLanguage(code, string.IsNullOrWhiteSpace(label) ? code : label));
            }

            return languages.Count == 0
                ? FallbackConfig
                : new LanguageConfig(languages, RuntimeJson.GetString(root, "default"));
        }

        /// <summary>保存有序的语言选项和已解析的默认语言。</summary>
        private sealed class LanguageConfig
        {
            public LanguageConfig(List<LocalizationLanguage> languages, string defaultCode)
            {
                Languages = languages.AsReadOnly();
                DefaultLanguage = languages.FirstOrDefault(language => language.Code == defaultCode) ?? languages[0];
            }

            public IReadOnlyList<LocalizationLanguage> Languages { get; }
            public LocalizationLanguage DefaultLanguage { get; }
        }
    }
}
