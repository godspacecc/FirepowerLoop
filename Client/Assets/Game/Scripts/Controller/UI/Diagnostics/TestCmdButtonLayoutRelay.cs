using System;
using UnityEngine;

namespace Game
{
    /// <summary>测试入口布局通知，负责在按钮尺寸变化时通知控制器重新排布。</summary>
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
