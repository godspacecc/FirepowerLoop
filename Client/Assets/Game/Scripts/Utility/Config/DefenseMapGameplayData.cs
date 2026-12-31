using System;
using System.IO;
using FirepowerLoop.MapData;
using UnityEngine;

namespace Game
{
    /// <summary>读取地图工具导出的玩法层，坐标均使用场景 XZ 平面。</summary>
    internal sealed class DefenseMapGameplayData
    {
        internal Vector2 HalfSize { get; private set; }
        internal Vector2[] SafetyCells { get; private set; }
        internal Vector2[] EnemyPoints { get; private set; }
        internal MapFacilityPlacement[] Facilities { get; private set; }
        /// <summary>本局开场生成一次的驻守敌人点位。</summary>
        internal MapGuardSpawnPoint[] GuardPoints { get; private set; }

        internal static DefenseMapGameplayData Read(byte[] bytes)
        {
            using var reader = new BinaryReader(new MemoryStream(bytes));
            int magic = reader.ReadInt32();
            int version = reader.ReadInt32();
            if (magic != 0x594C504D || version < 1 || version > 3)
                throw new InvalidDataException("据点地图玩法文件格式或版本无效");

            int width = reader.ReadInt32();
            int height = reader.ReadInt32();
            if (width < 1 || width > 1024 || height < 1 || height > 1024)
                throw new InvalidDataException("据点地图尺寸无效");

            var halfSize = new Vector2(width * .5f, height * .5f);
            var min = Vector2Int.FloorToInt(-halfSize);
            var max = Vector2Int.CeilToInt(halfSize);
            int stride = max.x - min.x;
            int size = stride * (max.y - min.y);
            int maskLength = (size + 7) / 8;
            var mask = reader.ReadBytes(maskLength);
            if (mask.Length != maskLength)
                throw new InvalidDataException("据点地图安全区网格不完整");
            var cells = new System.Collections.Generic.List<Vector2>();
            for (int i = 0; i < size; i++)
                if ((mask[i / 8] & (1 << (i % 8))) != 0)
                    cells.Add(new Vector2(min.x + i % stride + .5f, min.y + i / stride + .5f));
            int pointCount = reader.ReadInt32();
            if (pointCount < 0 || (long)pointCount * 8 > reader.BaseStream.Length - reader.BaseStream.Position)
                throw new InvalidDataException("据点地图敌人刷新点数据不完整");
            var points = new Vector2[pointCount];
            for (int i = 0; i < points.Length; i++)
            {
                var point = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                if (!(Mathf.Abs(point.x) <= halfSize.x && Mathf.Abs(point.y) <= halfSize.y))
                    throw new InvalidDataException("据点地图敌人刷新点超出边界");
                points[i] = point;
            }
            var facilities = Array.Empty<MapFacilityPlacement>();
            if (version >= 2)
            {
                int count = reader.ReadInt32();
                if (count < 0 || count > (reader.BaseStream.Length - reader.BaseStream.Position) / 10)
                    throw new InvalidDataException("据点地图预设设施数据不完整");
                facilities = new MapFacilityPlacement[count];
                for (int i = 0; i < count; i++)
                {
                    string id = reader.ReadString();
                    var position = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                    byte quarterTurns = reader.ReadByte();
                    if (id != MapFacilityPlacement.BarricadeId || quarterTurns > 3 ||
                        !(Mathf.Abs(position.x) <= halfSize.x && Mathf.Abs(position.y) <= halfSize.y))
                        throw new InvalidDataException("据点地图预设设施类型、位置或朝向无效");
                    facilities[i] = new MapFacilityPlacement(id, position, quarterTurns);
                }
            }
            var guards = Array.Empty<MapGuardSpawnPoint>();
            if (version >= 3)
            {
                int count = reader.ReadInt32();
                if (count < 0 || (long)count * 9 > reader.BaseStream.Length - reader.BaseStream.Position)
                    throw new InvalidDataException("据点地图驻守刷怪点数据不完整");
                guards = new MapGuardSpawnPoint[count];
                for (int i = 0; i < count; i++)
                {
                    var point = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                    string enemyId = reader.ReadString();
                    if (!(Mathf.Abs(point.x) <= halfSize.x && Mathf.Abs(point.y) <= halfSize.y) ||
                        string.IsNullOrWhiteSpace(enemyId) || enemyId.Length > 128)
                        throw new InvalidDataException("据点地图驻守刷怪点或敌人编号无效");
                    guards[i] = new MapGuardSpawnPoint(point, enemyId);
                }
            }
            if (reader.BaseStream.Position != reader.BaseStream.Length)
                throw new InvalidDataException("据点地图玩法文件含有多余数据");
            return new DefenseMapGameplayData
            {
                HalfSize = halfSize, SafetyCells = cells.ToArray(), EnemyPoints = points, Facilities = facilities,
                GuardPoints = guards
            };
        }
    }
}
