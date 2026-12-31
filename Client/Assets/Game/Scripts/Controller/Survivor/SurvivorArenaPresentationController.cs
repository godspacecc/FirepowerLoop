using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者场地表现控制器，负责管理地图边界、镜头范围、建筑视线和昼夜表现。</summary>
    public sealed class SurvivorArenaPresentationController : ISurvivorArenaPresentationPort, IDisposable
    {
        private const string ObstacleVisualAddress = "Prefabs/SceneObjects/Arcade/ArcadeObstacleVisualSet";
        private const float ObstacleVisualBaseWidth = 1.6f;
        private const float ObstacleVisualBaseLength = 4f;
        private const double DayNightSeconds = SurvivorDayNightRules.CycleSeconds;
        private const float SightEyeHeight = 1.55f;
        // 移动端部分 GPU 可能裁掉运行时局部灯光，保留少量月光环境底值避免夜间完全黑屏。
        private static readonly Color NightAmbientFloor = new(.055f, .075f, .11f, 1f);
        private const float NightAmbientIntensityFloor = .22f;
        // 调整夜间压暗程度时改这里，值越小，最深夜越亮。仅用于场景光照，索敌仍使用原昼夜权重。
        // 当前值取自原 21:00 的夜晚权重，约为 85%。
        private const float MaximumNightLightingWeight = .8535534f;
        // 下面四组关键帧按正午、黄昏、午夜、黎明、次日正午排列。
        // 第三项是午夜的主光颜色、主光强度、仰角和天空补光强度，取自确认预览中的原 21:00。
        private static readonly Color[] LightColors = { new(1,.96f,.85f), new(1,.61f,.32f), new(.74f,.615f,.66f), new(1,.75f,.58f), new(1,.96f,.85f) };
        private static readonly float[] LightStrengths = { 1.5f,1.05f,.735f,.9f,1.5f };
        private static readonly float[] SunElevations = { 48f,20f,34f,48f,48f };
        private static readonly float[] SkyStrengths = { .4f,.4f,.325f,.4f,.4f };
        private readonly Plane[] spawnFrustumPlanes = new Plane[6];

        private readonly Dictionary<Light, bool> originalLights = new();
        private readonly Dictionary<Renderer, bool> baseArenaVisibility = new();
        private readonly List<Bounds> sightBlockers = new();
        private SurvivorVisibilityField visibilityField;
        private SurvivorBuildingSurface[] buildingSurfaces = Array.Empty<SurvivorBuildingSurface>();
        /// <summary>完工建筑在固定地图足迹之后登记，拆除时重建这一段。</summary>
        private readonly List<SurvivorBuildingSurface> defenseBuildingSurfaces = new();
        private int fixedSightBlockerCount;
        private GameObject root;
        private Transform mapRoot, baseArenaRoot;
        private Light sun, skyFill, previousSun;
        private bool ownsAmbient;
        private UnityEngine.Rendering.AmbientMode ambientMode;
        private Color ambientColor;
        private float ambientIntensity, reflectionIntensity, baseSun, baseSky, buildingSightRadius;
        private Vector2 buildingSightCenter;
        private int obstacleGeneration;
        private ObstacleLoad obstacleLoad;
        private int roundGeneration;
        private EnvironmentLoadState environmentLoad;
        private ArcadeRoundLayoutParameters activeLayout;
        private GameObject roundRoot, environmentRoot;
        private SurvivorWeatherViewCtrl weatherView;
        private bool requiresWeather;
        private string environmentAddress, roundLayoutError;
        private float arenaHalfWidth, arenaHalfHeight, playerRadius;
        private bool roundLayoutReady;

        public bool IsRoundLayoutReady => roundLayoutReady;
        public string RoundLayoutLoadError => roundLayoutError;
        internal Transform RuntimeRoot => root != null ? root.transform : null;

        /// <summary>标记本局环境准备时应包含天气预制体。</summary>
        public void SetWeatherRequired(bool required) => requiresWeather = required;

        /// <summary>在场地绑定真实天气预制体后呈现本局状态。</summary>
        public void RenderWeather(SurvivorWeatherModel state, Vector2 player, float radius, double elapsed, float seconds)
            => weatherView?.Render(state, player, radius, elapsed, seconds);

        public void SuspendWeather() => weatherView?.Suspend();
        public void ClearWeather() => weatherView?.Clear();

        /// <summary>创建场地专属根和无渲染边界；地图局部尺寸沿用规则配置。</summary>
        public void Begin(int arenaNumber, float arenaHalfWidth, float arenaHalfHeight,
            IReadOnlyList<ArcadeObstacleDefinition> obstacles, Transform mapRoot, Transform baseArenaRoot,
            ArcadeEarlyStageParameters earlyStage, float playerRadius, bool authoredMap = false)
        {
            End();
            if (mapRoot == null) throw new InvalidOperationException("正式地图动态根不可用");
            this.mapRoot = mapRoot;
            this.baseArenaRoot = baseArenaRoot;
            this.arenaHalfWidth = arenaHalfWidth;
            this.arenaHalfHeight = arenaHalfHeight;
            this.playerRadius = playerRadius;
            root = new GameObject("SurvivorArenaPresentation");
            root.transform.SetParent(mapRoot, false);
            if (!authoredMap)
                CreateArenaCollision(arenaNumber, arenaHalfWidth, arenaHalfHeight, obstacles, earlyStage != null);
        }

        /// <summary>地面、边界和建筑由生成场景提供。</summary>
        public void UseAuthoredMap(Transform mapContent, IReadOnlyList<Bounds> blockers)
        {
            ClearSurvivorBuildingVisibility();
            buildingSurfaces = mapContent.GetComponentsInChildren<SurvivorBuildingSurface>();
            foreach (var blocker in blockers) sightBlockers.Add(AtSightHeight(blocker));
            fixedSightBlockerCount = sightBlockers.Count;
            visibilityField = new SurvivorVisibilityField(sightBlockers);
            roundLayoutError = null;
            roundLayoutReady = true;
        }

        /// <summary>仅替换固定建筑遮挡，动态设施继续使用原有注册。</summary>
        public void RefreshAuthoredMapBlockers(Transform mapContent, IReadOnlyList<Bounds> blockers)
        {
            buildingSurfaces = mapContent.GetComponentsInChildren<SurvivorBuildingSurface>();
            sightBlockers.RemoveRange(0, fixedSightBlockerCount);
            sightBlockers.InsertRange(0, blockers.Select(AtSightHeight));
            fixedSightBlockerCount = blockers.Count;
            visibilityField?.InvalidateBlockers();
        }

        /// <summary>据点建筑按占地遮挡视线，低矮轮廓同样覆盖玩家眼高。</summary>
        private Bounds AtSightHeight(Bounds bounds)
        {
            var ground = mapRoot.TransformPoint(Vector3.zero).y;
            var center = bounds.center;
            bounds.Encapsulate(new Vector3(center.x, ground, center.z));
            bounds.Encapsulate(new Vector3(center.x, ground + (SightEyeHeight + .05f) * mapRoot.lossyScale.y, center.z));
            return bounds;
        }

        public void SetDefenseBuildingVisibility(IReadOnlyList<SurvivorBuildingSurface> surfaces, bool present)
        {
            if (visibilityField == null) return;
            foreach (var surface in surfaces)
            {
                if (present) defenseBuildingSurfaces.Add(surface);
                else defenseBuildingSurfaces.Remove(surface);
            }
            sightBlockers.RemoveRange(fixedSightBlockerCount, sightBlockers.Count - fixedSightBlockerCount);
            foreach (var building in defenseBuildingSurfaces) sightBlockers.Add(AtSightHeight(building.SightBounds));
            visibilityField.InvalidateBlockers();
        }

        public void SetRoundLayout(ArcadeRoundLayoutParameters layout)
        {
            if (string.IsNullOrWhiteSpace(environmentAddress))
            { roundLayoutError = "幸存者场地环境地址缺失"; roundLayoutReady = false; return; }
            if (layout == null) { roundLayoutError = "轮级布局配置缺失"; roundLayoutReady = false; return; }
            if (activeLayout?.Id == layout.Id && roundRoot != null && roundRoot.transform.parent == root?.transform &&
                (roundLayoutReady || environmentLoad != null && !environmentLoad.Released)) return;
            ReleaseSurvivorLayout(); activeLayout = layout;
            if (root == null) { roundLayoutError = "战斗动态根未准备"; return; }
            try
            {
                if (!layout.FitsArena(arenaHalfWidth, arenaHalfHeight, playerRadius))
                    throw new InvalidOperationException("轮级地图通路校验失败：" + layout.Id);
                roundRoot = new GameObject("RoundContent_" + layout.Id); roundRoot.transform.SetParent(root.transform, false);
                environmentRoot = new GameObject("Environment_" + layout.ThemeKey); environmentRoot.transform.SetParent(roundRoot.transform, false);
                roundLayoutReady = false; roundLayoutError = null;
                LoadSurvivorEnvironment(layout, roundGeneration).Forget();
            }
            catch (Exception e)
            {
                ReleaseSurvivorLayout(); activeLayout = layout; roundLayoutError = e.Message;
                Log.Error("[SurvivorArenaPresentationController] 幸存者场地准备失败：" + e.Message);
            }
        }

        public void SetSurvivorEnvironment(string address)
        {
            if (root == null || roundRoot != null || environmentLoad != null)
                throw new InvalidOperationException("幸存者场地必须在布局加载前指定");
            if (string.IsNullOrWhiteSpace(address)) throw new ArgumentException("幸存者场地地址缺失");
            environmentAddress = address;
        }

        private async UniTaskVoid LoadSurvivorEnvironment(ArcadeRoundLayoutParameters layout, int generation)
        {
            var state = new EnvironmentLoadState { Owner = root, Round = roundRoot };
            environmentLoad = state;
            var completion = new UniTaskCompletionSource<GameObject>();
            try
            {
                state.Handle = ResourceLoader.LoadAssetAsync<GameObject>(environmentAddress, prefab => completion.TrySetResult(prefab));
                var prefab = await completion.Task;
                if (!IsCurrentEnvironmentLoad(state, generation)) return;
                ValidateSurvivorEnvironment(prefab, layout);
                var instance = UnityEngine.Object.Instantiate(prefab, environmentRoot.transform, false);
                instance.name = "ConfirmedSurvivorEnvironment"; instance.SetActive(false);
                if (UsesFourRoundEnvironment(layout.ArenaConfigNumber))
                {
                    for (int round = 1; round <= 4; round++) instance.transform.Find("Round_" + round).gameObject.SetActive(round == layout.RoundNumber);
                    BuildSurvivorEntryMarkers(layout);
                }
                PrepareSurvivorBuildingVisibility(instance);
                if (requiresWeather) weatherView = instance.GetComponentInChildren<SurvivorWeatherViewCtrl>(true);
                instance.SetActive(true);
                roundLayoutReady = true; roundLayoutError = null;
                HideBaseArena(); HideEarlyStageBaseWalls();
            }
            catch (Exception e)
            {
                if (!IsCurrentEnvironmentLoad(state, generation)) return;
                roundLayoutReady = false; roundLayoutError = e.Message;
                ReleaseSurvivorLayoutRoot(); activeLayout = layout;
                Log.Error("[SurvivorArenaPresentationController] 已确认场地准备失败：" + e.Message);
            }
            finally
            {
                ReleaseEnvironmentLoad(state);
                if (ReferenceEquals(environmentLoad, state)) environmentLoad = null;
            }
        }

        private bool IsCurrentEnvironmentLoad(EnvironmentLoadState state, int generation) =>
            !state.Released && generation == roundGeneration && ReferenceEquals(environmentLoad, state) &&
            root != null && root == state.Owner && roundRoot != null && roundRoot == state.Round;

        private void ValidateSurvivorEnvironment(GameObject prefab, ArcadeRoundLayoutParameters layout)
        {
            if (prefab == null || prefab.GetComponentsInChildren<Renderer>(true).Length == 0 ||
                prefab.GetComponentsInChildren<Collider>(true).Length > 0 ||
                prefab.GetComponentsInChildren<MonoBehaviour>(true).Any(component =>
                    !(component is SurvivorBuildingSurface) && !(component is SurvivorWeatherViewCtrl)) ||
                prefab.GetComponentsInChildren<Animator>(true).Length > 0 ||
                prefab.GetComponentsInChildren<Renderer>(true).Any(renderer => renderer.sharedMaterials.Any(material => material == null || material.shader == null)))
                throw new InvalidOperationException("已确认场地环境资源不完整：" + environmentAddress);
            if (requiresWeather &&
                (prefab.GetComponentInChildren<SurvivorWeatherViewCtrl>(true) is not SurvivorWeatherViewCtrl weather || !weather.HasBindings))
                throw new InvalidOperationException("幸存者天气预制体缺少正式资源引用：" + environmentAddress);
            if (!UsesFourRoundEnvironment(layout.ArenaConfigNumber)) return;
            if (layout.RoundNumber < 1 || layout.RoundNumber > 4 || prefab.transform.childCount != 4)
                throw new InvalidOperationException("已采用场地四轮布局不完整");
            for (int round = 1; round <= 4; round++)
            {
                var variant = prefab.transform.Find("Round_" + round);
                if (variant == null || variant.GetComponentsInChildren<Renderer>(true).Length == 0)
                    throw new InvalidOperationException("已采用场地布局缺失：" + round);
            }
        }

        private void BuildSurvivorEntryMarkers(ArcadeRoundLayoutParameters layout)
        {
            int index = 0;
            foreach (var entry in layout.Entries)
            {
                var marker = GameObject.CreatePrimitive(PrimitiveType.Cube); marker.name = "Entry_" + index++;
                marker.transform.SetParent(environmentRoot.transform, false);
                marker.transform.localPosition = new Vector3(entry.X,.025f,entry.Y);
                marker.transform.localScale = new Vector3(1.6f,.06f,1.6f);
                marker.transform.localRotation = Quaternion.Euler(0,45,0);
                DestroyObject(marker.GetComponent<Collider>());
            }
        }

        private static bool UsesFourRoundEnvironment(int arena) => arena == 5 || arena == 7 || arena == 10 || arena == 20;

        private void ReleaseSurvivorLayout()
        {
            roundGeneration++; roundLayoutReady = false; roundLayoutError = null;
            var state = environmentLoad; environmentLoad = null; ReleaseEnvironmentLoad(state);
            ClearSurvivorBuildingVisibility(); RestoreEarlyStageBaseWalls();
            ReleaseSurvivorLayoutRoot(); activeLayout = null;
        }

        private void ReleaseSurvivorLayoutRoot()
        {
            ClearWeather();
            weatherView = null;
            DestroyObject(roundRoot);
            roundRoot = null;
            environmentRoot = null;
        }

        private static void ReleaseEnvironmentLoad(EnvironmentLoadState state)
        {
            if (state == null || state.Released) return;
            state.Released = true;
            if (state.Handle.IsValid) ResourceLoader.Release(state.Handle);
            state.Handle = ResourceLoadHandle.Empty;
        }

        /// <summary>地图环境加载状态，负责记录环境资源是否就绪。</summary>
        private sealed class EnvironmentLoadState
        { public GameObject Owner, Round; public bool Released; public ResourceLoadHandle Handle; }

        /// <summary>结束本局时恢复灯光和地图设置，并释放场地边界效果。</summary>
        public void End()
        {
            ReleaseDayNight();
            ReleaseSurvivorLayout();
            RestoreBaseArena();
            RestoreEarlyStageBaseWalls();
            obstacleGeneration++;
            ReleaseObstacleLoad(obstacleLoad);
            obstacleLoad = null;
            DestroyObject(root);
            root = null;
            mapRoot = baseArenaRoot = null;
            environmentAddress = null;
            requiresWeather = false;
            activeLayout = null;
            arenaHalfWidth = arenaHalfHeight = playerRadius = 0;
        }

        public void Dispose() => End();

        /// <summary>只读实际相机视锥；无相机时不裁掉敌人。</summary>
        public bool IsArenaSpawnHidden(Vector2 position, float radius) =>
            IsSpawnHiddenByCamera(Camera.main, mapRoot, position, radius, spawnFrustumPlanes);

        private static bool IsSpawnHiddenByCamera(Camera camera, Transform map, Vector2 position, float radius, Plane[] planes)
        {
            if (map == null || camera == null || !camera.isActiveAndEnabled || radius <= 0) return false;
            var projection = Matrix4x4.Scale(new Vector3(1f / 1.2f, 1f / 1.2f, 1)) * camera.projectionMatrix;
            GeometryUtility.CalculateFrustumPlanes(projection * camera.worldToCameraMatrix, planes);
            var center = map.TransformPoint(new Vector3(position.x, 1.5f, position.y));
            var a = map.TransformVector(new Vector3(radius, 0, 0));
            var b = map.TransformVector(new Vector3(0, 1.5f, 0));
            var c = map.TransformVector(new Vector3(0, 0, radius));
            var extents = new Vector3(Mathf.Abs(a.x)+Mathf.Abs(b.x)+Mathf.Abs(c.x), Mathf.Abs(a.y)+Mathf.Abs(b.y)+Mathf.Abs(c.y), Mathf.Abs(a.z)+Mathf.Abs(b.z)+Mathf.Abs(c.z));
            return !GeometryUtility.TestPlanesAABB(planes, new Bounds(center, extents * 2));
        }

        public bool IsArenaTargetVisible(Vector2 position)
        {
            var camera = Camera.main;
            if (mapRoot == null || camera == null || !camera.isActiveAndEnabled) return false;
            var point = camera.WorldToViewportPoint(mapRoot.TransformPoint(new Vector3(position.x, .8f, position.y)));
            return point.z >= camera.nearClipPlane && point.z <= camera.farClipPlane && point.x >= .05f && point.x <= .95f && point.y >= .05f && point.y <= .95f;
        }

        public bool TryGetSurvivorViewBounds(out Rect bounds)
        {
            bounds = default;
            var camera = Camera.main;
            if (mapRoot == null || camera == null || !camera.isActiveAndEnabled) return false;
            var plane = new Plane(mapRoot.up, mapRoot.position);
            Vector2 min = new(float.MaxValue, float.MaxValue), max = new(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                var ray = camera.ViewportPointToRay(new Vector3(i % 2, i / 2, 0));
                if (!plane.Raycast(ray, out float distance) || distance < 0) return false;
                var local = mapRoot.InverseTransformPoint(ray.GetPoint(distance));
                min = Vector2.Min(min, new Vector2(local.x, local.z)); max = Vector2.Max(max, new Vector2(local.x, local.z));
            }
            bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return true;
        }

        public bool TryScreenToArena(Vector2 screenPosition, out Vector2 position)
        {
            position = Vector2.zero;
            if (mapRoot == null || !Game.Interface.GetSystem<PlayerCameraSystem>().TryCreateAimRay(screenPosition, out var ray)) return false;
            var plane = new Plane(mapRoot.up, mapRoot.position);
            if (!plane.Raycast(ray, out var distance)) return false;
            var point = mapRoot.InverseTransformPoint(ray.GetPoint(distance));
            position = new Vector2(point.x, point.z);
            return true;
        }

        public bool IsSurvivorPointVisible(Vector2 position) => mapRoot == null || visibilityField == null ||
            visibilityField.IsVisible(mapRoot.TransformPoint(new Vector3(position.x, 0, position.y)));

        public void TickSurvivorBuildingVisibility(float deltaTime)
        {
            if (visibilityField == null || mapRoot == null || buildingSightRadius <= 0) return;
            var eye = mapRoot.TransformPoint(new Vector3(buildingSightCenter.x, SightEyeHeight, buildingSightCenter.y));
            var ground = mapRoot.TransformPoint(new Vector3(buildingSightCenter.x, 0, buildingSightCenter.y));
            visibilityField.Update(eye, buildingSightRadius, ground.y);
            foreach (var surface in buildingSurfaces)
            {
                UpdateBuildingSurface(surface, eye, deltaTime);
            }
            foreach (var surface in defenseBuildingSurfaces) UpdateBuildingSurface(surface, eye, deltaTime);
        }

        /// <summary>使用同一视野纹理更新地图和可建造建筑的透明度。</summary>
        private void UpdateBuildingSurface(SurvivorBuildingSurface surface, Vector3 eye, float deltaTime)
        {
            if (surface == null) return;
            if (surface.IsInRange(eye, buildingSightRadius)) surface.ApplyVisibility(visibilityField, deltaTime);
            else surface.Restore();
        }

        internal void PrepareSurvivorBuildingVisibility(GameObject environment)
        {
            ClearSurvivorBuildingVisibility();
            buildingSurfaces = environment.GetComponentsInChildren<SurvivorBuildingSurface>(true);
            if (buildingSurfaces.Length == 0) return;
            var footprints = environment.transform.Find("BlockingFootprints");
            if (footprints == null || footprints.childCount == 0) throw new InvalidOperationException("幸存者仓房缺少视野阻挡数据");
            sightBlockers.Clear();
            foreach (Transform footprint in footprints) sightBlockers.Add(new Bounds(footprint.position, footprint.lossyScale));
            fixedSightBlockerCount = sightBlockers.Count;
            visibilityField = new SurvivorVisibilityField(sightBlockers);
        }

        internal void ClearSurvivorBuildingVisibility()
        {
            foreach (var surface in buildingSurfaces) if (surface != null) surface.Restore();
            foreach (var surface in defenseBuildingSurfaces) if (surface != null) surface.Restore();
            defenseBuildingSurfaces.Clear();
            fixedSightBlockerCount = 0;
            buildingSurfaces = Array.Empty<SurvivorBuildingSurface>();
            visibilityField?.Dispose(); visibilityField = null; sightBlockers.Clear();
        }

        public void BeginSurvivorDayNight()
        {
            if (root == null) throw new InvalidOperationException("昼夜必须在战场创建后启动");
            if (sun != null) { SetSurvivorTime(0); return; }
            previousSun = RenderSettings.sun;
            ownsAmbient = true; ambientMode = RenderSettings.ambientMode; ambientColor = RenderSettings.ambientLight;
            ambientIntensity = RenderSettings.ambientIntensity; reflectionIntensity = RenderSettings.reflectionIntensity;
            foreach (var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type != LightType.Directional) continue;
                originalLights.Add(light, light.enabled); light.enabled = false;
            }
            sun = CreateLight("SurvivorSun", new Vector3(48,-45,0)); sun.shadows = LightShadows.Soft;
            skyFill = CreateLight("SurvivorSkyFill", new Vector3(55,135,0)); skyFill.color = new Color(.72f,.80f,1);
            RenderSettings.sun = sun; SetSurvivorTime(0);
        }

        private Light CreateLight(string name, Vector3 angles)
        {
            var child = new GameObject(name); child.transform.SetParent(root.transform, false); child.transform.rotation = Quaternion.Euler(angles);
            var light = child.AddComponent<Light>(); light.type = LightType.Directional; return light;
        }

        public void SetSurvivorTime(double elapsedSeconds)
        {
            if (sun == null || skyFill == null || double.IsNaN(elapsedSeconds) || double.IsInfinity(elapsedSeconds)) return;
            float phase = (float)((Math.Max(0, elapsedSeconds) % DayNightSeconds) / DayNightSeconds * 4);
            int segment = Mathf.Min(3, Mathf.FloorToInt(phase)); float blend = Mathf.SmoothStep(0, 1, phase - segment);
            sun.color = Color.Lerp(LightColors[segment], LightColors[segment+1], blend);
            baseSun = Mathf.Lerp(LightStrengths[segment], LightStrengths[segment+1], blend); sun.intensity = baseSun;
            sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(SunElevations[segment], SunElevations[segment+1], blend), -45, 0);
            baseSky = Mathf.Lerp(SkyStrengths[segment], SkyStrengths[segment+1], blend); skyFill.intensity = baseSky;
        }

        public void SetSurvivorVisibility(float night, float radius, Vector2 center)
        {
            if (float.IsNaN(night)||float.IsInfinity(night)||float.IsNaN(radius)||float.IsInfinity(radius)||radius<=0||float.IsNaN(center.x)||float.IsInfinity(center.x)||float.IsNaN(center.y)||float.IsInfinity(center.y)) return;
            buildingSightRadius = radius; buildingSightCenter = center;
            if (!ownsAmbient || sun == null) return;
            float lightingWeight = Mathf.Clamp01(night) * MaximumNightLightingWeight;
            sun.intensity = Mathf.Lerp(baseSun,.015f,lightingWeight);
            skyFill.intensity = Mathf.Lerp(baseSky,.005f,lightingWeight);
            RenderSettings.ambientMode = lightingWeight <= 0 ? ambientMode : UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.Lerp(ambientColor,NightAmbientFloor,lightingWeight);
            RenderSettings.ambientIntensity = Mathf.Lerp(ambientIntensity,NightAmbientIntensityFloor,lightingWeight);
            RenderSettings.reflectionIntensity = Mathf.Lerp(reflectionIntensity,0,lightingWeight);
        }

        private void ReleaseDayNight()
        {
            buildingSightRadius = 0;
            if (!ownsAmbient) return;
            ownsAmbient = false; RenderSettings.ambientMode = ambientMode; RenderSettings.ambientLight = ambientColor;
            RenderSettings.ambientIntensity = ambientIntensity; RenderSettings.reflectionIntensity = reflectionIntensity;
            if (RenderSettings.sun == sun) RenderSettings.sun = previousSun;
            foreach (var pair in originalLights) if (pair.Key != null) pair.Key.enabled = pair.Value;
            originalLights.Clear();
            DestroyLight(sun); DestroyLight(skyFill);
            sun = skyFill = previousSun = null;
        }

        private static void DestroyLight(Light light)
        { if (light == null) return; light.enabled = false; DestroyObject(light.gameObject); }

        internal void HideBaseArena()
        {
            if (baseArenaRoot == null || baseArenaVisibility.Count > 0) return;
            foreach (var renderer in baseArenaRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.name != "Ground" && renderer.name != "NorthBoundary" && renderer.name != "SouthBoundary" && renderer.name != "EastBoundary" && renderer.name != "WestBoundary") continue;
                baseArenaVisibility.Add(renderer, renderer.enabled); renderer.enabled = false;
            }
        }

        internal void RestoreBaseArena()
        { foreach (var pair in baseArenaVisibility) if (pair.Key != null) pair.Key.enabled = pair.Value; baseArenaVisibility.Clear(); }

        private readonly Dictionary<Collider, bool> earlyBaseWalls = new();
        internal void HideEarlyStageBaseWalls()
        {
            if (baseArenaRoot == null) return;
            foreach (var collider in baseArenaRoot.GetComponentsInChildren<Collider>(true))
            {
                if (root != null && collider.transform.IsChildOf(root.transform)) continue;
                if (collider.name != "NorthBoundary" && collider.name != "SouthBoundary" && collider.name != "EastBoundary" && collider.name != "WestBoundary") continue;
                if (!earlyBaseWalls.ContainsKey(collider)) earlyBaseWalls.Add(collider, collider.enabled);
                collider.enabled = false;
            }
        }

        internal void RestoreEarlyStageBaseWalls()
        { foreach (var pair in earlyBaseWalls) if (pair.Key != null) pair.Key.enabled = pair.Value; earlyBaseWalls.Clear(); }

        private void CreateArenaCollision(int arenaNumber, float halfWidth, float halfHeight,
            IReadOnlyList<ArcadeObstacleDefinition> obstacles, bool hasEarlyStage)
        {
            const float wallThickness = .5f, wallHeight = 2f;
            if (hasEarlyStage) CreateBoundary("EarlyStageGround", new Vector3(0,-.15f,0), new Vector3(halfWidth*2,.3f,halfHeight*2));
            CreateBoundary("NorthBoundary", new Vector3(0,wallHeight*.5f,halfHeight+wallThickness*.5f), new Vector3(halfWidth*2+wallThickness*2,wallHeight,wallThickness));
            CreateBoundary("SouthBoundary", new Vector3(0,wallHeight*.5f,-halfHeight-wallThickness*.5f), new Vector3(halfWidth*2+wallThickness*2,wallHeight,wallThickness));
            CreateBoundary("EastBoundary", new Vector3(halfWidth+wallThickness*.5f,wallHeight*.5f,0), new Vector3(wallThickness,wallHeight,halfHeight*2));
            CreateBoundary("WestBoundary", new Vector3(-halfWidth-wallThickness*.5f,wallHeight*.5f,0), new Vector3(wallThickness,wallHeight,halfHeight*2));
            if (obstacles == null || obstacles.Count == 0) return;
            var placements = new List<ObstaclePlacement>(obstacles.Count);
            for (int index = 0; index < obstacles.Count; index++)
            {
                var definition = obstacles[index]; var obstacle = new GameObject($"Obstacle_{index+1}", typeof(BoxCollider));
                obstacle.transform.SetParent(root.transform, false); obstacle.transform.localPosition = new Vector3(definition.Center.x,0,definition.Center.y);
                var size = new Vector3(definition.HalfExtents.x*2,1.4f,definition.HalfExtents.y*2);
                var collider = obstacle.GetComponent<BoxCollider>(); collider.center = new Vector3(0,size.y*.5f,0); collider.size = size;
                placements.Add(new ObstaclePlacement(obstacle.transform,size.x,size.z,index));
            }
            // 早期场地由环境预制件提供外观，实体碰撞仍按布局障碍创建。
            if (!hasEarlyStage) LoadObstacleVisuals(arenaNumber, placements, ++obstacleGeneration).Forget();
        }

        private async UniTaskVoid LoadObstacleVisuals(int arena, IReadOnlyList<ObstaclePlacement> placements, int generation)
        {
            var state = new ObstacleLoad(); obstacleLoad = state; var completion = new UniTaskCompletionSource<GameObject>();
            try
            {
                state.Handle = ResourceLoader.LoadAssetAsync<GameObject>(ObstacleVisualAddress, prefab => completion.TrySetResult(prefab));
                var prefab = await completion.Task;
                if (state.Released || generation != obstacleGeneration || !ReferenceEquals(obstacleLoad,state) || root == null) return;
                if (!ValidateObstacleVisualPrefab(prefab, out var error)) throw new InvalidOperationException(error);
                foreach (var placement in placements)
                {
                    if (placement.Parent == null) continue;
                    int variant = (arena - 1 + placement.Index * 2) % 4;
                    var visual = new GameObject("Visual"); visual.transform.SetParent(placement.Parent,false);
                    UnityEngine.Object.Instantiate(prefab.transform.GetChild(variant).gameObject,visual.transform,false).SetActive(true);
                    FitObstacleVisual(visual.transform,placement.Width,placement.Length);
                }
            }
            catch (Exception e) { if (!state.Released) Log.Error($"[SurvivorArenaPresentationController] 障碍视觉加载失败：{e.Message}"); }
            finally { ReleaseObstacleLoad(state); if (ReferenceEquals(obstacleLoad,state)) obstacleLoad = null; }
        }

        private static bool ValidateObstacleVisualPrefab(GameObject prefab, out string error)
        {
            error = null;
            if (prefab == null) { error = $"障碍视觉 Prefab 加载失败：{ObstacleVisualAddress}"; return false; }
            if (prefab.transform.childCount < 4 || Enumerable.Range(0,4).Any(i=>prefab.transform.GetChild(i).GetComponentsInChildren<MeshRenderer>(true).Length==0) ||
                Enumerable.Range(4,prefab.transform.childCount-4).Any(i=>prefab.transform.GetChild(i).name!="Crate"&&prefab.transform.GetChild(i).name!="ArmorPlate"&&prefab.transform.GetChild(i).name!="Content"))
            { error = $"障碍视觉 Prefab 必须包含四套有效组合：{ObstacleVisualAddress}"; return false; }
            if (prefab.GetComponentsInChildren<Collider>(true).Length > 0) { error = $"障碍视觉 Prefab 不得携带碰撞体：{ObstacleVisualAddress}"; return false; }
            return true;
        }

        private static void FitObstacleVisual(Transform visual,float width,float length)
        {
            bool horizontal=width>length; visual.localPosition=Vector3.zero; visual.localRotation=horizontal?Quaternion.Euler(0,90,0):Quaternion.identity;
            visual.localScale=horizontal?new Vector3(length/ObstacleVisualBaseWidth,1,width/ObstacleVisualBaseLength):new Vector3(width/ObstacleVisualBaseWidth,1,length/ObstacleVisualBaseLength);
        }

        private void CreateBoundary(string name,Vector3 position,Vector3 size)
        {
            var boundary=new GameObject(name,typeof(BoxCollider)); boundary.transform.SetParent(root.transform,false);
            boundary.transform.localPosition=position; boundary.GetComponent<BoxCollider>().size=size;
        }

        private static void ReleaseObstacleLoad(ObstacleLoad state)
        { if (state==null||state.Released)return; state.Released=true; if(state.Handle.IsValid)ResourceLoader.Release(state.Handle); state.Handle=ResourceLoadHandle.Empty; }
        private static void DestroyObject(UnityEngine.Object value)
        { if(value==null)return; if(Application.isPlaying)UnityEngine.Object.Destroy(value); else UnityEngine.Object.DestroyImmediate(value); }
        /// <summary>地图障碍资源加载状态，负责记录障碍物实例和加载状态。</summary>
        private sealed class ObstacleLoad { public bool Released; public ResourceLoadHandle Handle; }
        private readonly struct ObstaclePlacement
        {
            public ObstaclePlacement(Transform parent,float width,float length,int index){Parent=parent;Width=width;Length=length;Index=index;}
            public Transform Parent{get;} public float Width{get;} public float Length{get;} public int Index{get;}
        }
    }
}
