using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using QFramework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>街机地图目录与加载快照契约；不注册已移除的基地或临时建筑领域。</summary>
    public sealed class MapSceneContractTests
    {
        [Test]
        public void CatalogOwnsOnlyArcadeIdentityAndLeavesSceneAddressToConfiguration()
        {
            Assert.That(MapCatalog.TryGet(MapIds.Arcade, out var definition), Is.True);
            Assert.That(definition.Kind, Is.EqualTo(MapKind.Arcade));
        }
        [Test]
        public void LoadedMapKeepsArcadePreparationMode()
        {
            var model = new MapSceneModel();
            model.SetLoaded(MapIds.Arcade, null);
            Assert.That(model.CurrentMapId, Is.EqualTo(MapIds.Arcade));
            Assert.That(model.Status.Value, Is.EqualTo(MapLoadStatus.Loaded));
            Assert.That(model.CurrentMode, Is.EqualTo(MapPreparationMode.ArcadePlayerOnly));
        }
        [Test]
        public void ClearReleasesMapIdentityAndReturnsToIdle()
        {
            var model = new MapSceneModel();
            model.SetLoaded(MapIds.Arcade, null);
            model.Clear();
            Assert.That(model.CurrentMapId, Is.Null);
            Assert.That(model.CurrentHandle, Is.Null);
            Assert.That(model.Status.Value, Is.EqualTo(MapLoadStatus.Idle));
        }

        [Test]
        public void PreparationExceptionRollsBackPreviouslyPreparedControllersInReverse()
        {
            var map = new MapSceneSystem();
            var calls = new List<string>();
            map.RegisterController(new RecordingController("一", calls));
            map.RegisterController(new RecordingController("二", calls));
            map.RegisterController(new RecordingController("三", calls) { ThrowOnPrepare = true });
            map.RegisterController(new RecordingController("四", calls));

            var (result, transaction) = LoadMap(map, calls);

            Assert.That(result.Success, Is.False);
            Assert.That(transaction, Is.EqualTo(new[]
            {
                "准备一", "准备二", "准备三", "回滚二", "回滚一", "卸载候选地图",
                "释放地图四", "释放地图三", "释放地图二", "释放地图一"
            }));
        }

        [Test]
        public void CommitFailureReleasesCommittedPrefixAndRollsBackPreparedControllersInReverse()
        {
            var map = new MapSceneSystem();
            var calls = new List<string>();
            map.RegisterController(new RecordingController("一", calls));
            map.RegisterController(new RecordingController("二", calls));
            map.RegisterController(new RecordingController("三", calls) { FailOnCommit = true });
            map.RegisterController(new RecordingController("四", calls));

            var (result, transaction) = LoadMap(map, calls);

            Assert.That(result.Success, Is.False);
            Assert.That(transaction, Is.EqualTo(new[]
            {
                "准备一", "准备二", "准备三", "准备四", "提交一", "提交二", "提交三",
                "释放地图二", "释放地图一", "回滚四", "回滚三", "回滚二", "回滚一", "卸载候选地图"
            }));
        }

        [Test]
        public void ShutdownReleasesAllRegisteredControllersInReverseEvenWhenOneThrows()
        {
            var map = new MapSceneSystem();
            var calls = new List<string>();
            map.RegisterController(new RecordingController("一", calls));
            map.RegisterController(new RecordingController("二", calls) { ThrowOnRelease = true });
            map.RegisterController(new RecordingController("三", calls));

            var error = Assert.Throws<AggregateException>(() => map.ReleaseControllers());

            Assert.That(error.InnerExceptions.Count, Is.EqualTo(1));
            Assert.That(calls, Is.EqualTo(new[] { "退出三", "退出二", "退出一" }));
            Assert.DoesNotThrow(() => map.ReleaseControllers());
            Assert.That(calls.Count, Is.EqualTo(3));
        }

        /// <summary>通过实际切图入口运行控制器事务，使用本地候选对象代替资源加载。</summary>
        private static (MapSceneResult Result, string[] Transaction) LoadMap(MapSceneSystem map, List<string> calls)
        {
            using var loader = new LocalMapLoader(calls);
            var architecture = new TestArchitecture();
            architecture.RegisterModel(new MapSceneModel());
            architecture.RegisterModel(new AppStateModel());
            architecture.RegisterModel(new UnitModel());
            var app = new AppStateSystem();
            app.SetTimeScaleControllerForTests(new TestTimeScale());
            architecture.RegisterSystem(app);
            architecture.RegisterSystem(new UnitSystem());
            architecture.RegisterSystem<OptionalGameplayResourceSystem>(new ReadyResources());
            architecture.RegisterSystem(map);
            architecture.RegisterUtility<IMapContentLoader>(loader);
            architecture.RegisterUtility<IRuntimeConfigProvider>(new MapConfig());
            ((ISystem)map).Init();
            try
            {
                var result = map.LoadSurvivorMapAsync().GetAwaiter().GetResult();
                return (result, calls.ToArray());
            }
            finally
            {
                map.Deinit();
                map.ReleaseControllers();
            }
        }

        private sealed class TestArchitecture : Architecture<TestArchitecture>
        {
            protected override void Init() { }
        }

        private sealed class TestTimeScale : ITimeScaleController
        {
            public float TimeScale { get; set; } = 1f;
        }

        private sealed class ReadyResources : OptionalGameplayResourceSystem
        {
            public override OptionalGameplayResourceQuery QueryMap(string mapId)
                => new OptionalGameplayResourceQuery(OptionalGameplayResourceState.Ready, "test", 0, 0, string.Empty);
        }

        private sealed class MapConfig : IRuntimeConfigProvider
        {
            public bool TryGetMap(string id, out MapAssetDefinition value, out string error)
            {
                value = new MapAssetDefinition(id, id);
                error = null;
                return true;
            }

            public bool TryGetMapSpawns(string id, out IReadOnlyList<MapSpawnDefinition> values, out string error)
            {
                values = Array.Empty<MapSpawnDefinition>();
                error = null;
                return true;
            }

            public bool TryGetPlayer(string id, out PlayerConfigDefinition value, out string error)
            { value = default; error = null; return false; }

            public bool TryGetEnemy(string id, out EnemyConfigDefinition value, out string error)
            { value = default; error = null; return false; }

            public bool TryGetLoot(string id, out LootConfigDefinition value, out string error)
            { value = default; error = null; return false; }
        }

        private sealed class LocalMapLoader : IMapContentLoader, IMapContentHandle, IDisposable
        {
            private readonly GameObject root = new GameObject("地图事务测试");
            private readonly List<string> calls;

            public LocalMapLoader(List<string> calls)
            {
                this.calls = calls;
                Context = root.AddComponent<MapContext>();
            }

            public string MapId => MapIds.Arcade;
            public MapContext Context { get; }
            public bool IsValid => root != null;

            public UniTask<MapContentLoadResult> LoadAsync(string mapId, string address, Action<float> onProgress, CancellationToken cancellationToken)
                => UniTask.FromResult(MapContentLoadResult.Ok(this));

            public UniTask<MapContentUnloadResult> UnloadAsync(IMapContentHandle handle, CancellationToken cancellationToken)
            {
                calls.Add("卸载候选地图");
                Dispose();
                return UniTask.FromResult(MapContentUnloadResult.Ok());
            }

            public void Dispose()
            {
                if (root != null)
                    UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private sealed class RecordingController : IMapController
        {
            private readonly string id;
            private readonly List<string> calls;
            public bool ThrowOnPrepare { get; set; }
            public bool FailOnCommit { get; set; }
            public bool ThrowOnRelease { get; set; }

            public RecordingController(string id, List<string> calls)
            {
                this.id = id;
                this.calls = calls;
            }

            public UniTask<MapControllerResult> PrepareMapAsync(MapPreparationContext context, CancellationToken cancellationToken)
            {
                calls.Add("准备" + id);
                if (ThrowOnPrepare)
                    throw new InvalidOperationException("模拟准备异常");
                return UniTask.FromResult(MapControllerResult.Ok());
            }

            public MapControllerResult CommitPreparedMap()
            {
                calls.Add("提交" + id);
                return FailOnCommit ? MapControllerResult.Fail("模拟提交失败") : MapControllerResult.Ok();
            }

            public void RollbackPreparedMap() => calls.Add("回滚" + id);
            public void SetCurrentMapActive(bool active) { }
            public void ReleaseCurrentMap() => calls.Add("释放地图" + id);

            public void ReleaseAll()
            {
                calls.Add("退出" + id);
                if (ThrowOnRelease)
                    throw new InvalidOperationException("模拟控制器释放异常");
            }
        }
    }
}
