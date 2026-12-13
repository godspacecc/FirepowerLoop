using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>守住街机障碍的表现契约，避免美术资源重新携带碰撞或依赖本地忽略目录。</summary>
    public sealed class ArcadeObstacleVisualTests
    {
        private const string PrefabPath =
            "Assets/Game/Prefabs/SceneObjects/Arcade/ArcadeObstacleVisualSet.prefab";

        [Test]
        public void VisualSet_HasFourObstacleVariantsAndSurvivorTemplates()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);

            Assert.That(prefab, Is.Not.Null);
            Assert.That(prefab.transform.childCount, Is.EqualTo(7));
            Assert.That(prefab.transform.Find("Island"), Is.Null);
            Assert.That(prefab.transform.GetChild(4).name, Is.EqualTo("Crate"));
            Assert.That(prefab.transform.GetChild(5).name, Is.EqualTo("ArmorPlate"));
            Assert.That(prefab.transform.GetChild(6).name, Is.EqualTo("Content"));
            foreach (string name in new[] { "ProjectileBlast", "Dash", "SurvivorMolotov", "SurvivorSlimeBottle", "MissileStrike" })
                Assert.That(prefab.transform.Find("Content/" + name), Is.Not.Null, name);
            Assert.That(prefab.GetComponentsInChildren<Collider>(true), Is.Empty);
            for (var index = 0; index < prefab.transform.childCount; index++)
            {
                Transform variant = prefab.transform.GetChild(index);
                Assert.That(variant.gameObject.activeSelf, Is.False, variant.name);
                Assert.That(variant.GetComponentsInChildren<MeshRenderer>(true), Is.Not.Empty, variant.name);
            }
        }

        [Test]
        public void VisualSet_DoesNotDependOnIgnoredArtSources()
        {
            string[] dependencies = AssetDatabase.GetDependencies(PrefabPath, true);
            Assert.That(dependencies.Where(path => path.StartsWith("Assets/Art/", StringComparison.Ordinal)),
                Is.Empty);
        }

        [Test]
        public void OverlayHidesBaseStageRenderersWithoutDisablingCollisionOrOtherMaps()
        {
            var stage = new GameObject("SharedStage");
            var otherMap = GameObject.CreatePrimitive(PrimitiveType.Cube);
            otherMap.name = "EastBoundary";
            var controller = new SurvivorArenaPresentationController();
            try
            {
                var wall = AddStagePrimitive(stage, "EastBoundary");
                var ground = AddStagePrimitive(stage, "Ground");
                var decor = AddStagePrimitive(stage, "OtherDecoration");
                SetStage(controller, stage.transform);
                Invoke(controller, "HideBaseArena");
                Assert.That(wall.GetComponent<Renderer>().enabled, Is.False);
                Assert.That(ground.GetComponent<Renderer>().enabled, Is.False);
                Assert.That(wall.GetComponent<Collider>().enabled, Is.True);
                Assert.That(ground.GetComponent<Collider>().enabled, Is.True);
                Assert.That(decor.GetComponent<Renderer>().enabled, Is.True);
                Assert.That(otherMap.GetComponent<Renderer>().enabled, Is.True);
            }
            finally { controller.End(); UnityEngine.Object.DestroyImmediate(stage); UnityEngine.Object.DestroyImmediate(otherMap); }
        }

        [Test]
        public void OverlayReleaseRestoresOriginalVisibilityAfterRepeatedHide()
        {
            var stage = new GameObject("SharedStage");
            var controller = new SurvivorArenaPresentationController();
            try
            {
                var visible = AddStagePrimitive(stage, "NorthBoundary").GetComponent<Renderer>();
                var hidden = AddStagePrimitive(stage, "SouthBoundary").GetComponent<Renderer>();
                hidden.enabled = false;
                SetStage(controller, stage.transform);
                Invoke(controller, "HideBaseArena");
                Invoke(controller, "HideBaseArena");
                Invoke(controller, "RestoreBaseArena");
                Assert.That(visible.enabled, Is.True);
                Assert.That(hidden.enabled, Is.False, "恢复原始状态，不能强制打开原本隐藏的物件");
                Invoke(controller, "RestoreBaseArena");
                Assert.That(visible.enabled, Is.True);
            }
            finally { controller.End(); UnityEngine.Object.DestroyImmediate(stage); }
        }

        private static GameObject AddStagePrimitive(GameObject stage, string name)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name; obj.transform.SetParent(stage.transform, false); return obj;
        }

        private static void SetStage(SurvivorArenaPresentationController controller, Transform stage)
        {
            var field = typeof(SurvivorArenaPresentationController).GetField("baseArenaRoot", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null); field.SetValue(controller, stage);
        }

        private static void Invoke(SurvivorArenaPresentationController controller, string method)
        {
            var member = typeof(SurvivorArenaPresentationController).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(member, Is.Not.Null); member.Invoke(controller, null);
        }

    }
}
