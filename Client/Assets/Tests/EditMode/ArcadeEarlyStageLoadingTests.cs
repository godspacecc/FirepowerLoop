using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FirepowerLoop.Arcade;
using Luban;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>只替换资源调度边界，验证幸存者场地的就绪、失败重试与异步释放。</summary>
    public sealed class ArcadeEarlyStageLoadingTests
    {
        private SurvivorArenaPresentationController arena;
        private GameObject mapRoot;
        private Loader loader;
        private IResourceLoader previous;
        private ArcadeConfigCatalogDefinition catalog;
        private SurvivorConfiguration configuration;
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        [SetUp]
        public void Setup()
        {
            var tables = new Tables(n => new ByteBuf(File.ReadAllBytes(Path.Combine(Application.dataPath, "Game/Config", n + ".bytes"))));
            var provider = new LubanRuntimeConfigProvider(() => tables);
            Assert.That(provider.TryGetArcadeCatalog(out catalog, out var error), Is.True, error);
            configuration = SurvivorConfiguration.FromTables(tables);
            previous = ResourceLoader.Current;
            loader = new Loader();
            ResourceLoader.Use(loader);
            arena = new SurvivorArenaPresentationController();
            mapRoot = new GameObject("survivor-map-root");
        }

        private void StartSurvivor(Transform baseMap = null)
        {
            var stage = catalog.EarlyStages.Single(p => p.ArenaConfigNumber == 1);
            var obstacles = configuration.Layout.Obstacles
                .Select(p => new ArcadeObstacleDefinition(p.X, p.Y, p.HalfWidth, p.HalfHeight)).ToArray();
            arena.Begin(1, stage.HalfWidth, stage.HalfHeight, obstacles, mapRoot.transform, baseMap, stage, .55f);
            arena.SetSurvivorEnvironment(configuration.EnvironmentPrefabAddress);
            arena.SetRoundLayout(configuration.Layout);
        }

        private void ReleaseLayout() => typeof(SurvivorArenaPresentationController)
            .GetMethod("ReleaseSurvivorLayout", Hidden).Invoke(arena, null);

        [TearDown]
        public void Cleanup()
        {
            arena?.End();
            if (mapRoot != null) UnityEngine.Object.DestroyImmediate(mapRoot);
            ResourceLoader.Use(previous);
        }

        [Test]
        public void SurvivorWaitsForOwnFarmAndReleasesSingleEnvironmentHandle()
        {
            StartSurvivor();
            Assert.That(loader.Pending.Count, Is.EqualTo(1));
            Assert.That(loader.Paths.Single(), Is.EqualTo(configuration.EnvironmentPrefabAddress));
            Assert.That(arena.IsRoundLayoutReady, Is.False);
            loader.Finish(0);
            Assert.That(arena.IsRoundLayoutReady, Is.True, arena.RoundLayoutLoadError);
            var farmPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/" + configuration.EnvironmentPrefabAddress + ".prefab");
            Assert.That(farmPrefab, Is.Not.Null);
            Assert.That(mapRoot.GetComponentsInChildren<MeshRenderer>(true).Length,
                Is.EqualTo(farmPrefab.GetComponentsInChildren<MeshRenderer>(true).Length));
            Assert.That(mapRoot.GetComponentsInChildren<ArcadeHerdVisual>(true), Is.Empty);
            ReleaseLayout();
            Assert.That(loader.Released.Count, Is.EqualTo(1));
        }

        [Test]
        public void SurvivorLateCallbackAndFailedRetryKeepOwnershipAndClearOverrideOnEnd()
        {
            StartSurvivor();
            ReleaseLayout();
            loader.Finish(0);
            Assert.That(arena.IsRoundLayoutReady, Is.False);
            Assert.That(mapRoot.GetComponentsInChildren<Transform>(true).Any(t => t.name == "ConfirmedSurvivorEnvironment"), Is.False);

            arena.SetRoundLayout(configuration.Layout);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(".*已确认场地准备失败.*"));
            loader.Finish(1, true);
            arena.SetRoundLayout(configuration.Layout);
            Assert.That(loader.Paths.All(p => p == configuration.EnvironmentPrefabAddress), Is.True);
            loader.Finish(2);
            Assert.That(arena.IsRoundLayoutReady, Is.True, arena.RoundLayoutLoadError);
            arena.End();
            Assert.That(typeof(SurvivorArenaPresentationController).GetField("environmentAddress", Hidden).GetValue(arena), Is.Null);
            Assert.That(loader.Released.Count, Is.EqualTo(3));
        }

        [Test]
        public void LateCallbacksCannotRestoreReleasedMap()
        {
            StartSurvivor();
            Assert.That(loader.Pending.Count, Is.EqualTo(1));
            arena.End();
            loader.Finish(0);
            Assert.That(arena.IsRoundLayoutReady, Is.False);
            Assert.That(mapRoot.GetComponentsInChildren<Transform>(true).Any(t => t.name == "ConfirmedSurvivorEnvironment"), Is.False);
            Assert.That(loader.Released.Count, Is.EqualTo(1));
        }

        [Test]
        public void ExpandedFarmHasPhysicalGroundSupportAndNoTemporaryObstacleArtRequest()
        {
            StartSurvivor();
            var ground = mapRoot.GetComponentsInChildren<Transform>(true).SingleOrDefault(t => t.name == "EarlyStageGround");
            Assert.That(ground, Is.Not.Null, "扩大后的正式主角需要实际地面支撑");
            Assert.That(ground.GetComponent<BoxCollider>().size.x, Is.EqualTo(61));
            Assert.That(loader.Pending, Is.Empty, "已采用环境不加载通用临时障碍美术");
        }

        [Test]
        public void NewMapReplacesOldInvisibleWallsAndRestoresTheirOriginalEnabledState()
        {
            var baseMap = new GameObject("real-base-map");
            mapRoot.transform.SetParent(baseMap.transform, false);
            var oldWall = new GameObject("EastBoundary", typeof(BoxCollider)); oldWall.transform.SetParent(baseMap.transform, false);
            var oldDisabled = new GameObject("WestBoundary", typeof(BoxCollider)); oldDisabled.transform.SetParent(baseMap.transform, false);
            oldDisabled.GetComponent<Collider>().enabled = false;
            var ownedWall = new GameObject("EastBoundary", typeof(BoxCollider)); ownedWall.transform.SetParent(mapRoot.transform, false);
            try
            {
                StartSurvivor(baseMap.transform);
                Assert.That(oldWall.GetComponent<Collider>().enabled, Is.True, "准备期间仍保留旧场地");
                loader.Finish(0);
                Assert.That(oldWall.GetComponent<Collider>().enabled, Is.False, "扩大地图不能被旧空气墙卡住");
                Assert.That(ownedWall.GetComponent<Collider>().enabled, Is.True);
                ReleaseLayout();
                Assert.That(oldWall.GetComponent<Collider>().enabled, Is.True);
                Assert.That(oldDisabled.GetComponent<Collider>().enabled, Is.False);
            }
            finally
            {
                arena.End();
                mapRoot.transform.SetParent(null);
                UnityEngine.Object.DestroyImmediate(baseMap);
            }
        }

        private sealed class Loader : IResourceLoader
        {
            public readonly List<Action<bool>> Pending = new();
            public readonly HashSet<object> Released = new();
            public readonly List<string> Paths = new();
            public T LoadAsset<T>(string path) where T : UnityEngine.Object =>
                throw new InvalidOperationException("unexpected synchronous load");
            public ResourceLoadHandle LoadAssetAsync<T>(string path, Action<T> complete) where T : UnityEngine.Object
            {
                Paths.Add(path);
                var identity = new object();
                Pending.Add(fail => complete(fail ? null : AssetDatabase.LoadAssetAtPath<T>("Assets/Game/" + path + ".prefab")));
                return new ResourceLoadHandle(identity);
            }
            public void Release(ResourceLoadHandle handle) => Assert.That(Released.Add(handle.RawHandle), Is.True, "same handle released twice");
            public void Finish(int index, bool fail = false) => Pending[index](fail);
        }
    }
}
