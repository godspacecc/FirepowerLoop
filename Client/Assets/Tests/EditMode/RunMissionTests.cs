using System.IO;
using Luban;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class RunMissionTests
    {
        [Test]
        public void ConfiguredMissionPublishesAndAwardsOnlyOnce()
        {
            var provider = new LubanRuntimeConfigProvider(() => new Tables(name =>
                new ByteBuf(File.ReadAllBytes(Path.Combine(Application.dataPath, "Game/Config", name + ".bytes")))));
            Assert.That(provider.TryGetDefense(out var catalog, out var error), Is.True, error);
            Assert.That(catalog.Missions.Count, Is.EqualTo(1));
            var definition = catalog.Missions[0];
            var missions = CreateSystem();
            missions.Begin(catalog.Missions);
            int reward = 0;
            void Award(int materials) => reward += materials;

            missions.Tick(definition.PublishSeconds - 1);
            missions.RecordEnemyDefeated(1, Award);
            Assert.That(missions.Missions[0].Published, Is.False);
            missions.Tick(1);
            Assert.That(missions.Missions[0].Published, Is.True);
            missions.RecordEnemyDefeated(1, Award);
            Assert.That(missions.Missions[0].Progress, Is.Zero);

            for (int enemyId = 2; enemyId < definition.TargetCount + 2; enemyId++)
            {
                missions.RecordEnemyDefeated(enemyId, Award);
                missions.RecordEnemyDefeated(enemyId, Award);
                Assert.That(missions.Missions[0].Progress, Is.EqualTo(enemyId - 1));
            }
            missions.RecordEnemyDefeated(100, Award);
            Assert.That(missions.Missions[0].Completed, Is.True);
            Assert.That(reward, Is.EqualTo(definition.RewardMaterials));
        }

        [Test]
        public void StoppingAndStartingAgainResetsMissionsAndEnemyIdentities()
        {
            var missions = CreateSystem();
            var definitions = new[] { new RunMissionDefinition("mission", "title", "objective", 0, 1, 10) };
            var rewards = 0;
            void Award(int materials) => rewards += materials;
            missions.Begin(definitions);
            missions.Tick(0);
            missions.RecordEnemyDefeated(1, Award);
            missions.Stop();
            missions.RecordEnemyDefeated(2, Award);
            Assert.That(missions.Missions, Is.Empty);
            Assert.That(rewards, Is.EqualTo(10));

            missions.Begin(definitions);
            missions.Tick(0);
            Assert.That(missions.Missions[0].Progress, Is.Zero);
            missions.RecordEnemyDefeated(1, Award);
            Assert.That(rewards, Is.EqualTo(20));
        }

        private static RunMissionSystem CreateSystem()
        {
            var architecture = new Game();
            architecture.RegisterModel(new RunMissionModel());
            var missions = new RunMissionSystem();
            architecture.RegisterSystem(missions);
            return missions;
        }
    }
}
