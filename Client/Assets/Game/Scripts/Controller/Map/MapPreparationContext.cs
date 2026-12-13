using System;
using System.Collections.Generic;

namespace Game
{
    /// <summary>说明地图加载时要准备哪种玩法的角色和资源。</summary>
    public enum MapPreparationMode
    {
        /// <summary>准备街机闯关所需的玩家、敌人和地图资源。</summary>
        ArcadePlayerOnly,
        /// <summary>只准备幸存者所需资源，不能作为完整闯关现场复用。</summary>
        Survivor
    }

    /// <summary>隐藏街机候选地图及其出生点契约，不承载存档或业务权威状态。</summary>
    public sealed class MapPreparationContext
    {
        private MapPreparationContext(string mapId, long mapInstanceId, MapContext scene, IReadOnlyList<MapSpawnDefinition> spawns)
        {
            if (string.IsNullOrWhiteSpace(mapId))
                throw new ArgumentException("MapId 不能为空", nameof(mapId));
            if (mapInstanceId <= 0)
                throw new ArgumentOutOfRangeException(nameof(mapInstanceId));
            MapId = mapId;
            MapInstanceId = mapInstanceId;
            Scene = scene ?? throw new ArgumentNullException(nameof(scene));
            Spawns = spawns ?? throw new ArgumentNullException(nameof(spawns));
        }

        /// <summary>为正式街机地图创建资源事务上下文。</summary>
        public static MapPreparationContext CreateArcade(string mapId, long mapInstanceId, MapContext scene, IReadOnlyList<MapSpawnDefinition> spawns) => new MapPreparationContext(mapId, mapInstanceId, scene, spawns);
        public string MapId { get; }
        public long MapInstanceId { get; }
        public MapContext Scene { get; }
        public IReadOnlyList<MapSpawnDefinition> Spawns { get; }
        public MapPreparationMode Mode { get; private set; } = MapPreparationMode.ArcadePlayerOnly;
        /// <summary>幸存者沿用同一隐藏地图事务，仅缩小资源集合。</summary>
        public static MapPreparationContext CreateSurvivor(string mapId, long mapInstanceId, MapContext scene, IReadOnlyList<MapSpawnDefinition> spawns)
            => new MapPreparationContext(mapId, mapInstanceId, scene, spawns) { Mode = MapPreparationMode.Survivor };
    }
}
