using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>同步据点防守对象、施工表现、建筑血条及其生命周期。</summary>
    internal sealed class DefenseWorldViewCtrl
    {
        // 使用索引保存对象与血条，避免在热更中引入新的值元组泛型实例。
        private readonly Dictionary<string, int> objects = new();
        private WorldEntry[] entries = new WorldEntry[8];
        private int entryCount;
        private sealed class WorldEntry
        {
            public string Id;
            public GameObject Object;
            public DefenseBuildingHealthView Health;
            public SurvivorBuildingSurface[] Surfaces;
            /// <summary>建筑正式 Prefab 的完整比例、离地高度及模型局部边界。</summary>
            public Vector3 BuiltScale;
            public float BuiltY;
            public Bounds BuildingBounds;
            public bool IsPickup;
            public Vector2 Position;
        }
        private readonly HashSet<string> wanted = new();
        private readonly List<string> retired = new();
        private Transform root;
        private DefenseConfigCatalogDefinition config;
        private string pickupAddress;
        /// <summary>与幸存者敌人和掉落共用的视野表现接口。</summary>
        private ISurvivorArenaPresentationPort arena;
        private bool blockersChanged;
        private readonly Dictionary<string, Transform> prefabs = new();
        private readonly List<ResourceLoadHandle> handles = new();
        private IResourceLoader loader;
        private int loadGeneration;
        private int pendingPrefabs;
        /// <summary>临时选址轮廓复用已预加载的正式占地标记。</summary>
        private Transform placementPreview;
        private Renderer placementRenderer;
        private MaterialPropertyBlock placementColor;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        internal bool IsReady => pendingPrefabs == 0 && LoadError == null;
        internal string LoadError { get; private set; }

        /// <summary>开始预加载据点表现，由开局流程统一等待资源完成。</summary>
        internal void Begin(Transform mapRoot, DefenseConfigCatalogDefinition catalog, ISurvivorArenaPresentationPort arenaView)
        {
            Stop();
            config = catalog ?? throw new System.ArgumentNullException(nameof(catalog));
            arena = arenaView;
            loader = ResourceLoader.Current;
            var addresses = new List<string> { ResourceAddress.DefenseBasePrefab, ResourceAddress.DefenseBuildPointPrefab };
            var buildingAddresses = new HashSet<string> { ResourceAddress.DefenseBasePrefab };
            var carriedWeaponAddresses = new HashSet<string>();
            foreach (var facility in catalog.Facilities)
            {
                addresses.Add(facility.PrefabAddress);
                buildingAddresses.Add(facility.PrefabAddress);
            }
            // 物资规则使用首项作为当前地图拾取物类型。
            if (catalog.Supplies.Count > 0)
            {
                pickupAddress = catalog.Supplies[0].PickupPrefabAddress;
                addresses.Add(pickupAddress);
            }
            foreach (var weapon in catalog.GroundWeapons)
            {
                if (weapon.MapId != (catalog.Map?.MapId ?? catalog.Rule.MapId)) continue;
                addresses.Add(weapon.PickupPrefabAddress);
                if (weapon.DropChance > 0f) carriedWeaponAddresses.Add(weapon.PickupPrefabAddress);
            }
            int generation = loadGeneration;
            foreach (var address in addresses)
            {
                if (string.IsNullOrWhiteSpace(address))
                    throw new SurvivorErrorException(SurvivorErrorCode.ResourcePreparationFailed, "据点防守 Prefab 地址为空");
                if (prefabs.ContainsKey(address)) continue;
                prefabs.Add(address, null);
                pendingPrefabs++;
                handles.Add(loader.LoadAssetAsync<GameObject>(address, prefab =>
                {
                    if (generation != loadGeneration) return;
                    pendingPrefabs--;
                    if (prefab == null)
                        LoadError ??= "据点防守 Prefab 准备失败：" + address;
                    else if (buildingAddresses.Contains(address) &&
                        (FindHealth(prefab)?.IsConfigured != true || prefab.GetComponent<MeshFilter>()?.sharedMesh == null))
                        LoadError ??= "据点防守建筑 Prefab 缺少有效的血条或主体网格：" + address;
                    else if (buildingAddresses.Contains(address) &&
                        (prefab.GetComponentInChildren<SurvivorBuildingSurface>(true)?.TransparentMaterial == null))
                        LoadError ??= "据点防守建筑 Prefab 缺少视野透明材质：" + address;
                    else if (carriedWeaponAddresses.Contains(address) &&
                        !EnemyView.TryGetDefenseWeaponMesh(prefab.transform, out _, out _))
                        LoadError ??= "据点敌人武器 Prefab 缺少有效网格或材质：" + address;
                    else
                    {
                        prefabs.Remove(address);
                        prefabs.Add(address, prefab.transform);
                    }
                }));
            }
            root = new GameObject("DefenseWorld").transform;
            root.SetParent(mapRoot, false);
        }

        /// <summary>向敌人表现提供同一份已预加载的武器 Prefab。</summary>
        internal Transform GetCarriedWeaponPrefab(string weaponId)
        {
            if (config == null) return null;
            string mapId = config.Map?.MapId ?? config.Rule.MapId;
            foreach (var weapon in config.GroundWeapons)
                if (weapon.MapId == mapId && weapon.WeaponId == weaponId &&
                    prefabs.TryGetValue(weapon.PickupPrefabAddress, out var prefab))
                    return prefab;
            return null;
        }

        /// <summary>按稳定身份同步据点、施工占地、完工设施和剩余物资。</summary>
        internal void Sync(DefenseRunModel run, DefenseFacilityModel facilities, DefenseSupplyModel supplies, DefenseGroundWeaponModel weapons = null)
        {
            if (root == null) return;
            wanted.Clear();
            blockersChanged = false;
            if (run.BaseHealth > 0 || run.BaseBuildRemainingSeconds > 0f)
                SyncBuilding("base", ResourceAddress.DefenseBasePrefab, run.BasePosition, 0,
                    run.BaseBuildRemainingSeconds, config.Rule.BaseBuildSeconds,
                    run.BaseHealth, run.BaseMaxHealth, run.BaseHealth < run.BaseMaxHealth);
            if (run.BaseBuildRemainingSeconds > 0f)
                DisplayConstructionFootprint("construction.base", run.BasePosition, DefenseFacilitySystem.BaseHalfExtents);
            foreach (var facility in facilities.Facilities.Values)
            {
                if (facility.BuildRemainingSeconds > 0f)
                    DisplayConstructionFootprint("construction." + facility.InstanceId, facility.Position,
                        DefenseFacilitySystem.GetHalfExtents(facility.FacilityId, facility.QuarterTurns));
                else if (facility.Health <= 0) continue;
                foreach (var definition in config.Facilities)
                {
                    if (definition.Id != facility.FacilityId) continue;
                    SyncBuilding("facility." + facility.InstanceId, definition.PrefabAddress, facility.Position,
                        facility.QuarterTurns, facility.BuildRemainingSeconds, definition.BuildSeconds,
                        facility.Health, facility.MaxHealth, facility.HasTakenDamage);
                    break;
                }
            }
            foreach (var pickup in supplies.PickupPositions)
                Display("pickup." + pickup.Key, pickupAddress, pickup.Value, pickup: true);

            if (weapons != null)
                foreach (var pickup in weapons.Pickups.Values)
                    foreach (var weapon in config.GroundWeapons)
                    {
                        if (weapon.MapId != run.MapId || weapon.WeaponId != pickup.WeaponId) continue;
                        Display("weapon." + pickup.Id + "." + pickup.WeaponId, weapon.PickupPrefabAddress,
                            pickup.Position, pickup: true, groundWeapon: true);
                        break;
                    }

            retired.Clear();
            foreach (var item in objects)
                if (!wanted.Contains(item.Key)) retired.Add(item.Key);
            foreach (var key in retired)
            {
                int index = objects[key];
                var entry = entries[index];
                var instance = entry.Object;
                if (entry.Surfaces != null)
                {
                    arena.SetDefenseBuildingVisibility(entry.Surfaces, false);
                    blockersChanged = true;
                }
                instance.SetActive(false);
                Object.Destroy(instance);
                objects.Remove(key);
                int last = --entryCount;
                if (index != last)
                {
                    entries[index] = entries[last];
                    string movedId = entries[index].Id;
                    objects.Remove(movedId);
                    objects.Add(movedId, index);
                }
                entries[last] = null;
            }
            // 先提交遮挡变化，再用同一帧的视野刷新地面补给。
            if (blockersChanged) arena.TickSurvivorBuildingVisibility(0f);
            for (int i = 0; i < entryCount; i++)
            {
                var entry = entries[i];
                if (entry.IsPickup) entry.Object.SetActive(arena.IsSurvivorPointVisible(entry.Position));
            }
        }

        /// <summary>将屏幕坐标投影到据点战场的局部地面。</summary>
        internal bool TryProjectGround(Vector2 screen, out Vector2 position)
        {
            position = default;
            var camera = Camera.main;
            if (root == null || camera == null) return false;
            var ray = camera.ScreenPointToRay(screen);
            var ground = new Plane(root.up, root.position);
            if (!ground.Raycast(ray, out var distance)) return false;
            var local = root.InverseTransformPoint(ray.GetPoint(distance));
            position = new Vector2(local.x, local.z);
            return true;
        }

        /// <summary>显示光标所在的合法或冲突占地，共用 Prefab 材质和 Shader。</summary>
        internal void ShowPlacement(Vector2 position, Vector2 halfExtents, bool allowed)
        {
            if (root == null || !prefabs.TryGetValue(ResourceAddress.DefenseBuildPointPrefab, out var prefab) || prefab == null)
                return;
            if (placementPreview == null)
            {
                placementPreview = Object.Instantiate(prefab.gameObject, root, false).transform;
                placementPreview.name = "DefensePlacementPreview";
                placementRenderer = placementPreview.GetComponent<Renderer>();
                placementColor = new MaterialPropertyBlock();
            }
            placementPreview.localPosition = prefab.localPosition + new Vector3(position.x, .025f, position.y);
            SetFootprintSize(placementPreview, halfExtents);
            if (placementRenderer != null)
            {
                placementColor.SetColor(BaseColor, allowed ? new Color(.22f, .76f, .42f) : new Color(.88f, .28f, .23f));
                placementRenderer.SetPropertyBlock(placementColor);
            }
            placementPreview.gameObject.SetActive(true);
        }

        /// <summary>选址关闭或光标离开战场时隐藏轮廓。</summary>
        internal void HidePlacement()
        {
            if (placementPreview != null) placementPreview.gameObject.SetActive(false);
        }

        /// <summary>建造期间保留原有的地面占地标记。</summary>
        private void DisplayConstructionFootprint(string id, Vector2 position, Vector2 halfExtents)
        {
            var entry = Display(id, ResourceAddress.DefenseBuildPointPrefab, position);
            if (entry != null) SetFootprintSize(entry.Object.transform, halfExtents);
        }

        /// <summary>使用实际工期升高同一个建筑实例，完工后才注册视野遮挡。</summary>
        private void SyncBuilding(string id, string address, Vector2 position, byte quarterTurns,
            float remaining, int duration, int health, int maxHealth, bool hasTakenDamage)
        {
            var entry = Display(id, address, position, building: true, quarterTurns: quarterTurns);
            if (entry == null) return;
            var building = entry.Object.transform;
            if (remaining > 0f)
            {
                if (entry.Surfaces != null)
                {
                    arena.SetDefenseBuildingVisibility(entry.Surfaces, false);
                    entry.Surfaces = null;
                    blockersChanged = true;
                }
                float progress = duration > 0 ? Mathf.Clamp01(1f - remaining / duration) : 0f;
                float heightRatio = Mathf.Lerp(.06f, 1f, progress);
                var scale = entry.BuiltScale;
                scale.y *= heightRatio;
                building.localScale = scale;
                var localPosition = building.localPosition;
                localPosition.y = entry.BuiltY + (entry.BuiltScale.y - scale.y) * entry.BuildingBounds.min.y;
                building.localPosition = localPosition;
                entry.Health.SyncConstruction(progress, entry.BuildingBounds.max.y, heightRatio);
                return;
            }

            if (entry.Surfaces == null)
            {
                building.localScale = entry.BuiltScale;
                var localPosition = building.localPosition;
                localPosition.y = entry.BuiltY;
                building.localPosition = localPosition;
                entry.Surfaces = entry.Object.GetComponentsInChildren<SurvivorBuildingSurface>();
                arena.SetDefenseBuildingVisibility(entry.Surfaces, true);
                blockersChanged = true;
            }
            entry.Health.Sync(health, maxHealth, hasTakenDamage);
        }

        private static void SetFootprintSize(Transform transform, Vector2 halfExtents)
            => transform.localScale = new Vector3(halfExtents.x * 2f, transform.localScale.y, halfExtents.y * 2f);

        /// <summary>在镜头更新后统一让当前建筑的头顶血条朝向镜头。</summary>
        internal void FaceHealthBars()
        {
            if (root == null || objects.Count == 0) return;
            var camera = Camera.main;
            if (camera == null) return;
            var cameraTransform = camera.transform;
            for (int i = 0; i < entryCount; i++)
                entries[i].Health?.FaceCamera(cameraTransform);
        }

        /// <summary>结束本局时释放表现对象。</summary>
        internal void Stop()
        {
            loadGeneration++;
            pendingPrefabs = 0;
            LoadError = null;
            if (root != null)
            {
                for (int i = 0; i < entryCount; i++)
                    if (entries[i].Surfaces != null) arena.SetDefenseBuildingVisibility(entries[i].Surfaces, false);
                root.gameObject.SetActive(false);
                Object.Destroy(root.gameObject);
            }
            root = null;
            placementPreview = null;
            placementRenderer = null;
            placementColor = null;
            objects.Clear();
            for (int i = 0; i < entryCount; i++) entries[i] = null;
            entryCount = 0;
            prefabs.Clear();
            foreach (var handle in handles)
                if (handle.IsValid) loader.Release(handle);
            handles.Clear();
            loader = null;
            config = null;
            pickupAddress = null;
            arena = null;
        }

        /// <summary>按稳定身份获取或创建场内表现对象。</summary>
        private WorldEntry Display(string id, string address, Vector2 position,
            bool building = false, bool pickup = false, byte quarterTurns = 0, bool groundWeapon = false)
        {
            wanted.Add(id);
            if (objects.TryGetValue(id, out var index)) return entries[index];
            if (string.IsNullOrEmpty(address) || !prefabs.ContainsKey(address))
                return null;
            var prefab = prefabs[address];
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab.gameObject, root, false);
            go.name = id;
            go.transform.localPosition = prefab.localPosition + new Vector3(position.x, 0f, position.y);
            go.transform.localRotation = Quaternion.Euler(0f, 90f * quarterTurns, 0f) * prefab.localRotation;
            if (groundWeapon)
            {
                go.transform.localPosition = new Vector3(position.x, .18f, position.y);
                go.transform.localRotation = Quaternion.Euler(82f, 35f, 0f);
            }
            if (entryCount == entries.Length)
            {
                var expanded = new WorldEntry[entries.Length * 2];
                for (int i = 0; i < entryCount; i++) expanded[i] = entries[i];
                entries = expanded;
            }
            objects.Add(id, entryCount);
            var entry = new WorldEntry
            {
                Id = id, Object = go, IsPickup = pickup, Position = position
            };
            if (building)
            {
                entry.Health = FindHealth(go);
                entry.BuiltScale = go.transform.localScale;
                entry.BuiltY = go.transform.localPosition.y;
                entry.BuildingBounds = go.GetComponent<MeshFilter>().sharedMesh.bounds;
            }
            entries[entryCount++] = entry;
            return entry;
        }

        /// <summary>查找包含未激活子节点的建筑血条，只在创建或预加载时调用。</summary>
        private static DefenseBuildingHealthView FindHealth(GameObject go)
        {
            foreach (var component in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (component is DefenseBuildingHealthView health) return health;
            return null;
        }
    }
}
