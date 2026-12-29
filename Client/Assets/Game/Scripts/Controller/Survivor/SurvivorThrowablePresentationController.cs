using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者投掷物表现控制器，负责显示燃烧瓶、黏液瓶和它们产生的区域。</summary>
    public sealed class SurvivorThrowablePresentationController : ISurvivorThrowablePresentationPort, IDisposable
    {
        private const string SharedVisualAddress = "Prefabs/SceneObjects/Arcade/ArcadeObstacleVisualSet";
        private const int MaxBottleInstances = 2;
        private const int MaxZoneInstances = 4;
        private Transform combatRoot;
        private Transform molotovBottleTemplate;
        private SurvivorFireZoneVisual molotovZoneTemplate;
        private Transform slimeBottleTemplate;
        private SurvivorSlimeZoneVisual slimeZoneTemplate;
        private string molotovLoadError;
        private string slimeLoadError;
        private int loadGeneration;
        private ThrowableTemplateLoad load;
        private readonly Dictionary<int, GameObject> molotovBottles = new();
        private readonly Dictionary<int, SurvivorFireZoneVisual> molotovZones = new();
        private readonly Stack<GameObject> idleMolotovBottles = new();
        private readonly Stack<SurvivorFireZoneVisual> idleMolotovZones = new();
        private readonly Dictionary<int, GameObject> slimeBottles = new();
        private readonly Dictionary<int, SurvivorSlimeZoneVisual> slimeZones = new();
        private readonly Stack<GameObject> idleSlimeBottles = new();
        private readonly Stack<SurvivorSlimeZoneVisual> idleSlimeZones = new();

        /// <summary>投掷物表现资源加载状态，负责保存模板加载结果和等待操作。</summary>
        private sealed class ThrowableTemplateLoad
        {
            public int Generation;
            public bool Released;
            public ResourceLoadHandle Handle;
        }

        public bool IsSurvivorMolotovReady => combatRoot != null && molotovBottleTemplate != null &&
                                               molotovZoneTemplate != null && molotovZoneTemplate.IsValid;
        public string SurvivorMolotovLoadError => molotovLoadError;
        public bool IsSurvivorSlimeBottleReady => combatRoot != null && slimeBottleTemplate != null &&
                                                   slimeZoneTemplate != null && slimeZoneTemplate.IsValid;
        public string SurvivorSlimeBottleLoadError => slimeLoadError;

        /// <summary>启用本局表现并以独立租约准备两种投掷物模板。</summary>
        public void Begin(Transform combatRoot)
        {
            End();
            this.combatRoot = combatRoot;
            if (combatRoot != null) LoadTemplatesAsync().Forget();
        }

        /// <summary>加载源地址共享但状态独立；一个子模板损坏不覆盖另一种投掷物状态。</summary>
        private async UniTaskVoid LoadTemplatesAsync()
        {
            var state = new ThrowableTemplateLoad { Generation = ++loadGeneration };
            load = state;
            var expectedRoot = combatRoot;
            var completion = new UniTaskCompletionSource<GameObject>();
            try
            {
                state.Handle = ResourceLoader.LoadAssetAsync<GameObject>(SharedVisualAddress,
                    prefab => completion.TrySetResult(prefab));
                var prefab = await completion.Task;
                if (!IsCurrent(state, expectedRoot)) return;
                var content = prefab != null ? prefab.transform.Find("Content") : null;
                if (content == null)
                {
                    SetSharedLoadFailure("投掷物视觉资源加载失败：" + SharedVisualAddress);
                    return;
                }
                BindTemplates(content.Find("SurvivorMolotov"), content.Find("SurvivorSlimeBottle"));
                state.Released = false;
                load = state;
            }
            catch (Exception exception)
            {
                if (IsCurrent(state, expectedRoot))
                {
                    SetSharedLoadFailure("投掷物视觉资源加载失败：" + exception.Message);
                    Log.Error("[SurvivorThrowablePresentationController] " + exception.Message);
                }
            }
            finally
            {
                if (!state.Released && !ReferenceEquals(load, state)) ReleaseTemplateLoad(state);
                else if (!state.Released && (molotovLoadError != null || slimeLoadError != null) &&
                         molotovBottleTemplate == null && slimeBottleTemplate == null)
                {
                    ReleaseTemplateLoad(state);
                    if (ReferenceEquals(load, state)) load = null;
                }
            }
        }

        private bool IsCurrent(ThrowableTemplateLoad state, Transform expectedRoot) =>
            !state.Released && state.Generation == loadGeneration && ReferenceEquals(load, state) &&
            combatRoot != null && combatRoot == expectedRoot;

        /// <summary>逐个校验模板，只把各自的错误写入对应模块就绪状态。</summary>
        internal void BindTemplates(Transform molotov, Transform slime)
        {
            ClearMolotovVisuals();
            ClearSlimeBottleVisuals();
            molotovBottleTemplate = molotov != null ? molotov.Find("Bottle") : null;
            molotovZoneTemplate = molotov != null ? molotov.Find("FireZone")?.GetComponent<SurvivorFireZoneVisual>() : null;
            molotovLoadError = molotovBottleTemplate == null || molotovZoneTemplate == null || !molotovZoneTemplate.IsValid
                ? "燃烧弹瓶子或火区模板不完整"
                : null;
            slimeBottleTemplate = slime != null ? slime.Find("Bottle") : null;
            slimeZoneTemplate = slime != null ? slime.Find("SlimeZone")?.GetComponent<SurvivorSlimeZoneVisual>() : null;
            slimeLoadError = slimeBottleTemplate == null || slimeZoneTemplate == null || !slimeZoneTemplate.IsValid
                ? "粘液瓶瓶子或粘液区模板不完整"
                : null;
        }

        private void SetSharedLoadFailure(string message)
        {
            ClearMolotovVisuals();
            ClearSlimeBottleVisuals();
            molotovBottleTemplate = null;
            molotovZoneTemplate = null;
            slimeBottleTemplate = null;
            slimeZoneTemplate = null;
            molotovLoadError = "燃烧弹" + message;
            slimeLoadError = "粘液瓶" + message;
        }

        /// <summary>根据战斗状态显示燃烧瓶轨迹；特效数量上限不影响投掷或命中。</summary>
        public void SetSurvivorMolotov(int id, Vector2 position, float height, float rotation, bool active)
        {
            if (!active)
            {
                if (molotovBottles.TryGetValue(id, out var removed))
                {
                    molotovBottles.Remove(id);
                    if (removed == null) return;
                    removed.SetActive(false);
                    idleMolotovBottles.Push(removed);
                }
                return;
            }
            if (!IsSurvivorMolotovReady) return;
            if (!molotovBottles.TryGetValue(id, out var bottle))
            {
                if (molotovBottles.Count >= MaxBottleInstances) return;
                bottle = idleMolotovBottles.Count > 0 ? idleMolotovBottles.Pop() :
                    UnityEngine.Object.Instantiate(molotovBottleTemplate.gameObject, combatRoot);
                molotovBottles.Add(id, bottle);
                bottle.SetActive(true);
            }
            bottle.transform.localPosition = new Vector3(position.x, height, position.y);
            bottle.transform.localRotation = Quaternion.Euler(30 + rotation, 30, 30);
        }

        /// <summary>根据当前范围和持续时间显示火焰；暂停时不继续播放粒子。</summary>
        public void SetSurvivorFireZone(int id, Vector2 position, float radius, float age, bool active)
        {
            if (!active)
            {
                if (molotovZones.TryGetValue(id, out var removed))
                {
                    molotovZones.Remove(id);
                    if (removed == null) return;
                    if (!removed.IsValid) { DestroyObject(removed.gameObject); return; }
                    removed.ResetVisual();
                    removed.gameObject.SetActive(false);
                    idleMolotovZones.Push(removed);
                }
                return;
            }
            if (!IsSurvivorMolotovReady) return;
            if (!molotovZones.TryGetValue(id, out var zone))
            {
                if (molotovZones.Count >= MaxZoneInstances) return;
                zone = idleMolotovZones.Count > 0 ? idleMolotovZones.Pop() :
                    UnityEngine.Object.Instantiate(molotovZoneTemplate, combatRoot);
                molotovZones.Add(id, zone);
                zone.gameObject.SetActive(true);
                zone.ResetVisual();
            }
            zone.transform.localPosition = new Vector3(position.x, 0, position.y);
            zone.Sample(radius, age);
        }

        /// <summary>根据战斗状态显示粘液瓶轨迹；与燃烧瓶分别管理特效。</summary>
        public void SetSurvivorSlimeBottle(int id, Vector2 position, float height, float rotation, bool active)
        {
            if (!active)
            {
                if (slimeBottles.TryGetValue(id, out var removed))
                {
                    slimeBottles.Remove(id);
                    if (removed == null) return;
                    removed.SetActive(false);
                    idleSlimeBottles.Push(removed);
                }
                return;
            }
            if (!IsSurvivorSlimeBottleReady) return;
            if (!slimeBottles.TryGetValue(id, out var bottle))
            {
                if (slimeBottles.Count >= MaxBottleInstances) return;
                bottle = idleSlimeBottles.Count > 0 ? idleSlimeBottles.Pop() :
                    UnityEngine.Object.Instantiate(slimeBottleTemplate.gameObject, combatRoot);
                slimeBottles.Add(id, bottle);
                bottle.SetActive(true);
            }
            bottle.transform.localPosition = new Vector3(position.x, height, position.y);
            bottle.transform.localRotation = Quaternion.Euler(30 + rotation, 30, 30);
        }

        /// <summary>根据当前范围和持续时间显示粘液区域。</summary>
        public void SetSurvivorSlimeZone(int id, Vector2 position, float radius, float age, bool active)
        {
            if (!active)
            {
                if (slimeZones.TryGetValue(id, out var removed))
                {
                    slimeZones.Remove(id);
                    // 地图卸载可能已经销毁区域或其子对象，只回收仍可复用的特效。
                    if (removed == null) return;
                    if (!removed.IsValid) { DestroyObject(removed.gameObject); return; }
                    removed.ResetVisual();
                    removed.gameObject.SetActive(false);
                    idleSlimeZones.Push(removed);
                }
                return;
            }
            if (!IsSurvivorSlimeBottleReady) return;
            if (!slimeZones.TryGetValue(id, out var zone))
            {
                if (slimeZones.Count >= MaxZoneInstances) return;
                zone = idleSlimeZones.Count > 0 ? idleSlimeZones.Pop() :
                    UnityEngine.Object.Instantiate(slimeZoneTemplate, combatRoot);
                slimeZones.Add(id, zone);
                zone.gameObject.SetActive(true);
                zone.ResetVisual();
            }
            zone.transform.localPosition = new Vector3(position.x, 0, position.y);
            zone.Sample(radius, age);
        }

        /// <summary>清理燃烧瓶专属对象，不影响粘液瓶资源和状态。</summary>
        private void ClearMolotovVisuals()
        {
            foreach (var bottle in molotovBottles.Values) DestroyObject(bottle);
            foreach (var bottle in idleMolotovBottles) DestroyObject(bottle);
            foreach (var zone in molotovZones.Values) if (zone != null) DestroyObject(zone.gameObject);
            foreach (var zone in idleMolotovZones) if (zone != null) DestroyObject(zone.gameObject);
            molotovBottles.Clear(); idleMolotovBottles.Clear(); molotovZones.Clear(); idleMolotovZones.Clear();
        }

        /// <summary>清理粘液瓶专属对象，不影响燃烧瓶资源和状态。</summary>
        private void ClearSlimeBottleVisuals()
        {
            foreach (var bottle in slimeBottles.Values) DestroyObject(bottle);
            foreach (var bottle in idleSlimeBottles) DestroyObject(bottle);
            foreach (var zone in slimeZones.Values) if (zone != null) DestroyObject(zone.gameObject);
            foreach (var zone in idleSlimeZones) if (zone != null) DestroyObject(zone.gameObject);
            slimeBottles.Clear(); idleSlimeBottles.Clear(); slimeZones.Clear(); idleSlimeZones.Clear();
        }

        private static void ReleaseTemplateLoad(ThrowableTemplateLoad state)
        {
            if (state == null || state.Released) return;
            state.Released = true;
            if (state.Handle.IsValid) ResourceLoader.Release(state.Handle);
            state.Handle = ResourceLoadHandle.Empty;
        }

        /// <summary>退出本局时先清理特效，再释放加载的资源。</summary>
        public void End()
        {
            loadGeneration++;
            ClearMolotovVisuals();
            ClearSlimeBottleVisuals();
            ReleaseTemplateLoad(load);
            load = null;
            combatRoot = null;
            molotovBottleTemplate = slimeBottleTemplate = null;
            molotovZoneTemplate = null;
            slimeZoneTemplate = null;
            molotovLoadError = slimeLoadError = null;
        }

        private static void DestroyObject(UnityEngine.Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(value);
            else UnityEngine.Object.DestroyImmediate(value);
        }

        public void Dispose() => End();
    }
}
