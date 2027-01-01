using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using FirepowerLoop.MapData;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>管理据点地图的局内固定建筑布局，离图前才提交本地文件。</summary>
    public sealed class MapBuildSystem : AbstractSystem
    {
        private MapContext context;
        private Rect bounds;
        private Transform placedRoot;
        private IResourceLoader loader;
        private readonly List<ResourceLoadHandle> resourceHandles = new();
        private readonly List<MapCreateCatalogEntry> catalog = new();
        private readonly Dictionary<string, MapCreateCatalogEntry> catalogByGuid = new(StringComparer.Ordinal);
        private MapBuildingLayoutStore store;
        private MapBuildingLayout layout;
        private bool dirty;
        private IUnRegister mapRelease;
        private int legacyDurability;
        /// <summary>只保留当局还可受击的物件，布局文件独立维护。</summary>
        private readonly Dictionary<int, LiveObstacle> liveObstacles = new();
        private readonly List<ArcadeObstacleDefinition> hitOnlyShapes = new();

        private sealed class LiveObstacle
        {
            internal Transform Instance;
            internal int Health;
            internal bool BlocksMovement;
        }

        internal bool Enabled { get; private set; }
        internal bool WavesPaused { get; private set; }
        internal IReadOnlyList<MapCreateCatalogEntry> Catalog => catalog;
        internal bool HasDestructibleObjects => liveObstacles.Count > 0;
        internal IReadOnlyList<ArcadeObstacleDefinition> HitOnlyShapes => hitOnlyShapes;

        protected override void OnInit()
        {
            mapRelease = this.RegisterEvent<MapCurrentReleasedEvent>(_ => End());
        }

        protected override void OnDeinit()
        {
            mapRelease?.UnRegister();
            End();
        }

        /// <summary>在战斗系统读取碰撞前加载正式预制体并恢复本地地图布局。</summary>
        internal async UniTask PrepareAsync(string mapId, MapContext mapContext, Vector2 halfSize,
            int oldBarrelHealth, CancellationToken token)
        {
            End();
            if (mapContext == null || string.IsNullOrEmpty(mapContext.BuildingLayoutRevision))
                return;

            context = mapContext;
            legacyDurability = oldBarrelHealth;
            bounds = new Rect(-halfSize, halfSize * 2f);
            store = new MapBuildingLayoutStore(mapId);
            loader = ResourceLoader.Current;
            await LoadCatalogAsync(mapContext, token);

            var root = new GameObject("MapFixedBuildingEdits");
            placedRoot = root.transform;
            placedRoot.SetParent(context.MapContentRoot.transform, false);
            var authored = context.SceneBuildings;
            var original = authored.Select(ReadPlacement).ToList();
            layout = new MapBuildingLayout
            {
                MapId = mapId,
                SourceRevision = context.BuildingLayoutRevision,
                Buildings = original
            };
            if (!store.TryRead(out var saved, out var error) ||
                saved != null && !TryRestore(saved, authored, original, out error))
                Log.Error($"[MapBuildSystem] 未应用本机布局：{error}");
            foreach (var entry in authored)
                if (entry.IsDestructible && entry.Instance.gameObject.activeSelf)
                    RegisterDestructible(entry.Instance, entry.BlocksMovement, entry.InitialDurability);
        }

        /// <summary>配置表是创造目录的来源。模型和缩略图句柄随本张地图释放。</summary>
        private async UniTask LoadCatalogAsync(MapContext owner, CancellationToken token)
        {
            if (!this.GetUtility<IRuntimeConfigProvider>().TryGetMapCreateItems(out var entries, out var error))
            {
                Log.Warning($"[MapBuildSystem] {error}");
                return;
            }

            long mapInstance = this.GetSystem<MapSceneSystem>().CurrentMapInstanceId;
            foreach (var entry in entries)
            {
                var prefab = await LoadAssetAsync<GameObject>(entry.PrefabAddress, owner, mapInstance, token);
                if (prefab == null || !TryGetPlacementBounds(prefab, out var size))
                {
                    Log.Error($"[MapBuildSystem] 创造物件缺少模型或有效占地：{entry.Id}");
                    continue;
                }
                var texture = await LoadAssetAsync<Texture2D>(entry.ThumbnailAddress, owner, mapInstance, token);
                var icon = texture == null ? null : Sprite.Create(texture,
                    new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
                var item = new MapCreateCatalogEntry(entry, prefab, icon, new Vector2(size.extents.x, size.extents.z));
                catalogByGuid.Add(entry.PrefabGuid, item);
                if (icon != null) catalog.Add(item);
                else Log.Error($"[MapBuildSystem] 创造物件缺少缩略图：{entry.Id}");
            }
        }

        private async UniTask<T> LoadAssetAsync<T>(string address, MapContext owner, long mapInstance,
            CancellationToken token) where T : UnityEngine.Object
        {
            var loaded = new UniTaskCompletionSource<T>();
            resourceHandles.Add(loader.LoadAssetAsync<T>(address, asset => loaded.TrySetResult(asset)));
            var asset = await loaded.Task.AttachExternalCancellation(token);
            token.ThrowIfCancellationRequested();
            if (context != owner || context == null || this.GetSystem<MapSceneSystem>().CurrentMapInstanceId != mapInstance)
                throw new OperationCanceledException("创造物件加载期间地图已切换。");
            return asset;
        }

        /// <summary>匹配原场景实例；所有新增实例准备好后才隐藏被替换的原建筑。</summary>
        private bool TryRestore(MapBuildingLayout saved, IReadOnlyList<MapSceneBuilding> authored,
            IReadOnlyList<MapBuildingPlacement> original, out string error)
        {
            if (!saved.TryValidate(layout.MapId, context.BuildingLayoutRevision, bounds, out error))
                return false;

            var kept = new bool[original.Count];
            var created = new List<(GameObject Instance, MapBuildingPlacement Placement)>();
            placedRoot.gameObject.SetActive(false);
            foreach (MapBuildingPlacement building in saved.Buildings)
            {
                int match = -1;
                for (int index = 0; index < original.Count; index++)
                {
                    if (!kept[index] && SamePlacement(original[index], building))
                    {
                        match = index;
                        break;
                    }
                }
                if (match >= 0)
                {
                    kept[match] = true;
                    continue;
                }

                var prefab = catalogByGuid.TryGetValue(building.PrefabGuid, out var item)
                    ? item.Prefab
                    : authored.FirstOrDefault(entry => entry.PrefabGuid == building.PrefabGuid).Instance?.gameObject;
                if (prefab != null && TryCreate(prefab, building, out var instance))
                {
                    created.Add((instance, building));
                    continue;
                }
                foreach (var candidate in created)
                {
                    candidate.Instance.SetActive(false);
                    UnityEngine.Object.Destroy(candidate.Instance);
                }
                placedRoot.gameObject.SetActive(true);
                error = $"地图中无法创建固定建筑 {building.PrefabGuid}。";
                return false;
            }

            for (int index = 0; index < authored.Count; index++)
                if (!kept[index]) authored[index].Instance.gameObject.SetActive(false);
            placedRoot.gameObject.SetActive(true);
            foreach (var candidate in created)
                if (candidate.Placement.IsDestructible)
                    RegisterDestructible(candidate.Instance.transform, candidate.Placement.BlocksMovement,
                        candidate.Placement.InitialDurability);
            layout = saved;
            return true;
        }

        /// <summary>开关只作用于当前有制作数据的据点地图。</summary>
        internal bool TrySetEnabled(bool enabled, out string message)
        {
            if (layout == null || (enabled && catalog.Count == 0) || !this.GetSystem<DefenseRunSystem>().IsActive ||
                this.GetSystem<DefenseRunSystem>().Phase != DefenseRunPhase.Playing)
            {
                message = "请进入支持固定建筑制作的据点地图。";
                return false;
            }
            Enabled = enabled;
            if (!enabled) SetWavesPaused(false);
            message = enabled ? "创造模式已开启。" : "创造模式已关闭，布局在离图时保存。";
            return true;
        }

        /// <summary>波次可独立暂停，地图驻守敌人继续原有行为。</summary>
        internal bool TrySetWavesPaused(bool paused, out string message)
        {
            if (!Enabled)
            {
                message = "请先开启创造模式。";
                return false;
            }
            SetWavesPaused(paused);
            message = paused ? "波次已暂停。" : "波次已恢复。";
            return true;
        }

        private void SetWavesPaused(bool paused)
        {
            if (WavesPaused == paused) return;
            WavesPaused = paused;
            var run = this.GetSystem<DefenseRunSystem>();
            if (run.Phase == DefenseRunPhase.Playing) run.RestartCurrentWaveForMapBuild();
        }

        /// <summary>选址沿用场地、玩家、据点和其他设施的现有占地规则。</summary>
        internal bool CanPlace(MapCreateSelection selection, Vector2 position)
        {
            if (!Enabled || placedRoot == null || !selection.IsValid || !catalog.Contains(selection.Item)) return false;
            var half = selection.Item.HalfExtents;
            var footprint = new Rect(position - half, half * 2f);
            return position.x - half.x >= bounds.xMin && position.x + half.x <= bounds.xMax &&
                position.y - half.y >= bounds.yMin && position.y + half.y <= bounds.yMax &&
                this.GetSystem<DefenseFacilitySystem>().CanPlaceAt(position, half) &&
                (!selection.BlocksMovement || !this.GetSystem<SurvivorEnemySystem>().HasEnemyOverlappingBuilding(position, half)) &&
                !layout.Buildings.Any(OverlapsSavedPlacement);

            // 当局毁坏的物件会在下次恢复，摆放时仍检查已保存的占地。
            bool OverlapsSavedPlacement(MapBuildingPlacement building)
            {
                if (!catalogByGuid.TryGetValue(building.PrefabGuid, out var existingItem)) return false;
                Vector2 existing = existingItem.HalfExtents;
                float yaw = building.Rotation * Mathf.Deg2Rad;
                float cosine = Mathf.Abs(Mathf.Cos(yaw)), sine = Mathf.Abs(Mathf.Sin(yaw));
                var extents = new Vector2(existing.x * cosine + existing.y * sine, existing.x * sine + existing.y * cosine);
                return footprint.Overlaps(new Rect(new Vector2(building.X, building.Z) - extents, extents * 2f));
            }
        }

        /// <summary>固定建筑摆放直接写入当前地图编辑状态，不创建对局设施。</summary>
        internal bool TryPlace(MapCreateSelection selection, Vector2 position)
        {
            if (!CanPlace(selection, position)) return false;
            var building = new MapBuildingPlacement
            {
                PrefabGuid = selection.Item.Definition.PrefabGuid, X = position.x, Z = position.y,
                BlocksMovement = selection.BlocksMovement, IsDestructible = selection.IsDestructible,
                InitialDurability = selection.InitialDurability
            };
            if (!TryCreate(selection.Item.Prefab, building, out var instance)) return false;
            if (selection.IsDestructible)
                RegisterDestructible(instance.transform, selection.BlocksMovement, selection.InitialDurability);
            layout.Buildings.Add(building);
            dirty = true;
            this.GetSystem<SurvivorSystem>().RefreshAuthoredObstacles(context);
            return true;
        }

        private void RegisterDestructible(Transform instance, bool blocksMovement, int initialDurability)
        {
            liveObstacles.Add(instance.GetInstanceID(), new LiveObstacle
            {
                Instance = instance, BlocksMovement = blocksMovement,
                Health = initialDurability > 0 ? initialDurability : legacyDurability
            });
        }

        /// <summary>由正式碰撞体识别当局可受击的物件，永久障碍返回零。</summary>
        internal int DestructibleObjectId(Transform collider)
        {
            if (liveObstacles.Count == 0) return 0;
            var root = context.MapContentRoot.transform;
            for (var item = collider; item != null && item != root; item = item.parent)
            {
                int id = item.GetInstanceID();
                if (liveObstacles.ContainsKey(id)) return id;
            }
            return 0;
        }

        /// <summary>玩家弹丸命中后扣除耐久，摧毁时释放当局阻挡并保留地图布局。</summary>
        internal bool ApplyObjectDamage(int instanceId, int damage)
        {
            if (damage <= 0 || !liveObstacles.TryGetValue(instanceId, out var item)) return false;
            item.Health -= damage;
            if (item.Health > 0) return true;

            liveObstacles.Remove(instanceId);
            item.Instance.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(item.Instance.gameObject);
            this.GetSystem<SurvivorSystem>().RefreshAuthoredObstacles(context);
            return true;
        }

        /// <summary>收集只供玩家武器命中使用的触发形状，不加入地形和寻路障碍。</summary>
        internal void RefreshHitOnlyShapes()
        {
            hitOnlyShapes.Clear();
            foreach (var entry in liveObstacles)
            {
                if (entry.Value.BlocksMovement) continue;
                foreach (var collider in entry.Value.Instance.GetComponentsInChildren<Collider>())
                {
                    if (!collider.enabled || !collider.isTrigger) continue;
                    Bounds shape = collider.bounds;
                    if (shape.extents.x <= 0f || shape.extents.z <= 0f) continue;
                    hitOnlyShapes.Add(new ArcadeObstacleDefinition(shape.center.x, shape.center.z,
                        shape.extents.x, shape.extents.z, true, entry.Key));
                }
            }
        }

        /// <summary>正常离图前只保存有修改的固定建筑层。</summary>
        internal bool TrySave(out string error)
        {
            error = null;
            if (!dirty) return true;
            if (!store.TrySave(layout, context.BuildingLayoutRevision, bounds, out error)) return false;
            dirty = false;
            return true;
        }

        private void End()
        {
            Enabled = WavesPaused = dirty = false;
            liveObstacles.Clear();
            hitOnlyShapes.Clear();
            foreach (var item in catalog)
                if (item.Thumbnail != null) UnityEngine.Object.Destroy(item.Thumbnail);
            catalog.Clear();
            catalogByGuid.Clear();
            if (loader != null)
                foreach (var handle in resourceHandles) loader.Release(handle);
            resourceHandles.Clear();
            loader = null;
            placedRoot = null;
            context = null;
            layout = null;
            store = null;
        }

        private bool TryCreate(GameObject prefab, MapBuildingPlacement building, out GameObject instance)
        {
            instance = UnityEngine.Object.Instantiate(prefab, placedRoot, false);
            instance.transform.localPosition = new Vector3(building.X, 0f, building.Z);
            instance.transform.localRotation = Quaternion.Euler(0f, building.Rotation, 0f);
            if (MapBuildingCollision.Configure(instance, building.BlocksMovement, building.IsDestructible)) return true;
            instance.SetActive(false);
            UnityEngine.Object.Destroy(instance);
            return false;
        }

        private static MapBuildingPlacement ReadPlacement(MapSceneBuilding building)
        {
            var position = building.Instance.localPosition;
            return new MapBuildingPlacement
            {
                PrefabGuid = building.PrefabGuid, X = position.x, Z = position.z,
                Rotation = building.Instance.localEulerAngles.y, IsDestructible = building.IsDestructible,
                BlocksMovement = building.BlocksMovement, InitialDurability = building.InitialDurability
            };
        }

        private static bool SamePlacement(MapBuildingPlacement first, MapBuildingPlacement second) =>
            first.PrefabGuid == second.PrefabGuid && first.IsDestructible == second.IsDestructible &&
            first.BlocksMovement == second.BlocksMovement && first.InitialDurability == second.InitialDurability &&
            Mathf.Abs(first.X - second.X) < .001f &&
            Mathf.Abs(first.Z - second.Z) < .001f && Mathf.Abs(Mathf.DeltaAngle(first.Rotation, second.Rotation)) < .01f;

        private static bool TryGetPlacementBounds(GameObject prefab, out Bounds result)
        {
            result = default;
            var renderers = prefab.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0) return false;
            result = renderers[0].bounds;
            for (int index = 1; index < renderers.Length; index++) result.Encapsulate(renderers[index].bounds);
            return result.extents.x > 0f && result.extents.z > 0f;
        }
    }

    /// <summary>已加载的创造目录条目，供面板和地面预览共用。</summary>
    internal sealed class MapCreateCatalogEntry
    {
        internal MapCreateItemDefinition Definition { get; }
        internal GameObject Prefab { get; }
        internal Sprite Thumbnail { get; }
        internal Vector2 HalfExtents { get; }

        internal MapCreateCatalogEntry(MapCreateItemDefinition definition, GameObject prefab,
            Sprite thumbnail, Vector2 halfExtents)
        {
            Definition = definition;
            Prefab = prefab;
            Thumbnail = thumbnail;
            HalfExtents = halfExtents;
        }
    }

    /// <summary>从创造面板确认的单次摆放参数。</summary>
    internal readonly struct MapCreateSelection
    {
        internal MapCreateCatalogEntry Item { get; }
        internal bool BlocksMovement { get; }
        internal bool IsDestructible { get; }
        internal int InitialDurability { get; }
        internal bool IsValid => Item != null && (!IsDestructible || InitialDurability > 0);

        internal MapCreateSelection(MapCreateCatalogEntry item, bool blocksMovement, bool isDestructible, int initialDurability)
        {
            Item = item;
            BlocksMovement = blocksMovement;
            IsDestructible = isDestructible;
            InitialDurability = isDestructible ? initialDurability : 0;
        }
    }
}
