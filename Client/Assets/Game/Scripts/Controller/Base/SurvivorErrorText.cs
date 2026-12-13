namespace Game
{
    /// <summary>幸存者错误文案，负责把错误类别转换为玩家可读的提示。</summary>
    public static class SurvivorErrorText
    {
        /// <summary>按错误类别选择现有生成文案，场景详情只作文本回退而不参与分类。</summary>
        public static string Format(SurvivorErrorCode errorCode, string errorDetail = null)
        {
            switch (errorCode)
            {
                case SurvivorErrorCode.None:
                    return string.Empty;
                case SurvivorErrorCode.WalletInsufficient:
                    return Texts.CharacterInsufficient;
                case SurvivorErrorCode.WalletReadFailed:
                    return Texts.CharacterReadFailed;
                case SurvivorErrorCode.CharacterNotOwned:
                    return Texts.CharacterNotOwned;
                case SurvivorErrorCode.WalletInvalidProduct:
                case SurvivorErrorCode.WalletRunInactive:
                case SurvivorErrorCode.WalletTransactionFailed:
                case SurvivorErrorCode.CharacterUnknown:
                case SurvivorErrorCode.CharacterConfigFailed:
                case SurvivorErrorCode.CharacterIconConfigFailed:
                case SurvivorErrorCode.CharacterRunActive:
                case SurvivorErrorCode.CharacterAppearanceFailed:
                    return Texts.CharacterError;
                default:
                    return string.IsNullOrEmpty(errorDetail) ? Texts.SurvivorErrorOpen : errorDetail;
            }
        }
    }
}
