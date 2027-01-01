using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>一局中环境天气与战斗预报共用的阶段。</summary>
    internal enum SurvivorWeatherPhase { Clear, Rain, Forecast, Storm, Fog }

    /// <summary>记录天气阶段，以及本次已锁定的落雷位置和时刻。</summary>
    public sealed class SurvivorWeatherModel : AbstractModel
    {
        internal SurvivorWeatherPhase Phase { get; set; }
        internal int ForecastSeconds { get; set; }
        internal int IssuedStrikes { get; set; }
        internal bool StrikePending { get; set; }
        internal Vector2 StrikeCenter { get; set; }
        internal double StrikeAt { get; set; }

        protected override void OnInit() => Reset();

        /// <summary>清除离场或新局时不再有效的预报和落雷。</summary>
        internal void Reset()
        {
            Phase = SurvivorWeatherPhase.Clear;
            ForecastSeconds = 0;
            IssuedStrikes = 0;
            StrikePending = false;
            StrikeCenter = default;
            StrikeAt = 0;
        }
    }
}
