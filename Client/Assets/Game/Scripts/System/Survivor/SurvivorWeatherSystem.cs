using System;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>按现有对局实战时间推进天气，通过战斗入口结算落雷。</summary>
    public sealed class SurvivorWeatherSystem : AbstractSystem
    {
        private readonly List<int> targets = new();
        private SurvivorWeatherConfig configuration;
        private SurvivorWeatherModel Model => this.GetModel<SurvivorWeatherModel>();
        internal bool Active => configuration != null;
        internal float Radius => configuration?.StrikeRadius ?? 0f;
        internal SurvivorWeatherModel Presentation => Model;
        internal int ForecastSeconds => Model.ForecastSeconds;

        protected override void OnInit() { }

        /// <summary>只有街机幸存者指定场地开启天气。</summary>
        internal void Begin(SurvivorWeatherConfig weather, int arenaNumber, bool isDefense)
        {
            Stop();
            if (!isDefense && weather?.ArenaNumber == arenaNumber) configuration = weather;
        }

        /// <summary>结算或退场时取消尚未发生的落雷。</summary>
        internal void Stop()
        {
            configuration = null;
            Model.Reset();
            targets.Clear();
        }

        /// <summary>预报时锁定玩家坐标，到期时按圈内位置结算一次。</summary>
        internal void Advance(double elapsed, SurvivorPlayerSystem player, SurvivorEnemySystem enemies)
        {
            var weather = configuration;
            if (weather == null) return;
            var state = Model;
            if (elapsed < weather.RainAt) state.Phase = SurvivorWeatherPhase.Clear;
            else if (elapsed >= weather.FogAt && elapsed < weather.FogEnd) state.Phase = SurvivorWeatherPhase.Fog;
            else if (elapsed < weather.ForecastAt || elapsed >= weather.StormEnd) state.Phase = SurvivorWeatherPhase.Rain;
            else if (elapsed < weather.StormAt) state.Phase = SurvivorWeatherPhase.Forecast;
            else state.Phase = SurvivorWeatherPhase.Storm;
            state.ForecastSeconds = state.Phase == SurvivorWeatherPhase.Forecast
                ? (int)Math.Ceiling(weather.StormAt - elapsed) : 0;

            if (state.StrikePending && elapsed >= state.StrikeAt)
            {
                state.StrikePending = false;
                ApplyStrike(state.StrikeCenter, weather, player, enemies);
            }

            if (state.Phase == SurvivorWeatherPhase.Storm && !state.StrikePending &&
                state.IssuedStrikes < weather.StrikeCount &&
                elapsed >= weather.FirstStrikeAt + weather.StrikeInterval * state.IssuedStrikes)
            {
                state.IssuedStrikes++;
                state.StrikeCenter = player.Position;
                state.StrikeAt = elapsed + weather.StrikeWarning;
                state.StrikePending = true;
            }
        }

        /// <summary>复用空间索引筛选目标，伤害和死亡由现有战斗系统处理。</summary>
        private void ApplyStrike(Vector2 center, SurvivorWeatherConfig weather,
            SurvivorPlayerSystem player, SurvivorEnemySystem enemies)
        {
            float radius = weather.StrikeRadius;
            float radiusSquared = radius * radius;
            if ((player.Position - center).sqrMagnitude <= radiusSquared)
                player.TryApplyDamage(weather.StrikeDamage, center);
            enemies.QueryTargets(center, radius, targets);
            foreach (int id in targets)
            {
                if (enemies.TryGetTarget(id, out var enemy) && (enemy.Position - center).sqrMagnitude <= radiusSquared)
                    enemies.ApplyDamage(id, weather.StrikeDamage, center);
            }
            targets.Clear();
        }
    }
}
