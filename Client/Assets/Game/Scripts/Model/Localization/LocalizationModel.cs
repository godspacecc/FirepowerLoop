using QFramework;

namespace Game
{
    /// <summary>语言设置模型，负责保存当前语言代码。</summary>
    public sealed class LocalizationModel : AbstractModel
    {
        private const string FallbackDefaultLanguageCode = "zh-CN";

        public BindableProperty<string> CurrentLanguageCode { get; } =
            new BindableProperty<string>(FallbackDefaultLanguageCode);

        protected override void OnInit()
        {
        }

        public LocalizationLanguage GetCurrentLanguage()
        {
            return this.GetUtility<LocalizationUtility>().FindOrDefault(CurrentLanguageCode.Value);
        }

        public void SetLanguageCode(string languageCode)
        {
            CurrentLanguageCode.Value = this.GetUtility<LocalizationUtility>().FindOrDefault(languageCode).Code;
        }
    }
}
