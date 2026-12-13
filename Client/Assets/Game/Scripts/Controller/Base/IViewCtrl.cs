using System;
using QFramework;

namespace Game
{
    /// <summary>
    /// 表现控制器需要实现的基础接口，包含显示、释放和状态查询。
    /// </summary>
    public interface IViewCtrl : IController, IDisposable
    {
        int ViewCtrlId { get; }
        bool IsDisposed { get; }
        bool IsReleased { get; }
        void SetVisible(bool visible);
        void Release();
    }
}
