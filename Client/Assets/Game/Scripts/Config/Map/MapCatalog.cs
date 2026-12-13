using System.Collections.Generic;

namespace Game
{
    /// <summary>游戏当前支持的地图类别。</summary>
    public enum MapKind
    {
        /// <summary>普通街机闯关地图。</summary>
        Arcade
    }

    /// <summary>地图描述；场景地址由运行时配置提供。</summary>
    public sealed class MapDefinition
    {
        public MapDefinition(string mapId, MapKind kind = MapKind.Arcade, string displayNameKey = null)
        {
            MapId = mapId;
            Kind = kind;
            DisplayNameKey = displayNameKey;
        }

        public string MapId { get; }
        public MapKind Kind { get; }
        public string DisplayNameKey { get; }
    }

    /// <summary>正式地图目录，登记当前支持的稳定地图 ID。</summary>
    public static class MapCatalog
    {
        private static readonly Dictionary<string, MapDefinition> Definitions = new Dictionary<string, MapDefinition>
        {
            [MapIds.Arcade] = new MapDefinition(MapIds.Arcade, MapKind.Arcade, "map.arcade.name")
        };
        public static bool TryGet(string mapId, out MapDefinition definition) => Definitions.TryGetValue(mapId, out definition);
    }
}
