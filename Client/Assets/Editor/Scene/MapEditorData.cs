using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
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
        private const int FacilityVersion = 2;
        private const int GuardVersion = 3;
        private const int TerrainSourceVersion = 4;
        private const int DestructibleSourceVersion = 5;
        private const int PlacementPropertiesSourceVersion = 6;
        private const int SourceMagic = 0x4352534D;
        private const int PlayMagic = 0x594C504D;

        internal string Id;
        internal int Width;
        internal int Height;
        internal readonly HashSet<Vector2Int> SafeCells = new HashSet<Vector2Int>();
        /// <summary>涂画的河流格子，保存时导出为静态水面和碰撞。</summary>
        internal readonly HashSet<Vector2Int> RiverCells = new HashSet<Vector2Int>();
        internal readonly List<Building> Buildings = new List<Building>();
        internal readonly List<MapFacilityPlacement> Facilities = new List<MapFacilityPlacement>();
        internal readonly List<Vector2> EnemyPoints = new List<Vector2>();
        /// <summary>开局生成的驻守敌人及其位置。</summary>
        internal readonly List<MapGuardSpawnPoint> GuardPoints = new List<MapGuardSpawnPoint>();

        /// <summary>建筑采用 Unity 资产 GUID，重命名预制体不会破坏引用。</summary>
        internal struct Building
        {
            internal string Guid;
            internal Vector2 Position;
            internal float Rotation;
            /// <summary>局内追加的可摧毁物件，旧地图建筑留空。</summary>
            internal bool IsDestructible;
            /// <summary>初始耐久覆盖值，零表示沿用早期可摧毁物件的默认耐久。</summary>
            internal int InitialDurability;
            // 保留旧地图与现有编辑器建筑结构的默认阻挡行为。
            private bool allowsMovement;

            /// <summary>是否阻挡玩家和敌人通行。</summary>
            internal bool BlocksMovement
            {
                get => !allowsMovement;
                set => allowsMovement = !value;
            }

            /// <summary>旧版建筑格式无法表示的实例属性。</summary>
            internal bool HasPlacementOverrides => !BlocksMovement || InitialDurability != 0;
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

        internal static bool IsValidId(string id) => MapBuildingLayout.IsValidMapId(id);

        /// <summary>读取保存的源数据，校验版本与尺寸后再交给编辑窗口。</summary>
        internal static MapEditorData Read(string path)
        {
            using var reader = new BinaryReader(File.OpenRead(path));
            int magic = reader.ReadInt32();
            int version = reader.ReadInt32();
            if (magic != SourceMagic || version < LegacyVersion || version > PlacementPropertiesSourceVersion)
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
                var building = new Building
                {
                    Guid = reader.ReadString(),
                    Position = ReadPosition(reader),
                    Rotation = reader.ReadSingle(),
                    IsDestructible = version >= DestructibleSourceVersion && reader.ReadBoolean()
                };
                if (version >= PlacementPropertiesSourceVersion)
                {
                    building.BlocksMovement = reader.ReadBoolean();
                    building.InitialDurability = reader.ReadInt32();
                    ValidatePlacementDurability(building);
                }
                map.Buildings.Add(building);
            }
            if (version >= FacilityVersion)
            {
                int facilityCount = ReadCount(reader);
                for (int i = 0; i < facilityCount; i++)
                    map.Facilities.Add(new MapFacilityPlacement(reader.ReadString(), ReadPosition(reader), reader.ReadByte()));
            }
            if (version >= GuardVersion)
            {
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
            int version = GuardPoints.Count > 0 ? GuardVersion : Facilities.Count > 0 ? FacilityVersion : LegacyVersion;
            if (source)
            {
                if (Buildings.Any(building => building.HasPlacementOverrides))
                    version = PlacementPropertiesSourceVersion;
                else if (Buildings.Any(building => building.IsDestructible))
                    version = DestructibleSourceVersion;
                else if (RiverCells.Count > 0)
                    version = TerrainSourceVersion;
            }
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
                    if (version >= DestructibleSourceVersion)
                        writer.Write(building.IsDestructible);
                    if (version >= PlacementPropertiesSourceVersion)
                    {
                        ValidatePlacementDurability(building);
                        writer.Write(building.BlocksMovement);
                        writer.Write(building.InitialDurability);
                    }
                }
            }
            if (version >= FacilityVersion)
            {
                writer.Write(Facilities.Count);
                foreach (MapFacilityPlacement facility in Facilities)
                {
                    if (facility.FacilityId != MapFacilityPlacement.BarricadeId || facility.QuarterTurns > 3 ||
                        !ContainsFacility(Bounds, facility))
                        throw new InvalidDataException("预设设施类型、位置或朝向无效。");
                    writer.Write(facility.FacilityId);
                    WritePosition(writer, facility.Position);
                    writer.Write(facility.QuarterTurns);
                }
            }
            if (version >= GuardVersion)
            {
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

        /// <summary>检查设施完整占地图形是否在边界内。</summary>
        internal static bool ContainsFacility(Rect bounds, MapFacilityPlacement facility)
        {
            Rect footprint = facility.Footprint;
            return footprint.xMin >= bounds.xMin && footprint.xMax <= bounds.xMax &&
                footprint.yMin >= bounds.yMin && footprint.yMax <= bounds.yMax;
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

        /// <summary>按固定顺序计算静态场景内容版本，地图其他图层独立编辑。</summary>
        internal string GetBuildingLayoutRevision()
        {
            using var hash = SHA256.Create();
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(Width);
            writer.Write(Height);
            writer.Write(Buildings.Count);
            foreach (Building building in Buildings)
            {
                writer.Write(building.Guid);
                WritePosition(writer, building.Position);
                writer.Write(building.Rotation);
            }
            writer.Write(RiverCells.Count);
            foreach (Vector2Int cell in RiverCells.OrderBy(cell => cell.y).ThenBy(cell => cell.x))
            {
                writer.Write(cell.x);
                writer.Write(cell.y);
            }
            // 无新版实例属性时沿用旧指纹，已保存的制作布局仍可导入。
            if (Buildings.Any(building => building.HasPlacementOverrides))
            {
                writer.Write(PlacementPropertiesSourceVersion);
                foreach (Building building in Buildings)
                {
                    writer.Write(building.IsDestructible);
                    writer.Write(building.BlocksMovement);
                    writer.Write(building.InitialDurability);
                }
            }
            else if (Buildings.Any(building => building.IsDestructible))
            {
                writer.Write(DestructibleSourceVersion);
                foreach (Building building in Buildings)
                    writer.Write(building.IsDestructible);
            }
            writer.Flush();
            stream.Position = 0;
            return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", string.Empty);
        }

        /// <summary>验证客户端布局的来源与所有资源引用，再替换当前地图的固定建筑层。</summary>
        internal bool TryImportBuildingLayout(MapBuildingLayout layout, out string error)
        {
            if (!layout.TryValidate(Id, GetBuildingLayoutRevision(), Bounds, out error))
                return false;

            var imported = new List<Building>(layout.Buildings.Count);
            foreach (MapBuildingPlacement placement in layout.Buildings)
            {
                string path = AssetDatabase.GUIDToAssetPath(placement.PrefabGuid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!MapEditorExport.IsBuildingPrefab(prefab))
                {
                    error = $"找不到布局引用的正式建筑预制体：{placement.PrefabGuid}";
                    return false;
                }

                imported.Add(new Building
                {
                    Guid = placement.PrefabGuid,
                    Position = new Vector2(placement.X, placement.Z),
                    Rotation = placement.Rotation,
                    IsDestructible = placement.IsDestructible,
                    BlocksMovement = placement.BlocksMovement,
                    InitialDurability = placement.InitialDurability
                });
            }

            Buildings.Clear();
            Buildings.AddRange(imported);
            return true;
        }

        /// <summary>校验实例耐久，兼容旧版可摧毁物件没有覆盖值的记录。</summary>
        private static void ValidatePlacementDurability(Building building)
        {
            if (building.InitialDurability < 0 || (!building.IsDestructible && building.InitialDurability != 0))
                throw new InvalidDataException("建筑实例的初始耐久无效。");
        }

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

        /// <summary>为已经生成的场景补录建筑引用，保留场景中的对象、组件及摆放。</summary>
        internal static bool TryMigrateBuildingLayoutMetadata(MapEditorData map, out string error)
        {
            error = null;
            if (!File.Exists(map.ScenePath))
            {
                error = "地图尚未生成场景。";
                return false;
            }
            if (SceneManager.GetSceneByPath(map.ScenePath).isLoaded)
            {
                error = "请先关闭已打开的同名生成场景。";
                return false;
            }

            Scene previous = SceneManager.GetActiveScene();
            Scene scene = default;
            try
            {
                scene = EditorSceneManager.OpenScene(map.ScenePath, OpenSceneMode.Additive);
                var contexts = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<MapContext>(true)).ToArray();
                if (contexts.Length != 1 || contexts[0].MapContentRoot == null)
                {
                    error = "地图场景缺少唯一可用的地图上下文。";
                    return false;
                }

                MapContext context = contexts[0];
                string revision = map.GetBuildingLayoutRevision();
                if (context.BuildingLayoutRevision == revision && context.SceneBuildings.Count == map.Buildings.Count &&
                    context.SceneBuildings.Zip(map.Buildings, (sceneBuilding, placement) =>
                        sceneBuilding.Instance != null &&
                        sceneBuilding.IsDestructible == placement.IsDestructible &&
                        sceneBuilding.BlocksMovement == placement.BlocksMovement &&
                        sceneBuilding.InitialDurability == placement.InitialDurability)
                        .All(matches => matches))
                    return true;

                // 旧版生成器将固定建筑作为地图内容根的直接子节点。
                var candidates = context.MapContentRoot.transform.Cast<Transform>()
                    .Where(child => PrefabUtility.IsOutermostPrefabInstanceRoot(child.gameObject))
                    .Select(child => new Game.MapSceneBuilding(
                        AssetDatabase.AssetPathToGUID(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(child.gameObject)),
                        child))
                    .ToList();
                var sceneBuildings = new Game.MapSceneBuilding[map.Buildings.Count];
                for (int i = 0; i < sceneBuildings.Length; i++)
                {
                    MapEditorData.Building placement = map.Buildings[i];
                    int index = candidates.FindIndex(candidate => MatchesPlacement(candidate, placement));
                    if (index < 0)
                    {
                        error = $"地图场景与地图源文件不一致，无法匹配固定建筑 {i + 1}。";
                        return false;
                    }

                    sceneBuildings[i] = new Game.MapSceneBuilding(placement.Guid, candidates[index].Instance,
                        placement.IsDestructible, placement.BlocksMovement, placement.InitialDurability);
                    candidates.RemoveAt(index);
                }

                foreach (var placement in sceneBuildings)
                {
                    if (!placement.BlocksMovement &&
                        !ConfigureNonblockingCollision(placement.Instance.gameObject, placement.IsDestructible))
                    {
                        error = $"无法为地图建筑配置受击形状：{placement.Instance.name}。";
                        return false;
                    }
                }

                context.SetAuthoredBuildings(revision, sceneBuildings);
                EditorSceneManager.MarkSceneDirty(scene);
                if (EditorSceneManager.SaveScene(scene))
                    return true;

                error = "无法保存地图场景的固定建筑信息。";
                return false;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded)
                    SceneManager.SetActiveScene(previous);
            }
        }

        /// <summary>新旧场景都按地图源中的资源和摆放位置识别建筑实例。</summary>
        private static bool MatchesPlacement(Game.MapSceneBuilding candidate, MapEditorData.Building placement)
        {
            const float positionToleranceSquared = .000001f;
            const float angleTolerance = .01f;
            Transform instance = candidate.Instance;
            Vector3 position = instance.position;
            return candidate.PrefabGuid == placement.Guid &&
                (new Vector2(position.x, position.z) - placement.Position).sqrMagnitude <= positionToleranceSquared &&
                Mathf.Abs(Mathf.DeltaAngle(instance.eulerAngles.y, placement.Rotation)) <= angleTolerance;
        }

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
                MapContext context = AttachMapContext(root);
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

                var sceneBuildings = new Game.MapSceneBuilding[prefabs.Length];
                for (int i = 0; i < prefabs.Length; i++)
                {
                    MapEditorData.Building placement = map.Buildings[i];
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[i], root.transform);
                    instance.transform.SetPositionAndRotation(
                        new Vector3(placement.Position.x, 0, placement.Position.y),
                        Quaternion.Euler(0, placement.Rotation, 0));
                    if (placement.BlocksMovement)
                        EnsureBuildingCollision(instance);
                    else if (!ConfigureNonblockingCollision(instance, placement.IsDestructible))
                        throw new InvalidOperationException($"无法为地图建筑配置受击形状：{instance.name}。");
                    sceneBuildings[i] = new Game.MapSceneBuilding(placement.Guid, instance.transform,
                        placement.IsDestructible, placement.BlocksMovement, placement.InitialDurability);
                }

                context.SetAuthoredBuildings(map.GetBuildingLayoutRevision(), sceneBuildings);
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

        /// <summary>导出不阻挡通行物件的碰撞覆盖，保留可摧毁物件的受击形状。</summary>
        private static bool ConfigureNonblockingCollision(GameObject instance, bool isDestructible)
        {
            if (!Game.MapBuildingCollision.Configure(instance, false, isDestructible))
                return false;

            foreach (var collider in instance.GetComponentsInChildren<Collider>(true))
                if (PrefabUtility.IsPartOfPrefabInstance(collider))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
            return true;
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
        internal static MapContext AttachMapContext(GameObject contentRoot)
        {
            if (contentRoot.transform.parent != null || contentRoot.GetComponentInParent<MapContext>() != null)
                throw new InvalidOperationException("地图静态内容已归属于地图上下文。");
            var contextRoot = new GameObject("MapContext", typeof(MapContext));
            SceneManager.MoveGameObjectToScene(contextRoot, contentRoot.scene);
            contentRoot.transform.SetParent(contextRoot.transform, true);
            var dynamicRoot = new GameObject("DynamicObjectRoot");
            dynamicRoot.transform.SetParent(contentRoot.transform, false);
            var context = contextRoot.GetComponent<MapContext>();
            var serialized = new SerializedObject(context);
            serialized.FindProperty("mapContentRoot").objectReferenceValue = contentRoot;
            serialized.FindProperty("dynamicObjectRoot").objectReferenceValue = dynamicRoot.transform;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return context;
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
