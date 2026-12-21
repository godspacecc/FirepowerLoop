using System;
using System.Collections.Generic;
using System.Linq;
using QFramework;

namespace Game
{
    /// <summary>
    /// 记录一个热键操作的编号、可用场景和执行方法；具体按键由玩家设置决定。
    /// </summary>
    public sealed class HotKeyAction
    {
        public string ActionId { get; set; }
        public HotKeyContext Context { get; set; }
        public int Priority { get; set; }
        public Func<bool> CanExecute { get; set; }
        public Action Execute { get; set; }
    }

    /// <summary>
    /// 保存可用的热键操作，拒绝重复编号，供热键系统创建和查找输入操作。
    /// </summary>
    public sealed class HotKeyActionRegistry : IUtility
    {
        private readonly List<HotKeyAction> actions = new List<HotKeyAction>();

        public IReadOnlyList<HotKeyAction> Actions => actions;

        public void Register(HotKeyAction action)
        {
            if (action == null || string.IsNullOrWhiteSpace(action.ActionId))
            {
                return;
            }

            actions.RemoveAll(item => item.ActionId == action.ActionId);
            actions.Add(action);
        }

        public void Clear()
        {
            actions.Clear();
        }

        public bool TryExecute(IEnumerable<string> actionIds)
        {
            var idSet = new HashSet<string>(actionIds ?? Array.Empty<string>());
            foreach (var action in actions
                         .Where(item => idSet.Contains(item.ActionId))
                         .OrderByDescending(item => item.Priority))
            {
                if (action.CanExecute != null && !action.CanExecute())
                {
                    continue;
                }

                action.Execute?.Invoke();
                return true;
            }

            return false;
        }
    }
}
