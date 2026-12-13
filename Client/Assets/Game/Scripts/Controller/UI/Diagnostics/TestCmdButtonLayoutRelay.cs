using System;
using UnityEngine;

namespace Game
{
    /// <summary>在测试入口尺寸变化时通知控制器重新摆放按钮。</summary>
    public sealed class TestCmdButtonLayoutRelay : MonoBehaviour
    {
        /// <summary>测试入口尺寸变化时触发。</summary>
        public event Action DimensionsChanged;

        /// <summary>Unity 通知当前矩形或父级矩形尺寸发生变化时转发通知。</summary>
        private void OnRectTransformDimensionsChange()
        {
            DimensionsChanged?.Invoke();
        }
    }
}
