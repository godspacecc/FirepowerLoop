using System;
namespace Game
{
    /// <summary>共享昼夜进度，让攻击范围和照明使用同一权威时钟。</summary>
    public static class SurvivorDayNightRules
    {
        /// <summary>一昼夜固定为六分钟。</summary>
        public const float CycleSeconds=360f;
        /// <summary>白天零、深夜一的平滑余弦权重。</summary>
        public static float NightWeight(double elapsed)=>(float)((1-Math.Cos(elapsed/CycleSeconds*Math.PI*2))*.5);
        /// <summary>玩家灯在黄昏达到半强度，随后平滑降至深夜的35%，白天关闭。</summary>
        public static float PlayerLightWeight(float night)
        {
            night=Math.Max(0,Math.Min(1,night));
            float phase=night<=.5f?night*2:(night-.5f)*2;
            float smooth=phase*phase*(3-2*phase);
            return night<=.5f?.5f*smooth:.5f+(.35f-.5f)*smooth;
        }
        /// <summary>按昼夜权重插值主角有效攻击半径。</summary>
        public static float Range(float day,float night,double elapsed)=>day+(night-day)*NightWeight(elapsed);
    }
}
