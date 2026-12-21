using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using QFramework;

namespace Game
{
    /// <summary>
    /// 表示已经加载的地图内容，提供地图编号、场景信息和当前是否有效。
    /// </summary>
    public interface IMapContentHandle
    {
        string MapId { get; }
        MapContext Context { get; }
        bool IsValid { get; }
    }

    /// <summary>
    /// 负责异步加载和卸载地图内容，并在加载时报告进度。
    /// </summary>
    public interface IMapContentLoader : IUtility
    {
        UniTask<MapContentLoadResult> LoadAsync(string mapId, string address, Action<float> onProgress, CancellationToken cancellationToken = default);
        UniTask<MapContentUnloadResult> UnloadAsync(IMapContentHandle handle, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// 地图加载结果，包含是否成功、失败原因，以及成功后用于卸载地图的对象。
    /// </summary>
    public sealed class MapContentLoadResult
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public IMapContentHandle Handle { get; set; }

        public static MapContentLoadResult Ok(IMapContentHandle handle)
        {
            return new MapContentLoadResult { Success = true, Handle = handle };
        }

        public static MapContentLoadResult Fail(string error)
        {
            return new MapContentLoadResult { Success = false, Error = error };
        }
    }

    /// <summary>
    /// 地图卸载结果，说明是否成功以及失败原因。
    /// </summary>
    public sealed class MapContentUnloadResult
    {
        public bool Success { get; set; }
        public string Error { get; set; }

        public static MapContentUnloadResult Ok()
        {
            return new MapContentUnloadResult { Success = true };
        }

        public static MapContentUnloadResult Fail(string error)
        {
            return new MapContentUnloadResult { Success = false, Error = error };
        }
    }
}
