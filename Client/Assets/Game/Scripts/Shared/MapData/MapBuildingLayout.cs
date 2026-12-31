using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace FirepowerLoop.MapData
{
    /// <summary>固定建筑在地图平面上的摆放数据，资源使用编辑器与客户端共用的预制体 GUID。</summary>
    public sealed class MapBuildingPlacement
    {
        [JsonProperty(Required = Required.Always)]
        public string PrefabGuid { get; set; }

        [JsonProperty(Required = Required.Always)]
        public float X { get; set; }

        [JsonProperty(Required = Required.Always)]
        public float Z { get; set; }

        [JsonProperty(Required = Required.Always)]
        public float Rotation { get; set; }

        /// <summary>可摧毁性随摆放保存，当局受击或摧毁状态不写入布局。</summary>
        public bool IsDestructible { get; set; }

        /// <summary>是否占用玩家和敌人的通行区域。</summary>
        public bool BlocksMovement { get; set; } = true;

        /// <summary>开局耐久，零值用于读取旧版没有显式耐久的布局。</summary>
        public int InitialDurability { get; set; }

        /// <summary>检查导入坐标和朝向，防止无效浮点值进入地图。</summary>
        public bool IsValid(Rect bounds) =>
            PrefabGuid != null && PrefabGuid.Length == 32 && Guid.TryParseExact(PrefabGuid, "N", out _) &&
            InitialDurability >= 0 && (IsDestructible || InitialDurability == 0) &&
            X >= bounds.xMin && X <= bounds.xMax && Z >= bounds.yMin && Z <= bounds.yMax &&
            !float.IsNaN(Rotation) && !float.IsInfinity(Rotation);
    }

    /// <summary>客户端保存、地图编辑器导入的固定建筑层快照。</summary>
    public sealed class MapBuildingLayout
    {
        public const int LegacyVersion = 1;
        public const int CurrentVersion = 3;

        [JsonProperty(Required = Required.Always)]
        public int Version { get; set; } = CurrentVersion;

        [JsonProperty(Required = Required.Always)]
        public string MapId { get; set; }

        /// <summary>编辑开始时正式地图的建筑层版本，用于拒绝覆盖后续制作成果。</summary>
        [JsonProperty(Required = Required.Always)]
        public string SourceRevision { get; set; }

        [JsonProperty(Required = Required.Always)]
        public List<MapBuildingPlacement> Buildings { get; set; } = new();

        /// <summary>确认布局对应当前地图和导出版本，并检查整层数据。</summary>
        public bool TryValidate(string mapId, string sourceRevision, Rect bounds, out string error)
        {
            if (Version != CurrentVersion || !IsValidMapId(MapId) ||
                !string.Equals(MapId, mapId, StringComparison.Ordinal) || Buildings == null)
            {
                error = "固定建筑布局格式无效或地图 ID 不匹配。";
                return false;
            }

            if (string.IsNullOrEmpty(sourceRevision) ||
                !string.Equals(SourceRevision, sourceRevision, StringComparison.Ordinal))
            {
                error = "固定建筑布局对应的正式地图版本已变更。";
                return false;
            }

            for (int index = 0; index < Buildings.Count; index++)
            {
                if (Buildings[index]?.IsValid(bounds) == true)
                    continue;

                error = $"第 {index + 1} 个固定建筑的资源、位置或朝向无效。";
                return false;
            }

            error = null;
            return true;
        }

        /// <summary>地图 ID 用于文件名，只接受地图编辑器允许的字符。</summary>
        public static bool IsValidMapId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 64)
                return false;

            bool hasLetterOrDigit = false;
            foreach (char character in id)
            {
                if (character >= 'a' && character <= 'z' || character >= '0' && character <= '9')
                    hasLetterOrDigit = true;
                else if (character != '_' && character != '-')
                    return false;
            }

            return hasLetterOrDigit;
        }
    }
}
