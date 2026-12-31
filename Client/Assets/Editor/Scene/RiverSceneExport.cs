using System;
using System.Collections.Generic;
using System.Linq;
using MapContext = Game.MapContext;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FirepowerLoop.MapAuthoring
{
    /// <summary>用同一份河流网格生成静态水面、浅色岸边和移动阻挡。</summary>
    internal static class RiverSceneExport
    {
        internal static void Generate(MapEditorData map, Transform parent)
        {
            if (map.RiverCells.Count == 0)
                return;

            var water = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/Graybox/MapRiverWater.mat");
            var bank = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/Graybox/MapRiverBank.mat");
            if (water == null || water.shader == null || bank == null || bank.shader == null)
                throw new InvalidOperationException("缺少河流水面或河岸材质。");

            var river = new GameObject(MapContext.MovementOnlyRootName, typeof(MeshFilter), typeof(MeshRenderer));
            river.transform.SetParent(parent, false);
            var vertices = new List<Vector3>();
            var surface = new List<int>();
            var banks = new List<int>();

            foreach (RectInt region in MergeCells(map.RiverCells))
            {
                Rect rect = Clip(region, map.Bounds);
                AddQuad(rect, .02f, vertices, surface);
                var collider = river.AddComponent<BoxCollider>();
                collider.center = new Vector3(rect.center.x, .5f, rect.center.y);
                collider.size = new Vector3(rect.width, 1f, rect.height);
            }

            // 只给水陆接壤的格边铺岸边，连续水域内部不会出现格线。
            foreach (Vector2Int cell in map.RiverCells.OrderBy(cell => cell.y).ThenBy(cell => cell.x))
            {
                const float edge = .15f;
                Rect rect = Clip(new RectInt(cell.x, cell.y, 1, 1), map.Bounds);
                if (!map.RiverCells.Contains(cell + Vector2Int.left))
                    AddQuad(new Rect(rect.xMin, rect.yMin, edge, rect.height), .024f, vertices, banks);
                if (!map.RiverCells.Contains(cell + Vector2Int.right))
                    AddQuad(new Rect(rect.xMax - edge, rect.yMin, edge, rect.height), .024f, vertices, banks);
                float horizontalStart = rect.xMin + (!map.RiverCells.Contains(cell + Vector2Int.left) ? edge : 0f);
                float horizontalEnd = rect.xMax - (!map.RiverCells.Contains(cell + Vector2Int.right) ? edge : 0f);
                if (!map.RiverCells.Contains(cell + Vector2Int.down))
                    AddQuad(new Rect(horizontalStart, rect.yMin, horizontalEnd - horizontalStart, edge), .024f, vertices, banks);
                if (!map.RiverCells.Contains(cell + Vector2Int.up))
                    AddQuad(new Rect(horizontalStart, rect.yMax - edge, horizontalEnd - horizontalStart, edge), .024f, vertices, banks);
            }

            var mesh = new Mesh { name = "MapRiver", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(surface, 0);
            mesh.SetTriangles(banks, 1);
            mesh.RecalculateNormals();
            river.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = river.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { water, bank };
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>将实心的连续格子合并成矩形，保留弯道、缺口和岛屿。</summary>
        private static IEnumerable<RectInt> MergeCells(HashSet<Vector2Int> cells)
        {
            var remaining = new HashSet<Vector2Int>(cells);
            foreach (Vector2Int cell in cells.OrderBy(cell => cell.y).ThenBy(cell => cell.x))
            {
                if (!remaining.Contains(cell))
                    continue;
                int width = 1;
                while (remaining.Contains(cell + new Vector2Int(width, 0)))
                    width++;
                int height = 1;
                while (ContainsRow(remaining, cell.x, cell.y + height, width))
                    height++;
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                        remaining.Remove(cell + new Vector2Int(x, y));
                yield return new RectInt(cell.x, cell.y, width, height);
            }
        }

        private static bool ContainsRow(HashSet<Vector2Int> cells, int x, int y, int width)
        {
            for (int offset = 0; offset < width; offset++)
                if (!cells.Contains(new Vector2Int(x + offset, y)))
                    return false;
            return true;
        }

        private static Rect Clip(RectInt cells, Rect bounds) => Rect.MinMaxRect(
            Mathf.Max(cells.xMin, bounds.xMin), Mathf.Max(cells.yMin, bounds.yMin),
            Mathf.Min(cells.xMax, bounds.xMax), Mathf.Min(cells.yMax, bounds.yMax));

        private static void AddQuad(Rect rect, float height, List<Vector3> vertices, List<int> triangles)
        {
            int first = vertices.Count;
            vertices.Add(new Vector3(rect.xMin, height, rect.yMin));
            vertices.Add(new Vector3(rect.xMin, height, rect.yMax));
            vertices.Add(new Vector3(rect.xMax, height, rect.yMax));
            vertices.Add(new Vector3(rect.xMax, height, rect.yMin));
            triangles.Add(first);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
            triangles.Add(first);
            triangles.Add(first + 2);
            triangles.Add(first + 3);
        }
    }
}
