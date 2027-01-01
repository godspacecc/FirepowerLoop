using System.IO;
using Luban;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>验证据点背包配置、格子操作及对局清理。</summary>
    public sealed class DefenseBackpackTests
    {
        private DefenseBackpackSystem backpack;

        [SetUp]
        public void SetUp()
        {
            var architecture = new Game();
            architecture.RegisterModel(new DefenseBackpackModel());
            backpack = new DefenseBackpackSystem();
            architecture.RegisterSystem(backpack);
        }

        [Test]
        public void GeneratedDefenseConfigCreatesEightEmptySlots()
        {
            var provider = new LubanRuntimeConfigProvider(() => new Tables(name =>
                new ByteBuf(File.ReadAllBytes(Path.Combine(Application.dataPath, "Game/Config", name + ".bytes")))));
            Assert.That(provider.TryGetDefense(out var catalog, out var error), Is.True, error);

            backpack.Begin(catalog.BackpackCapacity);

            Assert.That(backpack.Capacity, Is.EqualTo(8));
            for (int slot = 0; slot < backpack.Capacity; slot++)
                Assert.That(backpack.WeaponInSlot(slot), Is.Null);
        }

        [Test]
        public void AddingWeaponReusesFirstEmptySlot()
        {
            backpack.Begin(3);
            Assert.That(backpack.TryAdd(new DefenseWeaponInstance("rifle", 100)), Is.True);
            Assert.That(backpack.TryAdd(new DefenseWeaponInstance("sword", 100)), Is.True);
            Assert.That(backpack.TryMove(0, 2), Is.True);

            Assert.That(backpack.TryAdd(new DefenseWeaponInstance("bow", 100)), Is.True);

            Assert.That(backpack.WeaponInSlot(0), Is.EqualTo("bow"));
            Assert.That(backpack.WeaponInSlot(1), Is.EqualTo("sword"));
            Assert.That(backpack.WeaponInSlot(2), Is.EqualTo("rifle"));
        }

        [Test]
        public void FullBackpackRejectsWeaponWithoutReplacingContents()
        {
            backpack.Begin(2);
            Assert.That(backpack.TryAdd(new DefenseWeaponInstance("rifle", 100)), Is.True);
            Assert.That(backpack.TryAdd(new DefenseWeaponInstance("sword", 100)), Is.True);

            Assert.That(backpack.TryAdd(new DefenseWeaponInstance("bow", 100)), Is.False);

            Assert.That(backpack.WeaponInSlot(0), Is.EqualTo("rifle"));
            Assert.That(backpack.WeaponInSlot(1), Is.EqualTo("sword"));
        }

        [Test]
        public void MovingSwapsOccupiedSlotsAndRejectsInvalidDestinations()
        {
            backpack.Begin(3);
            var rifle = new DefenseWeaponInstance("rifle", 100);
            Assert.That(rifle.Wear(), Is.False);
            var sword = new DefenseWeaponInstance("sword", 1);
            Assert.That(sword.Wear(), Is.True);
            Assert.That(sword.Wear(), Is.False);
            Assert.That(backpack.TryAdd(rifle), Is.True);
            Assert.That(backpack.TryAdd(sword), Is.True);

            Assert.That(backpack.TryMove(0, 1), Is.True);
            Assert.That(backpack.TryMove(0, 0), Is.False);
            Assert.That(backpack.TryMove(0, 3), Is.False);
            Assert.That(backpack.TryMove(-1, 0), Is.False);
            Assert.That(backpack.TryMove(2, 0), Is.False);

            Assert.That(backpack.WeaponInSlot(0), Is.EqualTo("sword"));
            Assert.That(backpack.WeaponInSlot(1), Is.EqualTo("rifle"));
            Assert.That(backpack.WeaponInSlot(2), Is.Null);
            Assert.That(backpack.InstanceInSlot(0).IsBroken, Is.True);
            Assert.That(backpack.InstanceInSlot(1).Durability, Is.EqualTo(99));
        }

        [Test]
        public void StopDisablesBackpackAndNextRunBeginsEmpty()
        {
            backpack.Begin(2);
            Assert.That(backpack.TryAdd(new DefenseWeaponInstance("rifle", 100)), Is.True);

            backpack.Stop();
            Assert.That(backpack.Capacity, Is.Zero);
            Assert.That(backpack.WeaponInSlot(0), Is.Null);
            Assert.That(backpack.TryAdd(new DefenseWeaponInstance("sword", 100)), Is.False);

            backpack.Begin(1);
            Assert.That(backpack.Capacity, Is.EqualTo(1));
            Assert.That(backpack.WeaponInSlot(0), Is.Null);
            Assert.That(backpack.TryAdd(new DefenseWeaponInstance("sword", 100)), Is.True);
            Assert.That(backpack.WeaponInSlot(0), Is.EqualTo("sword"));
        }
    }
}
