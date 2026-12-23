using QFramework;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Game
{
    /// <summary>保存当前对局后退出游戏。</summary>
    public sealed class QuitGameCommand : AbstractCommand
    {
        private static System.Action quitHandlerForTests;
        /// <summary>菜单退出与关闭窗口都先保存当前幸存者结果。</summary>
        public static bool TryPrepareQuit(IArchitecture architecture)
        {
            return architecture?.GetSystem<SurvivorSystem>()?.Snapshot.Active != true ||
                   architecture.GetSystem<SurvivorSystem>().TryFinish(out _, false);
        }

        public static void SetQuitHandlerForTests(System.Action handler)
        {
            quitHandlerForTests = handler;
        }

        /// <summary>完成退出前的对局保存，并关闭编辑器运行或游戏进程。</summary>
        protected override void OnExecute()
        {
            if (!TryPrepareQuit(((IBelongToArchitecture)this).GetArchitecture())) return;
            if (quitHandlerForTests != null)
            {
                quitHandlerForTests.Invoke();
                return;
            }

#if UNITY_EDITOR
            EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
