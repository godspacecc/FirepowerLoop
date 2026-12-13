using System;
using UnityEngine;
namespace Game
{
    /// <summary>幸存者爆炸表现，负责显示短时爆燃效果。</summary>
    public sealed class SurvivorBlastView : MonoBehaviour
    {
        /// <summary>采用版闪光、爆燃和短烟，由正式Prefab显式绑定。</summary>
        [SerializeField] private ParticleSystem[] particles=Array.Empty<ParticleSystem>();
        /// <summary>爆炸效果时长与游戏规则一致，用于换算画面播放时间。</summary>
        private const float PresentationSeconds=.4f;
        /// <summary>本次租用已采样时间；反向采样或回池后从零重新开始。</summary>
        private float sampledSeconds;
        private bool sampled;
        /// <summary>启用和回收均清空粒子，世界空间烟雾不能跨位置或地图残留。</summary>
        private void OnEnable()=>ResetForReuse();
        private void OnDisable()=>ResetForReuse();
        /// <summary>进度不变时不推进粒子；只随对局时间更新爆炸画面。</summary>
        public void Apply(Vector3 position,float radius,float progress)
        {
            if(radius<=0||float.IsNaN(radius)||float.IsInfinity(radius)||float.IsNaN(progress)||float.IsInfinity(progress))return;
            transform.position=position+Vector3.up*.75f;
            transform.localScale=Vector3.one*Mathf.Clamp(radius/2.8f,.35f,2f);
            float target=Mathf.Clamp01(progress)*PresentationSeconds;
            bool restart=!sampled||target<sampledSeconds;
            if(!restart&&target==sampledSeconds)return;
            float delta=restart?target:target-sampledSeconds;
            foreach(var system in particles)
            {
                system.Simulate(delta,false,restart,false);
                system.Pause(false);
            }
            sampled=true;sampledSeconds=target;
        }
        /// <summary>开局前检查爆炸粒子和材质资源；缺少资源时不开始对局。</summary>
        public bool Validate(out string error)
        {
            error=null;
            if(particles==null||particles.Length!=3){error="幸存者短爆燃需要闪光、爆燃及短烟三项";return false;}
            foreach(var system in particles)
            {
                if(system==null||!system.transform.IsChildOf(transform)){error="幸存者爆燃粒子引用缺失或不属于模板";return false;}
                var renderer=system.GetComponent<ParticleSystemRenderer>();
                if(system.main.loop||system.main.playOnAwake||renderer==null||renderer.sharedMaterial==null||renderer.sharedMaterial.shader==null){error="幸存者爆燃自动时钟或材质引用无效";return false;}
            }
            return true;
        }
        /// <summary>回池只清理表现状态，不修改材质、规则或共享资源。</summary>
        public void ResetForReuse()
        {
            sampled=false;sampledSeconds=0;
            if(particles==null)return;
            foreach(var system in particles)if(system!=null)system.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
