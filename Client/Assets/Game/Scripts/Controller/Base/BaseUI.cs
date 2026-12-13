using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>界面组件基类，负责在销毁时通知界面控制器清理状态。</summary>
    public class BaseUI : MonoBehaviour
    {
        public readonly EasyEvent OnTriggerDestroyEvent = new EasyEvent();

        private void OnDestroy()
        {
            OnTriggerDestroyEvent.Trigger();
        }
    }
}
