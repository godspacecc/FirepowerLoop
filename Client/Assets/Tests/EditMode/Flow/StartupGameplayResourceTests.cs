using System;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using QFramework;

namespace Game.Tests
{
    /// <summary>验证独立游戏启动资源范围与入口本地检查；不联网、不加载地图、不执行构建。</summary>
    public sealed class StartupGameplayResourceTests
    {
        [Test]
        public void StartupIncludesDefaultSurvivorResources()
        {
            var tags = typeof(Boot.ResourceBoot).GetField("StartupResourceTags", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(tags.GetValue(null), Is.EquivalentTo(new[] { "startup", "arcade", "game-player", "survivor" }));
        }

        [Test]
        public void ReadyEntryCompletesWithoutWaitingForSeparateDownloadService()
        {
            var architecture = new ResourceArchitecture();
            var resources = new LocalResources();
            architecture.RegisterSystem<OptionalGameplayResourceSystem>(resources);
            var controller = new GameplayResourcePreparationCtrl(architecture);
            var operation = controller.PrepareAsync(MapIds.Arcade);
            Assert.That(operation.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(operation.GetAwaiter().GetResult(), Is.True);
            Assert.That(resources.LocalQueries, Is.EqualTo(1));
        }

        [Test]
        public void CancelledOrStaleEntryDoesNotQueryResources()
        {
            var architecture = new ResourceArchitecture();
            var resources = new LocalResources();
            architecture.RegisterSystem<OptionalGameplayResourceSystem>(resources);
            var controller = new GameplayResourcePreparationCtrl(architecture);
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            Assert.That(controller.PrepareAsync(MapIds.Arcade, cancellationToken: cancellation.Token).GetAwaiter().GetResult(), Is.False);
            Assert.That(controller.PrepareAsync(MapIds.Arcade, () => false).GetAwaiter().GetResult(), Is.False);
            Assert.That(resources.LocalQueries, Is.Zero);
        }

        [Test]
        public void SurvivorMapDoesNotStartBeforeResourcesAreReady()
        {
            var architecture = new ResourceArchitecture();
            var model = new MapSceneModel();
            var map = new MapSceneSystem(null, null, null, null);
            var resources = new LocalResources(OptionalGameplayResourceState.NeedsDownload);
            architecture.RegisterModel(model);
            architecture.RegisterSystem(map);
            architecture.RegisterSystem<OptionalGameplayResourceSystem>(resources);
            var initialStatus = model.Status.Value;

            var operation = map.LoadSurvivorMapAsync();

            Assert.That(operation.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            var result = operation.GetAwaiter().GetResult();
            Assert.That(result.Success, Is.False);
            Assert.That(result.Error, Does.Contain("地图资源尚未就绪"));
            Assert.That(model.Status.Value, Is.EqualTo(initialStatus));
            Assert.That(resources.LocalQueries, Is.EqualTo(1));
            Assert.That(resources.LastScope, Is.EqualTo(OptionalGameplayResourceSystem.SurvivorScope));
        }

        /// <summary>仅注册当前测试所需的资源端口，避免启动真实游戏架构。</summary>
        private sealed class ResourceArchitecture : Architecture<ResourceArchitecture>
        {
            protected override void Init() { }
        }

        /// <summary>记录资源查询，按测试指定的本地状态返回。</summary>
        private sealed class LocalResources : OptionalGameplayResourceSystem
        {
            private readonly OptionalGameplayResourceState state;
            public int LocalQueries;
            public string LastScope;

            public LocalResources(OptionalGameplayResourceState state = OptionalGameplayResourceState.Ready)
            {
                this.state = state;
            }

            public override OptionalGameplayResourceQuery QueryMap(string mapId)
            {
                LocalQueries++;
                LastScope = mapId;
                return new OptionalGameplayResourceQuery(state, "test-version", 0, 0, string.Empty);
            }

        }
    }
}
