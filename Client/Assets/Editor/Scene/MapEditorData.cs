using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FirepowerLoop.MapData;
using MapContext = Game.MapContext;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FirepowerLoop.MapAuthoring
{
    /// <summary>供地图编辑器重开地图的源数据，区域网格以一米为单位。</summary>
    internal sealed class MapEditorData
    {
        internal const string SourceDirectory = "Assets/Editor/Scene/MapSources";
        internal const string SceneDirectory = "Assets/Game/Scenes/Maps";
        internal const string PlayDirectory = "Assets/Game/Config/Maps";
        internal const int MaxSize = 1024;
        private const int LegacyVersion = 1;
        private const int GuardVersion = 3;
        private const int TerrainSourceVersion = 4;
        private const int SourceMagic = 0x4352534D;
        private const int PlayMagic = 0x594C504D;

        internal string Id;
        internal int Width;
        internal int Height;
        internal readonly HashSet<Vector2Int> SafeCells = new HashSet<Vector2Int>();
        /// <summary>涂画的河流格子，保存时导出为静态水面和碰撞。</summary>
        internal readonly HashSet<Vector2Int> RiverCells = new HashSet<Vector2Int>();
        internal readonly List<Building> Buildings = new List<Building>();
        internal readonly List<Vector2> EnemyPoints = new List<Vector2>();
        /// <summary>开局生成的驻守敌人及其位置。</summary>
        internal readonly List<MapGuardSpawnPoint> GuardPoints = new List<MapGuardSpawnPoint>();

        /// <summary>建筑采用 Unity 资产 GUID，重命名预制体不会破坏引用。</summary>
        internal struct Building
        {
            internal string Guid;
            internal Vector2 Position;
            internal float Rotation;
        }

        internal Rect Bounds => GetBounds(Width, Height);
        internal RectInt Grid => GetGridBounds(Bounds);
        internal string SourcePath => $"{SourceDirectory}/{Id}.bytes";
        internal string ScenePath => $"{SceneDirectory}/{Id}.unity";
        internal string PlayPath => $"{PlayDirectory}/{Id}.bytes";

        internal static Rect GetBounds(int width, int height) =>
            new Rect(-width * .5f, -height * .5f, width, height);

        /// <summary>网格锚定在世界坐标，奇数米边长的最外圈格子只覆盖地图内的部分。</summary>
        internal static RectInt GetGridBounds(Rect bounds) => new RectInt(
            Mathf.FloorToInt(bounds.xMin), Mathf.FloorToInt(bounds.yMin),
            Mathf.CeilToInt(bounds.xMax) - Mathf.FloorToInt(bounds.xMin),
            Mathf.CeilToInt(bounds.yMax) - Mathf.FloorToInt(bounds.yMin));

        internal static bool IsValidId(string id) => !string.IsNullOrEmpty(id) && id.Length <= 64 &&
            id.All(c => c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '_' || c == '-') &&
            id.Any(c => char.IsLetterOrDigit(c));

        /// <summary>读取保存的源数据，校验版本与尺寸后再交给编辑窗口。</summary>
        internal static MapEditorData Read(string path)
        {
            using var reader = new BinaryReader(File.OpenRead(path));
            int magic = reader.ReadInt32();
            int version = reader.ReadInt32();
            if (magic != SourceMagic || (version != LegacyVersion && version != GuardVersion && version != TerrainSourceVersion))
                throw new InvalidDataException("地图源文件格式或版本不受支持。");

            var map = new MapEditorData
            {
                Id = Path.GetFileNameWithoutExtension(path),
                Width = reader.ReadInt32(),
                Height = reader.ReadInt32()
            };
            if (!IsValidId(map.Id) || map.Width < 1 || map.Width > MaxSize ||
                map.Height < 1 || map.Height > MaxSize)
                throw new InvalidDataException("地图 ID 或尺寸无效。");

            RectInt grid = map.Grid;
            int cellCount = grid.width * grid.height;
            byte[] mask = reader.ReadBytes((cellCount + 7) / 8);
            if (mask.Length != (cellCount + 7) / 8)
                throw new InvalidDataException("安全区网格不完整。");
            for (int i = 0; i < cellCount; i++)
            {
                if ((mask[i / 8] & (1 << (i % 8))) != 0)
                    map.SafeCells.Add(new Vector2Int(grid.xMin + i % grid.width,
                        grid.yMin + i / grid.width));
            }

            int pointCount = ReadCount(reader);
            for (int i = 0; i < pointCount; i++)
                map.EnemyPoints.Add(ReadPosition(reader));
            int buildingCount = ReadCount(reader);
            for (int i = 0; i < buildingCount; i++)
            {
                map.Buildings.Add(new Building
                {
                    Guid = reader.ReadString(),
                    Position = ReadPosition(reader),
                    Rotation = reader.ReadSingle()
                });
            }
            if (version >= GuardVersion)
            {
                if (reader.ReadInt32() != 0)
                    throw new InvalidDataException("当前地图源文件包含需要更新编辑器才能读取的预设设施。");
                int guardCount = ReadCount(reader);
                for (int i = 0; i < guardCount; i++)
                {
                    var point = new MapGuardSpawnPoint(ReadPosition(reader), reader.ReadString());
                    ValidateGuardPoint(map.Bounds, point);
                    map.GuardPoints.Add(point);
                }
            }
            if (version >= TerrainSourceVersion)
            {
                int riverCount = ReadCount(reader);
                if (riverCount > cellCount)
                    throw new InvalidDataException("河流网格数量无效。");
                for (int i = 0; i < riverCount; i++)
                {
                    var cell = new Vector2Int(reader.ReadInt32(), reader.ReadInt32());
                    if (!grid.Contains(cell) || !map.RiverCells.Add(cell))
                        throw new InvalidDataException("河流网格越界或重复。");
                }
            }
            if (version >= GuardVersion && reader.BaseStream.Position != reader.BaseStream.Length)
                throw new InvalidDataException("地图源文件含有多余数据。");
            return map;
        }

        /// <summary>源文件保留建筑信息，玩法文件只保存运行时查询需要的数据。</summary>
        internal byte[] Encode(bool source)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(source ? SourceMagic : PlayMagic);
            int version = GuardPoints.Count > 0 ? GuardVersion : LegacyVersion;
            if (source && RiverCells.Count > 0)
                version = TerrainSourceVersion;
            writer.Write(version);
            writer.Write(Width);
            writer.Write(Height);
            RectInt grid = Grid;
            var mask = new byte[(grid.width * grid.height + 7) / 8];
            foreach (Vector2Int cell in SafeCells)
            {
                if (!grid.Contains(cell))
                    throw new InvalidDataException("安全区超出地图边界。");
                int index = (cell.y - grid.yMin) * grid.width + cell.x - grid.xMin;
                mask[index / 8] |= (byte)(1 << (index % 8));
            }
            writer.Write(mask);
            writer.Write(EnemyPoints.Count);
            foreach (Vector2 point in EnemyPoints)
                WritePosition(writer, point);
            if (source)
            {
                writer.Write(Buildings.Count);
                foreach (Building building in Buildings)
                {
                    writer.Write(building.Guid);
                    WritePosition(writer, building.Position);
                    writer.Write(building.Rotation);
                }
            }
            if (version >= GuardVersion)
            {
                // 第三版预留设施段，随后写入驻守点。
                writer.Write(0);
                writer.Write(GuardPoints.Count);
                foreach (MapGuardSpawnPoint guard in GuardPoints)
                {
                    ValidateGuardPoint(Bounds, guard);
                    WritePosition(writer, guard.Position);
                    writer.Write(guard.EnemyId);
                }
            }
            if (version >= TerrainSourceVersion)
            {
                writer.Write(RiverCells.Count);
                foreach (Vector2Int cell in RiverCells.OrderBy(cell => cell.y).ThenBy(cell => cell.x))
                {
                    if (!grid.Contains(cell))
                        throw new InvalidDataException("河流超出地图边界。");
                    writer.Write(cell.x);
                    writer.Write(cell.y);
                }
            }
            writer.Flush();
            return stream.ToArray();
        }

        /// <summary>拒绝超出地图或敌人标识无效的驻守点。</summary>
        private static void ValidateGuardPoint(Rect bounds, MapGuardSpawnPoint guard)
        {
            Vector2 position = guard.Position;
            if (!(position.x >= bounds.xMin && position.x <= bounds.xMax &&
                  position.y >= bounds.yMin && position.y <= bounds.yMax) ||
                string.IsNullOrWhiteSpace(guard.EnemyId) || guard.EnemyId.Length > 128)
                throw new InvalidDataException("驻守刷怪点位置或敌人标识无效。");
        }

        internal bool SameScene(MapEditorData saved) => saved != null &&
            Width == saved.Width && Height == saved.Height && Buildings.SequenceEqual(saved.Buildings) &&
            RiverCells.SetEquals(saved.RiverCells);

        private static int ReadCount(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > (reader.BaseStream.Length - reader.BaseStream.Position) / 8)
                throw new InvalidDataException("地图条目数量无效。");
            return count;
        }

        private static Vector2 ReadPosition(BinaryReader reader) =>
            new Vector2(reader.ReadSingle(), reader.ReadSingle());

        private static void WritePosition(BinaryWriter writer, Vector2 point)
        {
            writer.Write(point.x);
            writer.Write(point.y);
        }
    }

    /// <summary>生成静态场景及玩法文件，避免重写未受影响的产物。</summary>
    internal static class MapEditorExport
    {
        private const string MaterialPath = "Assets/Game/Materials/Graybox/GrayboxMaterial.mat";
        private const string PrefabRoot = "Assets/Game/Prefabs/";

        internal static void Save(MapEditorData map)
        {
            byte[] source = map.Encode(true);
            byte[] gameplay = map.Encode(false);
            MapEditorData saved = File.Exists(map.SourcePath) ? MapEditorData.Read(map.SourcePath) : null;
            if (!map.SameScene(saved) || !File.Exists(map.ScenePath))
                GenerateScene(map);
            WriteChanged(map.PlayPath, gameplay);
            WriteChanged(map.SourcePath, source);
            AssetDatabase.Refresh();
        }

        internal static bool IsBuildingPrefab(GameObject prefab) => prefab != null &&
            AssetDatabase.GetAssetPath(prefab).StartsWith(PrefabRoot, StringComparison.Ordinal) &&
            PrefabUtility.IsPartOfPrefabAsset(prefab);

        /// <summary>使用现有正式材质，为新地图生成静态地面、边界和建筑。</summary>
        private static void GenerateScene(MapEditorData map)
        {
            if (SceneManager.GetSceneByPath(map.ScenePath).isLoaded)
                throw new InvalidOperationException("请先关闭已打开的同名生成场景。");

            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null || material.shader == null)
                throw new InvalidOperationException("缺少灰盒地面材质或 Shader。");
            var prefabs = map.Buildings.Select(building =>
                AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(building.Guid))).ToArray();
            if (prefabs.Any(prefab => !IsBuildingPrefab(prefab)))
                throw new InvalidOperationException("建筑引用已失效，请在对象层删除后重新放置。");

            Directory.CreateDirectory(MapEditorData.SceneDirectory);
            AssetDatabase.Refresh();
            Mesh mesh = GetGroundMesh();
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                var root = new GameObject("地图静态内容");
                SceneManager.MoveGameObjectToScene(root, scene);
                AttachMapContext(root);
                var floor = new GameObject("地面", typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider));
                floor.transform.SetParent(root.transform, false);
                Rect bounds = map.Bounds;
                floor.transform.localPosition = new Vector3(bounds.center.x, 0, bounds.center.y);
                floor.transform.localScale = new Vector3(bounds.width, 1, bounds.height);
                floor.GetComponent<MeshFilter>().sharedMesh = mesh;
                floor.GetComponent<MeshRenderer>().sharedMaterial = material;
                var collider = floor.GetComponent<BoxCollider>();
                collider.center = new Vector3(0, -0.05f, 0);
                collider.size = new Vector3(1, 0.1f, 1);

                AddBoundary(root.transform, new Vector3(bounds.xMin - 0.5f, 1, bounds.center.y),
                    new Vector3(1, 2, bounds.height + 2));
                AddBoundary(root.transform, new Vector3(bounds.xMax + 0.5f, 1, bounds.center.y),
                    new Vector3(1, 2, bounds.height + 2));
                AddBoundary(root.transform, new Vector3(bounds.center.x, 1, bounds.yMin - 0.5f),
                    new Vector3(bounds.width, 2, 1));
                AddBoundary(root.transform, new Vector3(bounds.center.x, 1, bounds.yMax + 0.5f),
                    new Vector3(bounds.width, 2, 1));

                for (int i = 0; i < prefabs.Length; i++)
                {
                    MapEditorData.Building placement = map.Buildings[i];
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[i], root.transform);
                    instance.transform.SetPositionAndRotation(
                        new Vector3(placement.Position.x, 0, placement.Position.y),
                        Quaternion.Euler(0, placement.Rotation, 0));
                    EnsureBuildingCollision(instance);
                }

                RiverSceneExport.Generate(map, root.transform);
                if (!EditorSceneManager.SaveScene(scene, map.ScenePath))
                    throw new IOException("无法保存生成的地图场景。");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded)
                    SceneManager.SetActiveScene(previous);
            }
        }

        /// <summary>建筑优先采用预制体碰撞，没有实体碰撞时按可见网格补齐。</summary>
        internal static int EnsureBuildingCollision(GameObject instance)
        {
            if (instance.GetComponentsInChildren<Collider>().Any(collider => collider.enabled && !collider.isTrigger))
                return 0;

            int added = 0;
            foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled)
                    continue;
                Bounds bounds = renderer.localBounds;
                if (bounds.size.x <= 0 || bounds.size.z <= 0)
                    continue;
                var collider = renderer.gameObject.AddComponent<BoxCollider>();
                collider.center = bounds.center;
                collider.size = new Vector3(bounds.size.x, Mathf.Max(.05f, bounds.size.y), bounds.size.z);
                added++;
            }
            return added;
        }

        /// <summary>给已生成的静态内容补上正式地图加载器所需的上下文和动态根。</summary>
        internal static void AttachMapContext(GameObject contentRoot)
        {
            if (contentRoot.transform.parent != null || contentRoot.GetComponentInParent<MapContext>() != null)
                throw new InvalidOperationException("地图静态内容已归属于地图上下文。");
            var contextRoot = new GameObject("MapContext", typeof(MapContext));
            SceneManager.MoveGameObjectToScene(contextRoot, contentRoot.scene);
            contentRoot.transform.SetParent(contextRoot.transform, true);
            var dynamicRoot = new GameObject("DynamicObjectRoot");
            dynamicRoot.transform.SetParent(contentRoot.transform, false);
            var serialized = new SerializedObject(contextRoot.GetComponent<MapContext>());
            serialized.FindProperty("mapContentRoot").objectReferenceValue = contentRoot;
            serialized.FindProperty("dynamicObjectRoot").objectReferenceValue = dynamicRoot.transform;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Mesh GetGroundMesh()
        {
            const string path = MapEditorData.SceneDirectory + "/MapGround.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null)
                return mesh;
            mesh = new Mesh { name = "MapGround" };
            mesh.vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f),
                new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) };
            mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static void AddBoundary(Transform parent, Vector3 center, Vector3 size)
        {
            var boundary = new GameObject("地图边界", typeof(BoxCollider));
            boundary.transform.SetParent(parent, false);
            boundary.transform.localPosition = center;
            boundary.GetComponent<BoxCollider>().size = size;
        }

        private static void WriteChanged(string path, byte[] data)
        {
            bool exists = File.Exists(path);
            if (exists && File.ReadAllBytes(path).SequenceEqual(data))
                return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, data);
                if (exists)
                    File.Replace(temporary, path, null);
                else
                    File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }
    }
}
