using QFramework;
using UnityEngine;

namespace Game
{
    public interface ICursorLockPort : IUtility
    {
        void SetLocked(bool locked);
    }

    /// <summary>鼠标锁定接口，负责读取和设置 Unity 鼠标锁定状态。</summary>
    public sealed class UnityCursorLockPort : ICursorLockPort
    {
        public void SetLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
