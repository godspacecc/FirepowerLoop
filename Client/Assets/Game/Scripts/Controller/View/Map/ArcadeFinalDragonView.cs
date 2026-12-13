using System;
using UnityEngine;

namespace Game
{
    /// <summary>街机终局巨龙表现，负责更新巨龙的关节动画。</summary>
    public sealed class ArcadeFinalDragonView : MonoBehaviour
    {
        [SerializeField] private AnimationClip[] poses=Array.Empty<AnimationClip>();
        private static readonly string[] Required={"Idle","Move","Windup","Charge","Roar","Wings","RoarUpper","WingsUpper"};
        public bool IsReady=>poses!=null&&Array.TrueForAll(Required,name=>Array.Exists(poses,c=>c!=null&&c.name==name));
        /// <summary>按当前动作时间设置姿势；暂停或重复刷新不会让动作继续播放。</summary>
        public void SamplePose(string pose,float seconds)
        {
            if(float.IsNaN(seconds)||float.IsInfinity(seconds))return;
            foreach(var clip in poses)if(clip!=null&&clip.name==pose){clip.SampleAnimation(gameObject,Mathf.Clamp(seconds,0,clip.length));return;}
            throw new InvalidOperationException("终局小龙缺少正式片段："+pose);
        }
    }
}
