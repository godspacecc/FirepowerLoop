namespace Game
{
    /// <summary>
    /// 获取本地化文案的快捷入口；翻译表由 LocalizationUtility 读取和管理。
    /// </summary>
    public static class Loc
    {
        public static string T(string key, params object[] args)
        {
            var model = Game.Interface.GetModel<LocalizationModel>();
            var utility = Game.Interface.GetUtility<LocalizationUtility>();
            return utility.Translate(model.CurrentLanguageCode.Value, key, args);
        }
    }
}
