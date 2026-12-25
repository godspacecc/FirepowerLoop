using System;
namespace Game
{
    /// <summary>根据对局时间计算昼夜变化、主角灯光和攻击范围。</summary>
    public static class SurvivorDayNightRules
    {
        /// <summary>完整昼夜循环使用 1440 个对局秒，每个对局秒对应游戏内一分钟。</summary>
        public const float CycleSeconds=1440f;
        /// <summary>返回当前夜晚程度：白天为0，深夜为1，中间平滑变化。</summary>
        public static float NightWeight(double elapsed)=>(float)((1-Math.Cos(elapsed/CycleSeconds*Math.PI*2))*.5);
        /// <summary>计算主角灯光亮度：白天关闭，黄昏逐渐变亮，深夜降为较暗亮度。</summary>
        public static float PlayerLightWeight(float night)
        {
            night=Math.Max(0,Math.Min(1,night));
            float phase=night<=.5f?night*2:(night-.5f)*2;
            float smooth=phase*phase*(3-2*phase);
            return night<=.5f?.5f*smooth:.5f+(.35f-.5f)*smooth;
        }
        /// <summary>在白天和夜晚的攻击范围之间按当前时间平滑变化。</summary>
        public static float Range(float day,float night,double elapsed)=>day+(night-day)*NightWeight(elapsed);
    }
}
