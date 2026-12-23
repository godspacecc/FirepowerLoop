using System;
using System.Collections.Generic;
using NUnit.Framework;
using QFramework;

namespace Game.Tests
{
    public sealed class ArchitectureLifecycleTests
    {
        [TearDown]
        public void TearDown() => LifecycleArchitecture.Reset();

        [Test]
        public void ShutdownContinuesAfterFailureAndReleasesResourcesAfterSystems()
        {
            var architecture = (LifecycleArchitecture)LifecycleArchitecture.Interface;
            architecture.FailOnShutdown = true;

            var error = Assert.Throws<AggregateException>(() => architecture.Deinit());

            Assert.That(error.InnerExceptions.Count, Is.EqualTo(1));
            Assert.That(error.InnerExceptions[0].Message, Is.EqualTo("战斗清理失败"));
            Assert.That(architecture.Steps, Is.EqualTo(new[]
            {
                "地图初始化", "战斗初始化", "启动外部回调", "停止外部回调",
                "战斗关闭", "地图关闭", "释放资源"
            }));
            Assert.That(architecture.GetSystem<MapSystem>(), Is.Null);
            Assert.DoesNotThrow(() => architecture.Deinit());
            Assert.That(LifecycleArchitecture.Interface, Is.Not.SameAs(architecture));
        }

        [Test]
        public void FailedInitializationRollsBackPartiallyStartedSystemsAndAllowsRetry()
        {
            LifecycleArchitecture.FailOnStartup = true;

            var error = Assert.Throws<InvalidOperationException>(() => { _ = LifecycleArchitecture.Interface; });

            Assert.That(error.Message, Is.EqualTo("战斗初始化失败"));
            Assert.That(LifecycleArchitecture.LastAttempt.Steps, Is.EqualTo(new[]
            {
                "地图初始化", "战斗初始化", "停止外部回调", "战斗关闭", "地图关闭", "释放资源"
            }));
            var failed = LifecycleArchitecture.LastAttempt;
            Assert.That(failed.GetSystem<MapSystem>(), Is.Null);
            LifecycleArchitecture.FailOnStartup = false;
            Assert.That(LifecycleArchitecture.Interface, Is.Not.SameAs(failed));
        }

        /// <summary>记录各生命周期阶段，允许在业务初始化或关闭时注入故障。</summary>
        private sealed class LifecycleArchitecture : Architecture<LifecycleArchitecture>
        {
            public static bool FailOnStartup;
            public static LifecycleArchitecture LastAttempt;
            public bool FailOnShutdown;
            public readonly List<string> Steps = new List<string>();

            public static void Reset()
            {
                FailOnStartup = false;
                mArchitecture?.Deinit();
                LastAttempt = null;
            }

            protected override void Init()
            {
                LastAttempt = this;
                RegisterSystem(new MapSystem(Steps));
                RegisterSystem(new CombatSystem(this));
            }

            protected override void OnInitialized() => Steps.Add("启动外部回调");
            protected override void OnDeinit() => Steps.Add("停止外部回调");
            protected override void OnDeinitialized() => Steps.Add("释放资源");
        }

        private sealed class MapSystem : AbstractSystem
        {
            private readonly List<string> steps;

            public MapSystem(List<string> steps) => this.steps = steps;

            protected override void OnInit() => steps.Add("地图初始化");
            protected override void OnDeinit() => steps.Add("地图关闭");
        }

        private sealed class CombatSystem : AbstractSystem
        {
            private readonly LifecycleArchitecture architecture;

            public CombatSystem(LifecycleArchitecture architecture) => this.architecture = architecture;

            protected override void OnInit()
            {
                architecture.Steps.Add("战斗初始化");
                if (LifecycleArchitecture.FailOnStartup)
                    throw new InvalidOperationException("战斗初始化失败");
            }

            protected override void OnDeinit()
            {
                architecture.Steps.Add("战斗关闭");
                if (architecture.FailOnShutdown)
                    throw new InvalidOperationException("战斗清理失败");
            }
        }
    }
}
