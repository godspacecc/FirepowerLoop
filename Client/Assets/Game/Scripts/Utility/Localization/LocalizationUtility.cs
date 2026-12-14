using System.Collections.Generic;
using Boot;
using QFramework;

namespace Game
{
    /// <summary>从 YooAsset 读取完整语言表，并交给 Boot 提供的统一文案查找服务。</summary>
    public sealed class LocalizationUtility : IUtility
    {
        private bool loadedConfiguredTables;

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
            if (loadedConfiguredTables)
            {
                return;
            }

            LoadConfiguredTables();
        }

        public void LoadFromJson(string languageCode, string json)
        {
            var language = LocalizationLanguages.FindOrDefault(languageCode);
            if (string.IsNullOrWhiteSpace(json) || !RuntimeJson.TryParseStringTable(json, out var parsedTable))
            {
                Log.Warning($"[LocalizationUtility] 本地化 JSON 不是对象：{language.Code}。");
                FoundationText.SetLanguageTable(language.Code, null);
                return;
            }

            FoundationText.SetLanguageTable(language.Code, parsedTable);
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

        private void LoadConfiguredTables()
        {
            loadedConfiguredTables = true;
            FoundationText.SetDefaultLanguage(LocalizationLanguages.Default.Code);
            foreach (var language in LocalizationLanguages.All)
            {
                var json = ResourceLoader.LoadText($"{language.Code}.json");
                if (!string.IsNullOrWhiteSpace(json))
                {
                    LoadFromJson(language.Code, json);
                }
            }
        }
    }
}
