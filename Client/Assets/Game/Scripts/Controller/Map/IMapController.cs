using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game
{
    /// <summary>地图系统对表现控制器使用的生命周期接口。</summary>
    internal interface IMapController
    {
        /// <summary>准备候选地图的表现，保留当前地图的表现。</summary>
        UniTask<MapControllerResult> PrepareMapAsync(MapPreparationContext context, CancellationToken cancellationToken);

        /// <summary>将已准备的候选表现切换为当前表现。</summary>
        MapControllerResult CommitPreparedMap();

        /// <summary>取消未提交的候选表现。</summary>
        void RollbackPreparedMap();

        /// <summary>显隐当前地图的表现。</summary>
        void SetCurrentMapActive(bool active);

        /// <summary>释放当前地图的表现。</summary>
        void ReleaseCurrentMap();

        /// <summary>关闭控制器并释放其持有的资源。</summary>
        void ReleaseAll();
    }
}
