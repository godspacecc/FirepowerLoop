using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>界面组件基类，负责在销毁时通知界面控制器清理状态。</summary>
    public class BaseUI : MonoBehaviour
    {
        /// <summary>界面对象即将销毁时触发的通知。</summary>
        public readonly EasyEvent OnTriggerDestroyEvent = new EasyEvent();

        /// <summary>销毁界面对象时通知相关控制器。</summary>
        private void OnDestroy()
        {
            OnTriggerDestroyEvent.Trigger();
        }
    }
}
