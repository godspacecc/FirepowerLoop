using System.Collections.Generic;

namespace Game
{
    /// <summary>各界面共用的热键操作编号。</summary>
    public static class HotKeyActionIds
    {
        public const string TogglePause = "game.pause.toggle";
        public const string Reload = "game.reload";
        public const string ToggleRuntimeLog = "runtime-log.toggle";
    }

    /// <summary>设置文件首次创建或修复无效绑定时使用的默认按键。</summary>
    public static class HotKeyDefaults
    {
        public const string Escape = "<Keyboard>/escape";
        public const string F1 = "<Keyboard>/f1";
        public static List<HotKeyBinding> Create() => new List<HotKeyBinding>
        {
            new HotKeyBinding
            {
                ActionId = HotKeyActionIds.TogglePause,
                Context = HotKeyContext.Gameplay,
                BindingPath = Escape
            },
            new HotKeyBinding
            {
                ActionId = HotKeyActionIds.Reload,
                Context = HotKeyContext.Gameplay,
                BindingPath = "<Keyboard>/r"
            },
            new HotKeyBinding
            {
                ActionId = HotKeyActionIds.ToggleRuntimeLog,
                Context = HotKeyContext.Global,
                BindingPath = F1
            }
        };
    }
}
