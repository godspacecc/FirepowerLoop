using System;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>敌人光环，负责触发范围效果并在敌人离场时清理相关状态。</summary>
    public sealed class SurvivorEnemyAuraSystem : AbstractSystem
    {
        /// <summary>本局敌人光环效果配置。</summary>
        private SurvivorConfiguration config;
        private SurvivorEnemyAuraModel Model => this.GetModel<SurvivorEnemyAuraModel>();
        private SurvivorEnemySystem Enemies => this.GetSystem<SurvivorEnemySystem>();

        protected override void OnInit() { }
        protected override void OnDeinit() => Stop();

        /// <summary>设置本局要使用的光环效果配置。</summary>
        public void Configure(SurvivorConfiguration survivor)
        {
            config = survivor ?? throw new ArgumentNullException(nameof(survivor));
            Stop();
        }

        /// <summary>更新敌人光环，并对范围内的敌人施加效果。</summary>
        public void Tick(float deltaTime)
        {
            if (config == null || deltaTime <= 0 || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;
            Enemies.CopyEnemyIds(Model.EnemyIds);
            foreach (int sourceId in Model.EnemyIds)
            {
                if (!Enemies.TryGetTarget(sourceId, out var source) || source.Health <= 0 || source.GroundEntryActive ||
                    !Enemies.TryGetEnemyShape(source.ConfigId, out var shape) || shape.SpecialKind != "StatusAura") continue;
                var application = config.FindEffectApplication("EnemyAura", shape.Id, "AuraPulse");
                if (application == null) continue;
                int pulses = AdvancePulse(sourceId, deltaTime, shape.EnchantIntervalSeconds);
                if (pulses <= 0) continue;
                int pulseCap = application.Effect.StackPolicy == "CappedPool"
                    ? (int)Math.Min(int.MaxValue, Math.Ceiling(application.Effect.ValueCap / application.MagnitudeAtLevel(1)))
                    : application.Effect.MaxStacks;
                int grants = Math.Min(pulseCap, pulses);
                Enemies.CopyEnemyIds(Model.TargetIds);
                foreach (int targetId in Model.TargetIds)
                {
                    if (targetId == source.Id || !Enemies.TryGetTarget(targetId, out var target) || target.Health <= 0 ||
                        target.GroundEntryActive || (target.Position - source.Position).sqrMagnitude >
                        (double)shape.EnchantRadius * shape.EnchantRadius) continue;
                    var payload = new SurvivorStatusEffectPayload(application.Effect.Id,
                        application.DurationAtLevel(1), application.MagnitudeAtLevel(1), grants);
                    Enemies.ApplyEffectPayload(target.Id, payload);
                }
                Enemies.PlayEnchantPulse(source.Id, application.DisplayKind, source.Position, shape.EnchantRadius);
            }
        }

        internal int AdvancePulse(int sourceId, float deltaTime, float intervalSeconds)
        {
            if (deltaTime <= 0 || intervalSeconds <= 0 || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) ||
                float.IsNaN(intervalSeconds) || float.IsInfinity(intervalSeconds)) return 0;
            Model.ElapsedBySource.TryGetValue(sourceId, out double elapsed);
            elapsed += deltaTime;
            if (elapsed < intervalSeconds)
            {
                Model.ElapsedBySource[sourceId] = elapsed;
                return 0;
            }
            double pulses = Math.Floor(elapsed / intervalSeconds);
            Model.ElapsedBySource[sourceId] = elapsed % intervalSeconds;
            return (int)Math.Min(int.MaxValue, pulses);
        }

        /// <summary>结束本局并清除旧实体编号对应的所有光环计时。</summary>
        public void Stop() => Model.BeginRun();

        /// <summary>移除敌人时清除它的光环计时，避免新敌人继承旧计时。</summary>
        internal void RemoveSource(int sourceId) => Model.ElapsedBySource.Remove(sourceId);
    }
}
