using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Game
{
    /// <summary>
    /// 标记翻译文件检查时发现的问题，例如 JSON 格式错误、缺少文案或占位符不匹配。
    /// </summary>
    public enum LocalizationValidationIssueType
    {
        /// <summary>语言文件不是有效的 JSON。</summary>
        InvalidJson,
        /// <summary>语言文件缺少基准语言中存在的键。</summary>
        MissingKey,
        /// <summary>同一键在不同语言中的格式占位符不一致。</summary>
        PlaceholderMismatch
    }

    /// <summary>
    /// 记录一条翻译文件问题，包括语言、文案编号和问题说明。
    /// </summary>
    public sealed class LocalizationValidationIssue
    {
        public LocalizationValidationIssue(
            LocalizationValidationIssueType type,
            string languageCode,
            string key,
            string message)
        {
            Type = type;
            LanguageCode = languageCode;
            Key = key;
            Message = message;
        }

        public LocalizationValidationIssueType Type { get; }
        public string LanguageCode { get; }
        public string Key { get; }
        public string Message { get; }

        public override string ToString()
        {
            return string.IsNullOrEmpty(Key)
                ? $"[{Type}] {LanguageCode}: {Message}"
                : $"[{Type}] {LanguageCode}/{Key}: {Message}";
        }
    }

    /// <summary>
    /// 保存翻译文件检查结果；IsValid 表示文件是否通过检查。
    /// </summary>
    public sealed class LocalizationValidationReport
    {
        public LocalizationValidationReport(IReadOnlyList<LocalizationValidationIssue> issues)
        {
            Issues = issues;
        }

        public IReadOnlyList<LocalizationValidationIssue> Issues { get; }
        public bool IsValid => Issues.Count == 0;
    }

    /// <summary>
    /// 检查各语言文件的格式、文案编号和占位符是否一致，并生成结果报告。
    /// </summary>
    public static class LocalizationValidator
    {
        private static readonly Regex PlaceholderRegex = new Regex(@"\{(\d+)\}", RegexOptions.Compiled);

        public static LocalizationValidationReport ValidateJsonTables(IReadOnlyDictionary<string, string> jsonByLanguage)
        {
            var issues = new List<LocalizationValidationIssue>();
            var tables = new Dictionary<string, Dictionary<string, string>>();

            foreach (var pair in jsonByLanguage)
            {
                var table = ParseTable(pair.Key, pair.Value, issues);
                if (table != null)
                {
                    tables[pair.Key] = table;
                }
            }

            ValidateKeySets(tables, issues);
            ValidatePlaceholders(tables, issues);

            return new LocalizationValidationReport(issues);
        }

        private static Dictionary<string, string> ParseTable(
            string languageCode,
            string json,
            List<LocalizationValidationIssue> issues)
        {
            if (string.IsNullOrWhiteSpace(json) || !RuntimeJson.TryParseStringTable(json, out var parsedTable))
            {
                issues.Add(new LocalizationValidationIssue(
                    LocalizationValidationIssueType.InvalidJson,
                    languageCode,
                    string.Empty,
                    "本地化 JSON 必须是非空对象。"));
                return null;
            }

            return new Dictionary<string, string>(parsedTable, StringComparer.Ordinal);
        }

        private static void ValidateKeySets(
            Dictionary<string, Dictionary<string, string>> tables,
            List<LocalizationValidationIssue> issues)
        {
            var allKeys = tables.Values
                .SelectMany(table => table.Keys)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(key => key, StringComparer.Ordinal)
                .ToArray();

            foreach (var tablePair in tables)
            {
                foreach (var key in allKeys)
                {
                    if (!tablePair.Value.ContainsKey(key))
                    {
                        issues.Add(new LocalizationValidationIssue(
                            LocalizationValidationIssueType.MissingKey,
                            tablePair.Key,
                            key,
                            "语言表缺少该键。"));
                    }
                }
            }
        }

        private static void ValidatePlaceholders(
            Dictionary<string, Dictionary<string, string>> tables,
            List<LocalizationValidationIssue> issues)
        {
            var keys = tables.Values.SelectMany(table => table.Keys).Distinct(StringComparer.Ordinal).ToArray();
            foreach (var key in keys)
            {
                var expected = default(string[]);
                var expectedLanguage = string.Empty;

                foreach (var tablePair in tables.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                {
                    if (!tablePair.Value.TryGetValue(key, out var text))
                    {
                        continue;
                    }

                    var placeholders = ExtractPlaceholders(text);
                    if (expected == null)
                    {
                        expected = placeholders;
                        expectedLanguage = tablePair.Key;
                        continue;
                    }

                    if (!placeholders.SequenceEqual(expected))
                    {
                        issues.Add(new LocalizationValidationIssue(
                            LocalizationValidationIssueType.PlaceholderMismatch,
                            tablePair.Key,
                            key,
                            $"占位符集合与 {expectedLanguage} 不一致。"));
                    }
                }
            }
        }

        private static string[] ExtractPlaceholders(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return Array.Empty<string>();
            }

            return PlaceholderRegex.Matches(text)
                .Cast<Match>()
                .Select(match => match.Groups[1].Value)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(value => value, StringComparer.Ordinal)
                .ToArray();
        }
    }
}
