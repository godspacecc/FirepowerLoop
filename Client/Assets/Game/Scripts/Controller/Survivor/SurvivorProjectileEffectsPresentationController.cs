using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者投射物表现控制器，负责显示投射物轨迹、命中和爆炸效果。</summary>
    public sealed class SurvivorProjectileEffectsPresentationController : ISurvivorProjectilePresentationPort,
        IDisposable
    {
        private const string SharedVisualAddress = "Prefabs/SceneObjects/Arcade/ArcadeObstacleVisualSet";
        private const int ProjectileBlastCapacity = 12;
        private const float ProjectileMuzzleBlendDistance = 2f;

        private Transform combatRoot;
        private Transform mapRoot;
        private IProjectilePresentationPort projectilePresentation;
        private ISurvivorPlayerPresentationPort playerPresentation;
        private readonly HashSet<int> observedProjectileIds = new();
        private readonly Dictionary<int, ProjectileMuzzleDeparture> projectileMuzzleDepartures = new();
        private readonly List<ProjectileBlastEntry> projectileBlastPool = new();
        private int projectileBlastCursor;
        private int templateGeneration;
        private ProjectileTemplateLoad templateLoad;
        private float lastExplosionSoundTime = float.NegativeInfinity;
        private float lastSciFiExplosionSoundTime = float.NegativeInfinity;
        private Transform projectileBlastTemplate;

        /// <summary>投射物效果资源加载状态，负责保存模板加载结果和等待操作。</summary>
        private sealed class ProjectileTemplateLoad
        {
            public int Generation;
            public bool Released;
            public ResourceLoadHandle Handle;
        }

        /// <summary>单枚弹丸在枪口起点与权威起点之间短暂混合。</summary>
        private readonly struct ProjectileMuzzleDeparture
        {
            public ProjectileMuzzleDeparture(Vector3 muzzle, Vector3 authoritativeStart)
            { Muzzle = muzzle; AuthoritativeStart = authoritativeStart; }
            public Vector3 Muzzle { get; }
            public Vector3 AuthoritativeStart { get; }
        }

        /// <summary>投射物爆炸表现条目，负责关联爆炸实例和局部反馈资源。</summary>
        private sealed class ProjectileBlastEntry
        {
            public GameObject Root;
            public ParticleSystem[] Particles;
            public ParticleSystem.MinMaxGradient[] OriginalColors;
            public ParticleSystem.MinMaxCurve[] OriginalSizes;
            public ParticleSystem.MinMaxCurve[] OriginalLifetimes;
        }

        /// <summary>由组合入口注入地图根、玩家开火快照和通用投射物所有者。</summary>
        public void Begin(Transform combatRoot, Transform mapRoot, IProjectilePresentationPort projectilePresentation,
            ISurvivorPlayerPresentationPort playerPresentation)
        {
            End();
            Bind(combatRoot, mapRoot, projectilePresentation, playerPresentation);
            if (combatRoot != null) LoadTemplatesAsync().Forget();
        }

        /// <summary>允许既有反射夹具绑定独立适配器，不开启第二个生命周期。</summary>
        internal void Bind(Transform combatRoot, Transform mapRoot, IProjectilePresentationPort projectilePresentation,
            ISurvivorPlayerPresentationPort playerPresentation)
        {
            this.combatRoot = combatRoot;
            this.mapRoot = mapRoot;
            this.projectilePresentation = projectilePresentation;
            this.playerPresentation = playerPresentation;
        }

        /// <summary>绑定本模块独立租约中的幸存者爆炸模板。</summary>
        internal void BindTemplates(Transform projectileBlast)
        {
            ClearTemplates();
            projectileBlastTemplate = projectileBlast;
        }

        /// <summary>独立加载弹丸反馈模板；模板失败只关闭对应装饰，不阻塞规则运行。</summary>
        private async UniTaskVoid LoadTemplatesAsync()
        {
            var state = new ProjectileTemplateLoad { Generation = ++templateGeneration };
            templateLoad = state;
            var expectedRoot = combatRoot;
            bool retain = false;
            var completion = new UniTaskCompletionSource<GameObject>();
            try
            {
                state.Handle = ResourceLoader.LoadAssetAsync<GameObject>(SharedVisualAddress,
                    prefab => completion.TrySetResult(prefab));
                var prefab = await completion.Task;
                if (!IsCurrentTemplateLoad(state, expectedRoot)) return;
                var content = prefab != null ? prefab.transform.Find("Content") : null;
                if (content == null)
                {
                    Log.Error("[SurvivorProjectileEffectsPresentationController] 弹丸视觉资源缺少 Content：" + SharedVisualAddress);
                    return;
                }
                BindTemplates(content.Find("ProjectileBlast"));
                retain = true;
            }
            catch (Exception exception)
            {
                if (IsCurrentTemplateLoad(state, expectedRoot))
                    Log.Error("[SurvivorProjectileEffectsPresentationController] 弹丸视觉加载失败：" + exception.Message);
            }
            finally
            {
                if (!retain)
                {
                    ReleaseTemplateLoad(state);
                    if (ReferenceEquals(templateLoad, state)) templateLoad = null;
                }
                else if (!ReferenceEquals(templateLoad, state)) ReleaseTemplateLoad(state);
            }
        }

        private bool IsCurrentTemplateLoad(ProjectileTemplateLoad state, Transform expectedRoot) =>
            !state.Released && state.Generation == templateGeneration && ReferenceEquals(templateLoad, state) &&
            combatRoot != null && combatRoot == expectedRoot;

        private static void ReleaseTemplateLoad(ProjectileTemplateLoad state)
        {
            if (state == null || state.Released) return;
            state.Released = true;
            if (state.Handle.IsValid) ResourceLoader.Release(state.Handle);
            state.Handle = ResourceLoadHandle.Empty;
        }

        /// <summary>释放本模块模板对应的局部实例池。</summary>
        internal void ClearTemplates()
        {
            ClearProjectileBlasts();
            projectileBlastTemplate = null;
        }

        /// <summary>投影普通玩家弹丸和敌弹；首次玩家弹丸短暂从当前枪口衔接。</summary>
        public void SetProjectile(int id, bool hostile, Vector2 position, Vector2 direction)
            => SetProjectile(id, hostile, position, direction, null, false);

        /// <summary>兼容没有显式武器身份的旧端口调用。</summary>
        public void SetProjectile(int id, bool hostile, Vector2 position, Vector2 direction, string visualResourceName)
            => SetProjectile(id, hostile, position, direction, visualResourceName, false);

        /// <summary>把权威平面位置与朝向转换为世界坐标后交给 ProjectileCtrl。</summary>
        public void SetProjectile(int id, bool hostile, Vector2 position, Vector2 direction,
            string visualResourceName, bool fromPlayerWeapon)
        {
            if (projectilePresentation == null || mapRoot == null) return;
            Vector3 authoritative = ToWorld(position, .75f);
            if (observedProjectileIds.Add(id) && !hostile && fromPlayerWeapon &&
                playerPresentation != null && playerPresentation.TryGetLastShotMuzzle(out var muzzle))
                projectileMuzzleDepartures[id] = new ProjectileMuzzleDeparture(muzzle, authoritative);

            Vector3 displayed = authoritative;
            if (projectileMuzzleDepartures.TryGetValue(id, out var departure))
            {
                float progress = Mathf.Clamp01(Vector3.Distance(authoritative, departure.AuthoritativeStart) /
                                              ProjectileMuzzleBlendDistance);
                displayed += (departure.Muzzle - departure.AuthoritativeStart) * (1f - progress);
                if (progress >= 1f) projectileMuzzleDepartures.Remove(id);
            }
            projectilePresentation.TrySetProjectile(id, displayed, ToWorldDirection(direction), visualResourceName,
                hostile, fromPlayerWeapon && !hostile ? .7f : 1f, out _);
        }

        /// <summary>无人机弹丸使用权威高度，不套用玩家枪口混合。</summary>
        public void SetDroneProjectile(int id, Vector2 position, Vector2 direction, string resource, float height)
        {
            if (projectilePresentation == null || mapRoot == null) return;
            projectilePresentation.TrySetProjectile(id, ToWorld(position, height), ToWorldDirection(direction), resource,
                false, .55f, out _);
        }

        /// <summary>移除规则实体的表现映射和过渡起点。</summary>
        public void RemoveProjectile(int id)
        {
            observedProjectileIds.Remove(id);
            projectileMuzzleDepartures.Remove(id);
            projectilePresentation?.RemoveProjectile(id);
        }

        /// <summary>将玩家或支援武器爆炸快照转给独立爆炸池。</summary>
        public void SetSurvivorBlast(int id, Vector2 position, float radius, float progress, int capacity)
        {
            if (mapRoot == null) return;
            projectilePresentation?.SetSurvivorBlast(id, ToWorld(position, 0f), radius, progress, capacity);
        }

        /// <summary>归还已结束的权威爆炸实例。</summary>
        public void RemoveSurvivorBlast(int id) => projectilePresentation?.RemoveSurvivorBlast(id);

        /// <summary>已确认引爆才播放爆炸特效；表现容量不改变规则伤害。</summary>
        public void PlayProjectileExplosion(Vector2 position, float radius)
        {
            if (combatRoot == null || mapRoot == null || radius <= 0f) return;
            bool sciFi = radius <= 1.5f;
            PlayProjectileBlast(position, radius, sciFi);
            float now = Time.unscaledTime;
            float previous = sciFi ? lastSciFiExplosionSoundTime : lastExplosionSoundTime;
            if (now - previous < (sciFi ? .4f : .15f)) return;
            string soundName = sciFi ? "ArcadeExplosionSciFi" : "ArcadeExplosion";
            Game.Interface.GetSystem<AudioSystem>()?.PlaySoundAt(soundName, ToWorld(position, .75f), 18f, 20);
            if (sciFi) lastSciFiExplosionSoundTime = now;
            else lastExplosionSoundTime = now;
        }

        /// <summary>释放所有本地池与 ProjectileCtrl 实例，清除跨局 ID。</summary>
        public void End()
        {
            templateGeneration++;
            ClearTemplates();
            ReleaseTemplateLoad(templateLoad);
            templateLoad = null;
            observedProjectileIds.Clear();
            projectileMuzzleDepartures.Clear();
            projectilePresentation?.ClearArcadeProjectiles();
            combatRoot = null;
            mapRoot = null;
            projectilePresentation = null;
            playerPresentation = null;
            lastExplosionSoundTime = lastSciFiExplosionSoundTime = float.NegativeInfinity;
        }

        /// <summary>爆炸池按容量复用；模板颜色/尺寸和寿命缓存后可安全切回普通弹。</summary>
        private void PlayProjectileBlast(Vector2 position, float radius, bool energy)
        {
            if (combatRoot == null || projectileBlastTemplate == null) return;
            ProjectileBlastEntry entry;
            if (projectileBlastPool.Count < ProjectileBlastCapacity)
            {
                var instance = UnityEngine.Object.Instantiate(projectileBlastTemplate.gameObject, combatRoot, false);
                var particles = instance.GetComponentsInChildren<ParticleSystem>(true);
                var colors = new ParticleSystem.MinMaxGradient[particles.Length];
                var sizes = new ParticleSystem.MinMaxCurve[particles.Length];
                var lifetimes = new ParticleSystem.MinMaxCurve[particles.Length];
                for (int i = 0; i < particles.Length; i++)
                {
                    colors[i] = particles[i].main.startColor;
                    sizes[i] = particles[i].main.startSize;
                    lifetimes[i] = particles[i].main.startLifetime;
                }
                entry = new ProjectileBlastEntry { Root = instance, Particles = particles, OriginalColors = colors,
                    OriginalSizes = sizes, OriginalLifetimes = lifetimes };
                projectileBlastPool.Add(entry);
                instance.SetActive(true);
            }
            else entry = projectileBlastPool[projectileBlastCursor];
            projectileBlastCursor = (projectileBlastCursor + 1) % ProjectileBlastCapacity;
            foreach (var particles in entry.Particles) particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            entry.Root.transform.localPosition = new Vector3(position.x, .75f, position.y);
            entry.Root.transform.localScale = Vector3.one * Mathf.Clamp(radius / 2.8f, .35f, 2f);
            for (int i = 0; i < entry.Particles.Length; i++)
            {
                var particles = entry.Particles[i];
                var main = particles.main;
                main.startColor = energy ? new ParticleSystem.MinMaxGradient(new Color(.3f, 2.5f, 4f, 1)) : entry.OriginalColors[i];
                main.startSize = entry.OriginalSizes[i];
                main.startLifetime = entry.OriginalLifetimes[i];
                if (energy && particles.name == "ImpactFlash")
                {
                    main.startLifetime = .32f;
                    main.startSize = new ParticleSystem.MinMaxCurve(entry.OriginalSizes[i].constantMin * 1.35f,
                        entry.OriginalSizes[i].constantMax * 1.35f);
                }
                if (particles.name == "Sparks" || energy && (particles.name == "Burst" || particles.name == "Smoke")) continue;
                particles.Play(false);
            }
        }

        private void ClearProjectileBlasts()
        {
            foreach (var entry in projectileBlastPool) if (entry.Root != null) DestroyObject(entry.Root);
            projectileBlastPool.Clear(); projectileBlastCursor = 0;
        }
        /// <summary>地图局部点到世界坐标的唯一转换。</summary>
        private Vector3 ToWorld(Vector2 position, float height)
            => mapRoot.TransformPoint(new Vector3(position.x, height, position.y));
        private Vector3 ToWorldDirection(Vector2 direction)
            => mapRoot.TransformDirection(new Vector3(direction.x, 0f, direction.y));

        /// <summary>延迟销毁与 Unity 的运行时对象清理保持兼容。</summary>
        private static void DestroyObject(UnityEngine.Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(value);
            else UnityEngine.Object.DestroyImmediate(value);
        }

        public void Dispose() => End();
    }
}
