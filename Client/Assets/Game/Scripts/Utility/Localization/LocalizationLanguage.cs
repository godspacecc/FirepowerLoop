namespace Game
{
    /// <summary>
    /// 记录一种语言的编号和界面显示名称；编号用于保存设置和查找翻译。
    /// </summary>
    public sealed class LocalizationLanguage
    {
        public LocalizationLanguage(string code, string label)
        {
            Code = code;
            Label = label;
        }

        public string Code { get; }
        public string Label { get; }
        public string LocalizedLabel
        {
            get
            {
                var key = $"language.{Code}.name";
                var translated = Loc.T(key);
                return string.Equals(translated, key, System.StringComparison.Ordinal)
                    ? Label
                    : translated;
            }
        }
    }
}
