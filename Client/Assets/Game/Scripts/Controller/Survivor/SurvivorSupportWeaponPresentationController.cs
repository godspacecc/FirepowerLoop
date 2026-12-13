using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者支援武器表现控制器，负责显示支援武器、无人机和导弹。</summary>
    public sealed class SurvivorSupportWeaponPresentationController : ISurvivorSupportWeaponPresentationPort,
        IDisposable
    {
        private const float ShieldBlockFlashSeconds = .3f;
        private const string SharedVisualAddress = "Prefabs/SceneObjects/Arcade/ArcadeObstacleVisualSet";
        private Transform combatRoot;
        private Transform missileTemplate;
        private Transform missileInstance;
        private Transform missileBody;
        private Transform missileRing;
        private readonly Dictionary<string, EffectVisualEntry> effectVisuals = new(StringComparer.Ordinal);
        private readonly List<string> staleEffectVisualKeys = new();
        private int effectSyncRevision;
        private int missileTemplateGeneration;
        private MissileTemplateLoad missileTemplateLoad;

        /// <summary>导弹表现资源加载状态，负责保存模板加载结果和等待操作。</summary>
        private sealed class MissileTemplateLoad
        {
            public int Generation;
            public bool Released;
            public ResourceLoadHandle Handle;
        }

        /// <summary>支援武器效果记录，负责关联效果身份和临时表现对象。</summary>
        private sealed class EffectVisualEntry
        {
            public bool NozzleEnabled;
            public bool NozzleEmitting;
            public bool FlameStarted;
            public GameObject Nozzle;
            public ParticleSystem NozzleFlame;
            public string Key;
            public string DisplayName;
            public string Address;
            public int LastSeenRevision;
            public Vector3 LocalPosition;
            public Quaternion LocalRotation = Quaternion.identity;
            public bool HasShotDirection;
            public float ShieldFlashRemaining;
            public int DronePowerTier = 1;
            public bool Released;
            public ResourceLoadHandle Handle;
            public GameObject Instance;
        }

        /// <summary>开始本场资源所有权；导弹模板由同地址 Content 资源租约暂时借用。</summary>
        public void Begin(Transform combatRoot)
        {
            End();
            this.combatRoot = combatRoot;
            if (combatRoot != null) LoadMissileTemplateAsync().Forget();
        }

        /// <summary>导弹警戒与落下共享一份视觉实例，不创建伤害或命中逻辑。</summary>
        internal void BindTemplates(Transform missileTemplate)
        {
            ClearMissileVisual();
            this.missileTemplate = missileTemplate;
        }

        /// <summary>释放当前内容模板对应的导弹实例，不影响强化与无人机的独立租约。</summary>
        internal void ClearTemplates() => BindTemplates(null);

        /// <summary>独立加载可选导弹外观；导弹资源失败不影响无人机或强化视觉。</summary>
        private async UniTaskVoid LoadMissileTemplateAsync()
        {
            var state = new MissileTemplateLoad { Generation = ++missileTemplateGeneration };
            missileTemplateLoad = state;
            var expectedRoot = combatRoot;
            bool retain = false;
            var completion = new UniTaskCompletionSource<GameObject>();
            try
            {
                state.Handle = ResourceLoader.LoadAssetAsync<GameObject>(SharedVisualAddress,
                    prefab => completion.TrySetResult(prefab));
                var prefab = await completion.Task;
                if (!IsCurrentMissileLoad(state, expectedRoot)) return;
                var template = prefab != null ? prefab.transform.Find("Content/MissileStrike") : null;
                if (template == null || template.Find("Body") == null ||
                    template.Find("Warning")?.GetComponent<LineRenderer>() == null)
                {
                    Log.Error("[SurvivorSupportWeaponPresentationController] 导弹视觉模板不完整：" + SharedVisualAddress);
                    return;
                }
                BindTemplates(template);
                retain = true;
            }
            catch (Exception exception)
            {
                if (IsCurrentMissileLoad(state, expectedRoot))
                    Log.Error("[SurvivorSupportWeaponPresentationController] 导弹视觉加载失败：" + exception.Message);
            }
            finally
            {
                if (!retain)
                {
                    ReleaseMissileTemplate(state);
                    if (ReferenceEquals(missileTemplateLoad, state)) missileTemplateLoad = null;
                }
                else if (!ReferenceEquals(missileTemplateLoad, state)) ReleaseMissileTemplate(state);
            }
        }

        private bool IsCurrentMissileLoad(MissileTemplateLoad state, Transform expectedRoot) =>
            !state.Released && state.Generation == missileTemplateGeneration &&
            ReferenceEquals(missileTemplateLoad, state) && combatRoot != null && combatRoot == expectedRoot;

        private static void ReleaseMissileTemplate(MissileTemplateLoad state)
        {
            if (state == null || state.Released) return;
            state.Released = true;
            if (state.Handle.IsValid) ResourceLoader.Release(state.Handle);
            state.Handle = ResourceLoadHandle.Empty;
        }

        /// <summary>按权威快照显示预警圈和弹体下落。</summary>
        public void SetMissileStrike(Vector2 point, float radius, float age, bool active)
        {
            if (!active)
            {
                if (missileInstance != null) missileInstance.gameObject.SetActive(false);
                return;
            }
            if (combatRoot == null || missileTemplate == null) return;
            if (missileInstance == null)
            {
                missileInstance = UnityEngine.Object.Instantiate(missileTemplate, combatRoot);
                missileRing = missileInstance.Find("Warning");
                missileBody = missileInstance.Find("Body");
            }
            missileInstance.localPosition = new Vector3(point.x, 0, point.y);
            missileInstance.gameObject.SetActive(true);
            missileRing.localScale = new Vector3(radius, 1, radius);
            bool descending = age >= SurvivorSystem.MissileWarningSeconds;
            missileBody.gameObject.SetActive(descending);
            if (descending)
            {
                float progress = Mathf.Clamp01((age - SurvivorSystem.MissileWarningSeconds) /
                                               SurvivorSystem.MissileDescentSeconds);
                missileBody.localPosition = Vector3.up * (.15f + 6f * (1f - Mathf.Pow(progress, 1.5f)));
            }
        }

        /// <summary>开始一次完整强化投影，标记本次缺席的实例供 EndEffectSync 回收。</summary>
        public void BeginEffectSync()
        {
            effectSyncRevision++;
            if (effectSyncRevision != 0) return;
            effectSyncRevision = 1;
            foreach (EffectVisualEntry entry in effectVisuals.Values) entry.LastSeenRevision = 0;
        }

        /// <summary>按玩家身份隔离同类无人机视觉，过期阶段只释放对应实例和句柄。</summary>
        public void SetDrone(long ownerPlayerId, ArcadePowerupDefinition definition, Vector2 position,
            Vector2 direction, int phase, int powerTier)
            => SetDroneUnit(ownerPlayerId, 0, definition, position, direction, phase, powerTier);

        /// <summary>主机与副机使用独立视觉身份，不改变规则层无人机数量。</summary>
        public void SetDroneUnit(long ownerPlayerId, int unitIndex, ArcadePowerupDefinition definition,
            Vector2 position, Vector2 direction, int phase, int powerTier)
        {
            if (unitIndex < 0 || unitIndex > 1) return;
            string key = $"powerup:{ownerPlayerId}:{(int)definition.Behavior}" + (unitIndex == 0 ? "" : ":1");
            if (phase == (int)ArcadeDronePhase.Expired) { ReleaseEffectVisual(key); return; }
            bool exploded = phase == (int)ArcadeDronePhase.Exploding;
            string address = definition.ActiveVisualPrefabAddress;
            if (exploded && !ResourceAddress.TryFromFileName(ResourceAddressKind.SceneObjectPrefab,
                    "ArcadeDroneExplosion", false, out address, out _)) return;
            SetEffectVisual(key, definition.Id, address, position,
                exploded ? new Vector3(0, .8f, 0) : definition.VisualOffset);
            if (!effectVisuals.TryGetValue(key, out var entry)) return;
            entry.DisplayName = definition.Id;
            entry.DronePowerTier = Mathf.Clamp(powerTier, 1, 3);
            if (!exploded && direction.sqrMagnitude > .000001f)
            {
                entry.LocalRotation = Quaternion.LookRotation(new Vector3(direction.x, 0, direction.y));
                entry.HasShotDirection = true;
            }
            if (entry.Instance == null) return;
            if (entry.HasShotDirection) entry.Instance.transform.localRotation = entry.LocalRotation;
            if (!exploded) ApplyDroneAppearance(entry);
        }

        /// <summary>改装与喷火状态分别投影；喷嘴粒子只由战斗快照显式采样。</summary>
        public void SetDroneFlame(bool upgraded, Vector2 position, Vector2 direction, bool emitting, float deltaTime)
        {
            var key = "powerup:1:" + (int)global::ArcadePowerupBehavior.Drone;
            if (!effectVisuals.TryGetValue(key, out var entry)) return;
            entry.NozzleEnabled = upgraded;
            entry.NozzleEmitting = upgraded && emitting;
            if (entry.Instance != null && entry.Nozzle == null) BindDroneNozzle(entry);
            SampleDroneNozzle(entry, deltaTime);
        }

        /// <summary>按配置地址创建或更新一个强化表现；地址变化时释放旧租约。</summary>
        public void SetPowerup(ArcadePowerupDefinition definition, Vector2 anchorPosition)
            => SetPowerup(0, definition, anchorPosition);

        public void SetPowerup(long ownerPlayerId, ArcadePowerupDefinition definition, Vector2 anchorPosition)
            => SetEffectVisual($"powerup:{ownerPlayerId}:{(int)definition.Behavior}", definition.Id,
                definition.ActiveVisualPrefabAddress, anchorPosition, definition.VisualOffset);

        public void SetPowerup(ArcadePowerupDefinition definition, Vector2 anchorPosition, Vector2 shotDirection)
            => SetPowerup(0, definition, anchorPosition, shotDirection);

        /// <summary>保存哨塔与战斗鸡最后一次真实开火方向。</summary>
        public void SetPowerup(long ownerPlayerId, ArcadePowerupDefinition definition, Vector2 anchorPosition,
            Vector2 shotDirection)
        {
            SetPowerup(ownerPlayerId, definition, anchorPosition);
            if ((definition.Behavior != global::ArcadePowerupBehavior.Sentry &&
                 definition.Behavior != global::ArcadePowerupBehavior.Chicken) ||
                shotDirection.sqrMagnitude < .000001f) return;
            var key = $"powerup:{ownerPlayerId}:{(int)definition.Behavior}";
            if (!effectVisuals.TryGetValue(key, out EffectVisualEntry entry)) return;
            entry.LocalRotation = Quaternion.LookRotation(new Vector3(shotDirection.x, 0, shotDirection.y));
            entry.HasShotDirection = true;
            if (entry.Instance != null) entry.Instance.transform.localRotation = entry.LocalRotation;
        }

        /// <summary>按玩家身份维护独立支援武器视觉。</summary>
        public void SetSupport(ArcadeSupportVisualDefinition definition, Vector2 playerPosition)
            => SetSupport(0, definition, playerPosition);

        public void SetSupport(long ownerPlayerId, ArcadeSupportVisualDefinition definition, Vector2 playerPosition)
            => SetEffectVisual($"support:{ownerPlayerId}", definition.ProductId, definition.ActiveVisualPrefabAddress,
                playerPosition, definition.VisualOffset);

        /// <summary>护盾耗尽当帧保留短闪光，再由显式表现帧回收。</summary>
        public void PlayShieldBlock(long ownerPlayerId, Vector2 anchorPosition)
        {
            var key = "powerup:" + ownerPlayerId + ":" + (int)global::ArcadePowerupBehavior.Shield;
            if (!effectVisuals.TryGetValue(key, out EffectVisualEntry entry)) return;
            entry.ShieldFlashRemaining = ShieldBlockFlashSeconds;
            entry.LocalPosition = new Vector3(anchorPosition.x, entry.LocalPosition.y, anchorPosition.y);
            if (entry.Instance == null) return;
            entry.Instance.transform.localPosition = entry.LocalPosition;
            ApplyShieldFlash(entry);
        }

        /// <summary>同帧未同步的强化在闪光结束后回收。</summary>
        public void EndEffectSync()
        {
            staleEffectVisualKeys.Clear();
            foreach (var pair in effectVisuals)
                if (pair.Value.LastSeenRevision != effectSyncRevision && pair.Value.ShieldFlashRemaining <= 0)
                    staleEffectVisualKeys.Add(pair.Key);
            foreach (string key in staleEffectVisualKeys) ReleaseEffectVisual(key);
            staleEffectVisualKeys.Clear();
        }

        /// <summary>唯一幸存者反馈帧推进护盾闪光与异步无人机喷火粒子。</summary>
        internal void TickFeedback(float deltaTime)
        {
            float step = Mathf.Max(0, deltaTime);
            foreach (EffectVisualEntry entry in effectVisuals.Values)
            {
                if (entry.ShieldFlashRemaining <= 0) continue;
                entry.ShieldFlashRemaining = Mathf.Max(0, entry.ShieldFlashRemaining - step);
                ApplyShieldFlash(entry);
            }
        }

        /// <summary>离场销毁导弹和全部动态视觉并释放各自的资源句柄。</summary>
        public void End()
        {
            missileTemplateGeneration++;
            ClearMissileVisual();
            ReleaseMissileTemplate(missileTemplateLoad);
            missileTemplateLoad = null;
            ReleaseAllEffectVisuals();
            combatRoot = null;
            effectSyncRevision = 0;
        }

        private void SetEffectVisual(string key, string displayName, string address, Vector2 anchorPosition,
            Vector3 offset)
        {
            if (combatRoot == null || string.IsNullOrWhiteSpace(address)) { ReleaseEffectVisual(key); return; }
            if (!effectVisuals.TryGetValue(key, out EffectVisualEntry entry) ||
                !string.Equals(entry.Address, address, StringComparison.Ordinal))
            {
                ReleaseEffectVisual(key);
                entry = new EffectVisualEntry { Key = key, DisplayName = displayName, Address = address };
                effectVisuals.Add(key, entry);
                LoadEffectVisualAsync(entry).Forget();
            }
            entry.DisplayName = displayName;
            entry.LastSeenRevision = effectSyncRevision;
            entry.LocalPosition = new Vector3(anchorPosition.x + offset.x, offset.y, anchorPosition.y + offset.z);
            if (entry.Instance != null) entry.Instance.transform.localPosition = entry.LocalPosition;
        }

        private async UniTaskVoid LoadEffectVisualAsync(EffectVisualEntry entry)
        {
            var completion = new UniTaskCompletionSource<GameObject>();
            GameObject prefab;
            try
            {
                entry.Handle = ResourceLoader.LoadAssetAsync<GameObject>(entry.Address,
                    asset => completion.TrySetResult(asset));
                prefab = await completion.Task;
            }
            catch (Exception exception)
            {
                if (!entry.Released) Log.Error($"[SurvivorSupportWeaponPresentationController] 强化视觉加载异常：{entry.Address} / {exception.Message}");
                ReleaseEffectVisual(entry);
                return;
            }
            if (entry.Released || combatRoot == null || !effectVisuals.TryGetValue(entry.Key, out var current) ||
                !ReferenceEquals(current, entry)) return;
            if (!ValidateEffectVisualPrefab(prefab, entry.Address, out string error))
            {
                Log.Error($"[SurvivorSupportWeaponPresentationController] {error}");
                ReleaseEffectVisual(entry);
                return;
            }
            try
            {
                entry.Instance = UnityEngine.Object.Instantiate(prefab, combatRoot, false);
                entry.Instance.name = $"Effect_{entry.DisplayName}";
                entry.Instance.transform.localPosition = entry.LocalPosition;
                if (entry.HasShotDirection) entry.Instance.transform.localRotation = entry.LocalRotation;
                if (entry.DisplayName == "survivor.drone") BindDroneNozzle(entry);
                if (entry.DronePowerTier > 1) ApplyDroneAppearance(entry);
                if (entry.ShieldFlashRemaining > 0) ApplyShieldFlash(entry);
            }
            catch (Exception exception)
            {
                Log.Error($"[SurvivorSupportWeaponPresentationController] 强化视觉实例化失败：{entry.Address} / {exception.Message}");
                ReleaseEffectVisual(entry);
            }
        }

        private static bool ValidateEffectVisualPrefab(GameObject prefab, string address, out string error)
        {
            if (prefab == null || prefab.GetComponentsInChildren<Renderer>(true).Length == 0)
            { error = $"强化视觉 Prefab 缺少 Renderer：{address}"; return false; }
            if (prefab.GetComponentsInChildren<Collider>(true).Length > 0)
            { error = $"强化视觉 Prefab 不得携带碰撞体：{address}"; return false; }
            error = null;
            return true;
        }

        private void ReleaseEffectVisual(string key)
        {
            if (effectVisuals.TryGetValue(key, out var entry)) ReleaseEffectVisual(entry);
        }

        private void ReleaseEffectVisual(EffectVisualEntry entry)
        {
            if (entry == null || entry.Released) return;
            if (effectVisuals.TryGetValue(entry.Key, out var current) && ReferenceEquals(current, entry))
                effectVisuals.Remove(entry.Key);
            entry.Released = true;
            DestroyObject(entry.Instance);
            entry.Instance = null;
            if (entry.Handle.IsValid) ResourceLoader.Release(entry.Handle);
            entry.Handle = ResourceLoadHandle.Empty;
        }

        private void ReleaseAllEffectVisuals()
        {
            staleEffectVisualKeys.Clear();
            staleEffectVisualKeys.AddRange(effectVisuals.Keys);
            foreach (string key in staleEffectVisualKeys) ReleaseEffectVisual(key);
            staleEffectVisualKeys.Clear();
        }

        private void BindDroneNozzle(EffectVisualEntry entry)
        {
            if (entry.DisplayName != "survivor.drone") return;
            entry.Nozzle = entry.Instance.transform.Find("FlameRetrofit")?.gameObject;
            entry.NozzleFlame = entry.Nozzle?.GetComponentInChildren<ParticleSystem>(true);
            if (entry.NozzleFlame == null) throw new InvalidOperationException("幸存者无人机缺少喷火改装组件");
            SampleDroneNozzle(entry, 0);
        }

        private static void SampleDroneNozzle(EffectVisualEntry entry, float deltaTime)
        {
            if (entry.Nozzle == null) return;
            if (entry.Nozzle.activeSelf != entry.NozzleEnabled) entry.Nozzle.SetActive(entry.NozzleEnabled);
            if (!entry.NozzleEmitting)
            {
                if (entry.FlameStarted) entry.NozzleFlame.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                entry.FlameStarted = false;
                return;
            }
            entry.NozzleFlame.Simulate(Mathf.Max(0, deltaTime), false, !entry.FlameStarted, false);
            entry.FlameStarted = true;
        }

        private static void ApplyDroneAppearance(EffectVisualEntry entry)
        {
            if (entry.Instance == null) return;
            foreach (var renderer in entry.Instance.GetComponentsInChildren<Renderer>(true))
            {
                if (entry.DronePowerTier <= 1) { renderer.SetPropertyBlock(null); continue; }
                var block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);
                Color tint = entry.DronePowerTier == 2 ? new Color(1, .2f, .15f) : new Color(.7f, .15f, 1);
                block.SetColor("_BaseColor", Color.Lerp(Color.white, tint, .55f));
                renderer.SetPropertyBlock(block);
            }
        }

        private static void ApplyShieldFlash(EffectVisualEntry entry)
        {
            if (entry.Instance == null) return;
            float strength = Mathf.Clamp01(entry.ShieldFlashRemaining / ShieldBlockFlashSeconds);
            entry.Instance.transform.localScale = Vector3.one * (1f + .12f * strength);
            var block = new MaterialPropertyBlock();
            if (strength > 0) block.SetColor("_BaseColor", new Color(.45f, .93f, 1, .2f + .6f * strength));
            foreach (Renderer renderer in entry.Instance.GetComponentsInChildren<Renderer>(true))
                renderer.SetPropertyBlock(strength > 0 ? block : null);
        }

        private void ClearMissileVisual()
        {
            if (missileInstance != null) DestroyObject(missileInstance.gameObject);
            missileTemplate = missileInstance = missileRing = missileBody = null;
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
