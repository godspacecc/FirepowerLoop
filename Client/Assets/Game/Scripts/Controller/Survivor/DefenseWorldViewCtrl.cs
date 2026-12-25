using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>同步据点防守对象、建筑血条及其生命周期。</summary>
    internal sealed class DefenseWorldViewCtrl
    {
        private readonly Dictionary<string, (GameObject Object, DefenseBuildingHealthView Health)> objects = new();
        private readonly HashSet<string> wanted = new();
        private readonly List<string> retired = new();
        private Transform root;
        private DefenseConfigCatalogDefinition config;
        private string pickupAddress;
        private readonly Dictionary<string, Transform> prefabs = new();
        private readonly List<ResourceLoadHandle> handles = new();
        private IResourceLoader loader;
        private int loadGeneration;
        private int pendingPrefabs;

        internal bool IsReady => pendingPrefabs == 0 && LoadError == null;
        internal string LoadError { get; private set; }

        /// <summary>开始预加载据点表现，由开局流程统一等待资源完成。</summary>
        internal void Begin(Transform mapRoot, DefenseConfigCatalogDefinition catalog)
        {
            Stop();
            config = catalog ?? throw new System.ArgumentNullException(nameof(catalog));
            loader = ResourceLoader.Current;
            var addresses = new List<string> { ResourceAddress.DefenseBasePrefab, ResourceAddress.DefenseBuildPointPrefab };
            var buildingAddresses = new HashSet<string> { ResourceAddress.DefenseBasePrefab };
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
                        prefab.GetComponentInChildren<DefenseBuildingHealthView>(true)?.IsConfigured != true)
                        LoadError ??= "据点防守建筑 Prefab 缺少有效的血条：" + address;
                    else
                        prefabs[address] = prefab.transform;
                }));
            }
            root = new GameObject("DefenseWorld").transform;
            root.SetParent(mapRoot, false);
        }

        /// <summary>按稳定身份同步据点、固定点、设施和剩余物资。</summary>
        internal void Sync(DefenseRunModel run, DefenseFacilityModel facilities, DefenseSupplyModel supplies)
        {
            if (root == null) return;
            wanted.Clear();
            if (run.BaseHealth > 0)
                Display("base", ResourceAddress.DefenseBasePrefab, Vector2.zero)?.Sync(
                    run.BaseHealth, run.BaseMaxHealth, run.BaseHealth < run.BaseMaxHealth);
            foreach (var point in facilities.BuildPoints.Values)
            {
                Display("point." + point.PointId, ResourceAddress.DefenseBuildPointPrefab, point.Position);
                if (point.FacilityInstanceId == null ||
                    !facilities.Facilities.TryGetValue(point.FacilityInstanceId, out var facility) ||
                    facility.Health <= 0) continue;
                foreach (var definition in config.Facilities)
                {
                    if (definition.Id != facility.FacilityId) continue;
                    Display("facility." + facility.InstanceId, definition.PrefabAddress, point.Position)?.Sync(
                        facility.Health, facility.MaxHealth, facility.HasTakenDamage);
                    break;
                }
            }
            foreach (var pickup in supplies.PickupPositions)
                Display("pickup." + pickup.Key, pickupAddress, pickup.Value);

            retired.Clear();
            foreach (var item in objects)
                if (!wanted.Contains(item.Key)) retired.Add(item.Key);
            foreach (var key in retired)
            {
                var instance = objects[key].Object;
                instance.SetActive(false);
                Object.Destroy(instance);
                objects.Remove(key);
            }
        }

        /// <summary>在镜头更新后统一让当前建筑的头顶血条朝向镜头。</summary>
        internal void FaceHealthBars()
        {
            if (root == null || objects.Count == 0) return;
            var camera = Camera.main;
            if (camera == null) return;
            var cameraTransform = camera.transform;
            foreach (var instance in objects.Values)
                instance.Health?.FaceCamera(cameraTransform);
        }

        /// <summary>结束本局时释放表现对象。</summary>
        internal void Stop()
        {
            loadGeneration++;
            pendingPrefabs = 0;
            LoadError = null;
            if (root != null)
            {
                root.gameObject.SetActive(false);
                Object.Destroy(root.gameObject);
            }
            root = null;
            objects.Clear();
            prefabs.Clear();
            foreach (var handle in handles)
                if (handle.IsValid) loader.Release(handle);
            handles.Clear();
            loader = null;
            config = null;
            pickupAddress = null;
        }

        /// <summary>获取或创建场内对象，并返回其可选的建筑血条。</summary>
        private DefenseBuildingHealthView Display(string id, string address, Vector2 position)
        {
            wanted.Add(id);
            if (objects.TryGetValue(id, out var current)) return current.Health;
            if (string.IsNullOrEmpty(address) || !prefabs.TryGetValue(address, out var prefab) || prefab == null)
                return null;
            var go = Object.Instantiate(prefab.gameObject, root, false);
            go.name = id;
            go.transform.localPosition = prefab.localPosition + new Vector3(position.x, 0f, position.y);
            var health = go.GetComponentInChildren<DefenseBuildingHealthView>(true);
            objects.Add(id, (go, health));
            return health;
        }
    }
}
