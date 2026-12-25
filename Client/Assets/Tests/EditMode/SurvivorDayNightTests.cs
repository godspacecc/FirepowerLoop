using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>昼夜投影必须循环、冻结并归还原场景灯光，不能污染其它模式。</summary>
    public sealed class SurvivorDayNightTests
    {
        private SurvivorArenaPresentationController view;
        private GameObject root, originalObject;
        private Light original, oldSun;
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        [SetUp] public void Setup()
        {
            oldSun = RenderSettings.sun;
            originalObject = new GameObject("ExistingDayLight", typeof(Light));
            original = originalObject.GetComponent<Light>(); original.type = LightType.Directional;
            original.intensity = .77f; RenderSettings.sun = original;
            root = new GameObject("DayNightTestRoot"); view = new SurvivorArenaPresentationController();
            typeof(SurvivorArenaPresentationController).GetField("root", Hidden).SetValue(view, root);
        }
        [TearDown] public void Cleanup()
        {
            view.End(); Object.DestroyImmediate(originalObject); RenderSettings.sun = oldSun;
        }
        private void Sample(double seconds)
        {
            float night=SurvivorDayNightRules.NightWeight(seconds);
            view.SetSurvivorTime(seconds);
            view.SetSurvivorVisibility(night,24-12*night,new Vector2(3,4));
        }
        [Test] public void MidnightMatchesApprovedEveningLightAndNewCycleReturnsToDay()
        {
            view.BeginSurvivorDayNight(); Sample(0);
            var sun = RenderSettings.sun; float day = sun.intensity; var color = sun.color;
            Sample(720);
            var sky = root.transform.Find("SurvivorSkyFill").GetComponent<Light>();
            Assert.That(sun.intensity, Is.LessThan(day));
            Assert.That(sun.intensity, Is.EqualTo(.12044f).Within(.0001f));
            Assert.That(sky.intensity, Is.EqualTo(.05186f).Within(.0001f));
            Assert.That(sun.color, Is.EqualTo(new Color(.74f,.615f,.66f)));
            Assert.That(Quaternion.Angle(sun.transform.rotation, Quaternion.Euler(34,-45,0)), Is.LessThan(.01f));
            Sample(1440); Assert.That(sun.intensity, Is.EqualTo(day).Within(.0001)); Assert.That(sun.color, Is.EqualTo(color));
        }
        [Test] public void RepeatedAuthorityTimeFreezesLightAndPhaseBoundaryIsContinuous()
        {
            view.BeginSurvivorDayNight(); Sample(719.999);
            var sun = RenderSettings.sun; var color = sun.color; float brightness = sun.intensity;
            Sample(719.999); Assert.That(sun.intensity, Is.EqualTo(brightness)); Assert.That(sun.color, Is.EqualTo(color));
            Sample(720.001); Assert.That(Mathf.Abs(sun.intensity-brightness), Is.LessThan(.001f));
        }
        [Test] public void EndRestoresExistingLightAndDoesNotEnablePreviouslyDisabledLight()
        {
            original.enabled = false; view.BeginSurvivorDayNight(); Sample(720);
            Assert.That(RenderSettings.sun, Is.Not.EqualTo(original));
            view.End(); view.End(); Assert.That(RenderSettings.sun, Is.EqualTo(original));
            Assert.That(original.enabled, Is.False); Assert.That(original.intensity, Is.EqualTo(.77f));
        }
        [Test] public void EndRestoresAmbientAndReflectionAfterNight()
        {
            var mode=RenderSettings.ambientMode;var ambient=RenderSettings.ambientLight;
            float intensity=RenderSettings.ambientIntensity,reflection=RenderSettings.reflectionIntensity;
            view.BeginSurvivorDayNight();Sample(720);
            Assert.That(RenderSettings.ambientLight,Is.EqualTo(Color.Lerp(ambient,new Color(.055f,.075f,.11f),.8535534f)));
            Assert.That(RenderSettings.ambientIntensity,Is.EqualTo(Mathf.Lerp(intensity,.22f,.8535534f)).Within(.0001f));
            Assert.That(RenderSettings.reflectionIntensity,Is.EqualTo(reflection*.1464466f).Within(.0001f));
            view.End();Assert.That(RenderSettings.ambientMode,Is.EqualTo(mode));Assert.That(RenderSettings.ambientLight,Is.EqualTo(ambient));
            Assert.That(RenderSettings.ambientIntensity,Is.EqualTo(intensity));Assert.That(RenderSettings.reflectionIntensity,Is.EqualTo(reflection));
        }
        [Test] public void OtherModesIgnoreTimeAndRepeatedSetupDoesNotLeakLights()
        {
            Sample(720); Assert.That(RenderSettings.sun, Is.EqualTo(original)); Assert.That(original.enabled, Is.True);
            view.BeginSurvivorDayNight(); Sample(720);
            view.BeginSurvivorDayNight(); Sample(0);
            Assert.That(root.GetComponentsInChildren<Light>().Length, Is.EqualTo(2));
            Assert.That(original.enabled, Is.False); view.End(); Assert.That(original.enabled, Is.True);
        }
    }
}
