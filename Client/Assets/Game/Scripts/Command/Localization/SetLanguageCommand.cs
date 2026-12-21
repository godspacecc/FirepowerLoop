using QFramework;
namespace Game
{
    /// <summary>通知当前界面语言已经切换。</summary>
    public readonly struct LanguageChangedEvent
    {
        /// <summary>创建语言切换通知。</summary>
        /// <param name="previousLanguageCode">切换前的语言代码。</param>
        /// <param name="currentLanguageCode">切换后的语言代码。</param>
        public LanguageChangedEvent(string previousLanguageCode, string currentLanguageCode)
        {
            PreviousLanguageCode = previousLanguageCode;
            CurrentLanguageCode = currentLanguageCode;
        }

        /// <summary>切换前的语言代码。</summary>
        public string PreviousLanguageCode { get; }
        /// <summary>切换后的语言代码。</summary>
        public string CurrentLanguageCode { get; }
    }

    public sealed class SetLanguageCommand : AbstractCommand
    {
        public string LanguageCode;

        protected override void OnExecute()
        {
            var model = this.GetModel<LocalizationModel>();
            var previousLanguageCode = model.CurrentLanguageCode.Value;
            model.SetLanguageCode(LanguageCode);
            var currentLanguageCode = model.CurrentLanguageCode.Value;
            this.SendEvent(new LanguageChangedEvent(previousLanguageCode, currentLanguageCode));
            this.GetSystem<SettingsSystem>().MarkDirty();
        }
    }
}
