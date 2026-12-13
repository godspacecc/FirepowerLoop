using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Tests
{
    /// <summary>验证正式冲刺表现的方向、独立角色与生命周期，不改变战斗规则。</summary>
    public sealed class ArcadeDashVisualTests
    {
        private GameObject root;
        private object effect;
        private Type type;
        [SetUp] public void Setup()
        {
            type=typeof(SurvivorPlayerPresentationController).Assembly.GetType("Game.SurvivorDashPresentation");
            Assert.NotNull(type,"缺少独立冲刺表现");
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Arcade/VFX/Dash/Dash.prefab");
            Assert.NotNull(prefab);
            root=new GameObject("DashTestRoot");
            effect=Activator.CreateInstance(type,root.transform,prefab.transform);
        }
        private void Call(string method,params object[] args)=>type.GetMethod(method,BindingFlags.Public|BindingFlags.Instance).Invoke(effect,args);
        private void Set(Vector2 position,Vector2 direction,float remaining,bool visible=true)=>Call("Set",position,direction,remaining,visible);
        [TearDown] public void Cleanup(){(effect as IDisposable)?.Dispose();if(root!=null)Object.DestroyImmediate(root);}
        [Test] public void DirectionStaysLockedAndRepeatedSnapshotsDoNotRestartBurst()
        {
            Set(new Vector2(2,3),Vector2.right,.28f);Call("Tick",.1f);
            var instance=root.transform.GetChild(0);
            Assert.Less(Vector3.Distance(instance.forward,Vector3.right),.001f);
            Set(new Vector2(3,3),Vector2.up,.18f);
            Assert.False(instance.Find("Burst").gameObject.activeSelf);
            Assert.Less(Vector3.Distance(instance.forward,Vector3.right),.001f);
            Assert.AreEqual(new Vector3(3,.12f,3),instance.localPosition);
        }
        [Test] public void PausedTimeFreezesAndMissingSnapshotsCannotLeavePermanentTrail()
        {
            Set(Vector2.zero,Vector2.up,.28f);Call("Tick",.04f);
            var burst=root.transform.GetChild(0).Find("Burst");var scale=burst.localScale;
            Call("Tick",0f);Assert.AreEqual(scale,burst.localScale);
            Call("Tick",1f);Assert.False(root.transform.GetChild(0).gameObject.activeSelf);
            Set(Vector2.zero,Vector2.up,.28f);
            Assert.False(root.transform.GetChild(0).gameObject.activeSelf,"相同旧状态不能复活已结束的尾迹");
        }
        [Test] public void NewDashReusesSlotAndRemovalDisposesOwnedObjects()
        {
            Set(Vector2.zero,Vector2.up,.28f);Call("Tick",.3f);Set(Vector2.zero,Vector2.up,0f);
            Set(Vector2.one,Vector2.right,.28f);
            Assert.AreEqual(1,root.transform.childCount);Assert.True(root.transform.GetChild(0).Find("Burst").gameObject.activeSelf);
            Call("Remove");Assert.AreEqual(0,root.transform.childCount);
        }
        [Test] public void EndingLeavesDetachedFragmentsInsteadOfFullSpeedBands()
        {
            Set(Vector2.zero,Vector2.up,.28f);Call("Tick",.34f);
            var instance=root.transform.GetChild(0);
            Assert.False(instance.Find("Ribbons").gameObject.activeSelf,"结束后不应保留完整速度带");
            Assert.True(instance.Find("Fragments").gameObject.activeSelf);
            Call("Tick",.2f);Assert.False(instance.gameObject.activeSelf);
        }
        [Test] public void FormalTemplateHasNoGameplayOrAutomaticUpdateComponents()
        {
            var kit=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/SceneObjects/Arcade/ArcadeObstacleVisualSet.prefab");
            var template=kit.transform.Find("Content/Dash");Assert.NotNull(template);
            Assert.IsEmpty(template.GetComponentsInChildren<Collider>(true));Assert.IsEmpty(template.GetComponentsInChildren<MonoBehaviour>(true));
            foreach(var r in template.GetComponentsInChildren<Renderer>(true))foreach(var m in r.sharedMaterials){Assert.NotNull(m);Assert.NotNull(m.shader);}
        }
    }
}
