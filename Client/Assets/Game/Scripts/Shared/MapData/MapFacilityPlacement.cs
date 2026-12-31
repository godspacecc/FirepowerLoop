using UnityEngine;

namespace FirepowerLoop.MapData
{
    /// <summary>编辑器与对局共用的预设设施摆放数据。</summary>
    public readonly struct MapFacilityPlacement
    {
        public const string BarricadeId = "barricade";
        public static readonly Vector2 BarricadeHalfExtents = new Vector2(.8f, .325f);

        /// <summary>设施配置编号、世界 XZ 坐标与顺时针转过的四分之一圈数。</summary>
        public readonly string FacilityId;
        public readonly Vector2 Position;
        public readonly byte QuarterTurns;

        public MapFacilityPlacement(string facilityId, Vector2 position, byte quarterTurns)
        {
            FacilityId = facilityId;
            Position = position;
            QuarterTurns = quarterTurns;
        }

        /// <summary>按朝向换算路障在地图平面上的占地。</summary>
        public Rect Footprint
        {
            get
            {
                var half = (QuarterTurns & 1) == 0 ? BarricadeHalfExtents
                    : new Vector2(BarricadeHalfExtents.y, BarricadeHalfExtents.x);
                return new Rect(Position - half, half * 2f);
            }
        }
    }
}
