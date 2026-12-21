using System.Collections.Generic;

namespace Game
{
    /// <summary>游戏当前支持的地图类别。</summary>
    public enum MapKind
    {
        /// <summary>普通街机闯关地图。</summary>
        Arcade
    }

    /// <summary>保存地图编号和显示信息；实际场景地址由运行时配置提供。</summary>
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

    /// <summary>登记游戏中可进入的地图编号。</summary>
    public static class MapCatalog
    {
        private static readonly Dictionary<string, MapDefinition> Definitions = new Dictionary<string, MapDefinition>
        {
            [MapIds.Arcade] = new MapDefinition(MapIds.Arcade, MapKind.Arcade, "map.arcade.name")
        };
        public static bool TryGet(string mapId, out MapDefinition definition) => Definitions.TryGetValue(mapId, out definition);
    }
}
