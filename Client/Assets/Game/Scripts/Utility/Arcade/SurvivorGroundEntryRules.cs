using FirepowerLoop.Arcade;
using UnityEngine;
namespace Game
{
    /// <summary>记录主角从地面洞口爬出的进度和移动方向。</summary>
    public struct SurvivorGroundEntryState
    {
        /// <summary>是否已经开始爬出动作。</summary>
        public bool Started;
        /// <summary>动作经过时间、洞口位置和爬出方向。</summary>
        public float Age,StartX,StartZ,ForwardX,ForwardZ;
        public bool Active=>Started&&Age<SurvivorGroundEntryRules.TotalSeconds;
    }
    /// <summary>计算主角从洞口爬出时的动作进度、位置和地下深度。</summary>
    public static class SurvivorGroundEntryRules
    {
        public const float WarningSeconds=.8f,TotalSeconds=5.2f;
        /// <summary>返回爬出动作对应的动画时间，不包含游向岸边的动作。</summary>
        public static float ClipAge(float age)
        {
            if(age<.8f)return 2.1f;
            if(age<1.6f)return Mathf.Lerp(2.1f,2.9f,Mathf.SmoothStep(0,1,(age-.8f)/.8f));
            if(age<2.1f)return 2.9f+Mathf.Sin((age-1.6f)*Mathf.PI/.5f)*.035f;
            if(age<3.1f)return Mathf.Lerp(2.9f,4.05f,Mathf.SmoothStep(0,1,age-2.1f));
            if(age<3.55f)return 4.05f-Mathf.Sin((age-3.1f)*Mathf.PI/.45f)*.06f;
            return Mathf.Lerp(4.05f,5.75f,Mathf.SmoothStep(0,1,(age-3.55f)/1.65f));
        }
        /// <summary>计算主角仍在地下的深度；爬出时深度逐渐归零。</summary>
        public static float ExtraDepth(float age)=>-1.1f*(1-Mathf.SmoothStep(0,1,Mathf.Clamp01((age-.6f)/1f)));
        /// <summary>计算爬出动作进行到当前时间时，主角已经移动的距离。</summary>
        public static float CrawlDistance(float age)=>12.55f-ArcadeDockSeaEntryRules.Sample(ClipAge(age)).X;
        public static Vector2 Position(SurvivorGroundEntryState state)=>new Vector2(state.StartX,state.StartZ)+new Vector2(state.ForwardX,state.ForwardZ)*CrawlDistance(state.Age);
        /// <summary>推进爬出动作；动作完成前仍处于登场状态。</summary>
        public static bool Advance(ref SurvivorGroundEntryState state,float seconds)
        {
            if(!state.Active)return false;
            if(!float.IsNaN(seconds)&&!float.IsInfinity(seconds)&&seconds>0)state.Age=Mathf.Min(TotalSeconds,state.Age+seconds);
            return true;
        }
        public static bool Valid(SurvivorGroundEntryState state)=>state.Started&&ArcadeDockSeaEntryRules.Finite(state.Age)&&state.Age>=0&&state.Age<=TotalSeconds&&
            ArcadeDockSeaEntryRules.Finite(state.ForwardX)&&ArcadeDockSeaEntryRules.Finite(state.ForwardZ)&&Mathf.Abs(state.ForwardX*state.ForwardX+state.ForwardZ*state.ForwardZ-1)<.002f;
    }
}
