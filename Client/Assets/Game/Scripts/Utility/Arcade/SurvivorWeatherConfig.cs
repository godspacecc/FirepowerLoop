using System;

namespace Game
{
    /// <summary>经校验的幸存者场地天气时序和落雷参数。</summary>
    internal sealed class SurvivorWeatherConfig
    {
        internal readonly int ArenaNumber, StrikeCount, StrikeDamage;
        internal readonly float RainAt, ForecastAt, StormAt, StormEnd;
        internal readonly float FirstStrikeAt, StrikeInterval, StrikeWarning, StrikeRadius;
        internal readonly float FogAt, FogEnd;

        private SurvivorWeatherConfig(SurvivorRuleConfig row)
        {
            ArenaNumber = row.WeatherArenaNumber;
            RainAt = row.WeatherRainAt;
            ForecastAt = row.WeatherForecastAt;
            StormAt = row.WeatherStormAt;
            StormEnd = row.WeatherStormEnd;
            FirstStrikeAt = row.WeatherFirstStrikeAt;
            StrikeInterval = row.WeatherStrikeInterval;
            StrikeCount = row.WeatherStrikeCount;
            StrikeWarning = row.WeatherStrikeWarning;
            StrikeRadius = row.WeatherStrikeRadius;
            StrikeDamage = row.WeatherStrikeDamage;
            FogAt = row.WeatherFogAt;
            FogEnd = row.WeatherFogEnd;
        }

        /// <summary>检查场地和时间窗口，确保每次预警及命中都能在雷暴期间结束。</summary>
        internal static SurvivorWeatherConfig Read(SurvivorRuleConfig row, Tables tables)
        {
            if (row.WeatherArenaNumber == 0) return null;
            var weather = new SurvivorWeatherConfig(row);
            double lastStrike = weather.FirstStrikeAt + (double)weather.StrikeInterval * (weather.StrikeCount - 1);
            if (tables.TbArcadeArena.GetOrDefault(weather.ArenaNumber) == null ||
                !(weather.RainAt > 0 && weather.RainAt < weather.ForecastAt &&
                  weather.ForecastAt < weather.StormAt && weather.StormAt <= weather.FirstStrikeAt &&
                  lastStrike + weather.StrikeWarning <= weather.StormEnd) ||
                float.IsInfinity(weather.StormEnd) || weather.StrikeCount < 1 ||
                !(weather.StrikeWarning > 0 && weather.StrikeInterval > weather.StrikeWarning &&
                  weather.StrikeRadius > 0) || float.IsInfinity(weather.StrikeRadius) ||
                float.IsInfinity(weather.StrikeInterval) || weather.StrikeDamage < 1)
            {
                throw new ArgumentException("幸存者天气场地、时序或落雷参数无效");
            }
            if ((weather.FogAt != 0 || weather.FogEnd != 0) &&
                !(weather.FogAt >= weather.StormEnd && weather.FogAt < weather.FogEnd &&
                  !float.IsInfinity(weather.FogEnd)))
                throw new ArgumentException("幸存者大雾须在雷暴结束后开始，且结束时间晚于开始时间");
            return weather;
        }
    }
}
