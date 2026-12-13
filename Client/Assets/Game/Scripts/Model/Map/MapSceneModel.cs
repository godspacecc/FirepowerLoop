using QFramework;

namespace Game
{
    /// <summary>
    /// 描述地图运行时加载状态，区分空闲、加载中、已加载和失败，用于进度 UI 与流程判断。
    /// </summary>
    public enum MapLoadStatus
    {
        /// <summary>没有正在执行的地图加载或卸载操作。</summary>
        Idle,
        /// <summary>正在加载地图。</summary>
        Loading,
        /// <summary>地图已加载并可供游戏使用。</summary>
        Loaded,
        /// <summary>正在卸载地图。</summary>
        Unloading,
        /// <summary>最近一次地图加载或卸载失败。</summary>
        Failed
    }

    /// <summary>地图场景模型，负责保存当前地图、加载进度和错误信息。</summary>
    public sealed class MapSceneModel : AbstractModel
    {
        public BindableProperty<MapLoadStatus> Status { get; } = new BindableProperty<MapLoadStatus>(MapLoadStatus.Idle);
        public string CurrentMapId { get; private set; }
        public IMapContentHandle CurrentHandle { get; private set; }
        public MapPreparationMode CurrentMode { get; private set; } = MapPreparationMode.ArcadePlayerOnly;

        protected override void OnInit()
        {
        }

        public void SetLoaded(string mapId, IMapContentHandle handle, MapPreparationMode mode = MapPreparationMode.ArcadePlayerOnly)
        {
            CurrentMapId = mapId;
            CurrentHandle = handle;
            CurrentMode = mode;
            Status.Value = MapLoadStatus.Loaded;
        }

        public void Clear(MapLoadStatus status = MapLoadStatus.Idle)
        {
            CurrentMapId = null;
            CurrentHandle = null;
            CurrentMode = MapPreparationMode.ArcadePlayerOnly;
            Status.Value = status;
        }

        public void SetStatus(MapLoadStatus status)
        {
            Status.Value = status;
        }
    }
}
