namespace Game
{
    /// <summary>
    /// 根据当前语言读取配置表中的对应文案，切换语言后后续调用会使用新语言。
    /// </summary>
    public static class ConfigLocalization
    {
        public static string GetItemName(global::Item item, string fallbackId = "")
        {
            if (item == null)
            {
                return string.IsNullOrWhiteSpace(fallbackId) ? string.Empty : fallbackId;
            }

            return Resolve(item.NameKey, item.Name, fallbackId);
        }

        public static string GetItemDesc(global::Item item)
        {
            if (item == null)
            {
                return string.Empty;
            }

            return Resolve(item.DescKey, item.Desc, string.Empty);
        }

        private static string Resolve(string key, string legacyText, string fallback)
        {
            if (!string.IsNullOrWhiteSpace(key))
            {
                var text = Loc.T(key);
                if (!string.IsNullOrWhiteSpace(text) && text != key)
                {
                    return text;
                }
            }

            if (!string.IsNullOrWhiteSpace(legacyText))
            {
                return legacyText;
            }

            return fallback ?? string.Empty;
        }
    }
}
