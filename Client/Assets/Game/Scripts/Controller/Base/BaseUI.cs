using QFramework;
using UnityEngine;

namespace Game
{
    public class BaseUI : MonoBehaviour
    {
        public readonly EasyEvent OnTriggerDestroyEvent = new EasyEvent();

        private void OnDestroy()
        {
            OnTriggerDestroyEvent.Trigger();
        }
    }
}
