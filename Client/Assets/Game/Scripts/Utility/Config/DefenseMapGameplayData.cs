using System;
using System.IO;
using UnityEngine;

namespace Game
{
    /// <summary>读取地图工具导出的玩法层，坐标均使用场景 XZ 平面。</summary>
    internal sealed class DefenseMapGameplayData
    {
        internal Vector2 HalfSize { get; private set; }
        internal Vector2[] SafetyCells { get; private set; }
        internal Vector2[] EnemyPoints { get; private set; }

        internal static DefenseMapGameplayData Read(byte[] bytes)
        {
            using var reader = new BinaryReader(new MemoryStream(bytes));
            if (reader.ReadInt32() != 0x594C504D || reader.ReadInt32() != 1)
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
            if (pointCount < 0 || (long)pointCount * 8 != reader.BaseStream.Length - reader.BaseStream.Position)
                throw new InvalidDataException("据点地图敌人刷新点数据不完整");
            var points = new Vector2[pointCount];
            for (int i = 0; i < points.Length; i++)
            {
                var point = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                if (!(Mathf.Abs(point.x) <= halfSize.x && Mathf.Abs(point.y) <= halfSize.y))
                    throw new InvalidDataException("据点地图敌人刷新点超出边界");
                points[i] = point;
            }
            return new DefenseMapGameplayData { HalfSize = halfSize, SafetyCells = cells.ToArray(), EnemyPoints = points };
        }
    }
}
