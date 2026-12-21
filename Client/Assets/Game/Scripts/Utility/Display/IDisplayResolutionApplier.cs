using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// 定义应用屏幕分辨率设置的入口；Unity 实现修改屏幕，其他实现可记录调用结果。
    /// </summary>
    public interface IDisplayResolutionApplier : IUtility
    {
        void Apply(DisplayResolutionPreset preset, FullScreenMode windowMode);
    }
}
