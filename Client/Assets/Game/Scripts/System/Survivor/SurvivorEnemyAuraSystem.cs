using System;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>独立推进敌人光环，并通过配置的状态效果载荷强化附近盟友。</summary>
    public sealed class SurvivorEnemyAuraSystem : AbstractSystem
    {
        /// <summary>权威状态效果应用表的已校验投影。</summary>
        private SurvivorConfiguration config;
        private SurvivorEnemyAuraModel Model => this.GetModel<SurvivorEnemyAuraModel>();
        private SurvivorEnemySystem Enemies => this.GetSystem<SurvivorEnemySystem>();

        protected override void OnInit() { }
        protected override void OnDeinit() => Stop();

        /// <summary>绑定已校验的状态效果应用配置。</summary>
        public void Configure(SurvivorConfiguration survivor)
        {
            config = survivor ?? throw new ArgumentNullException(nameof(survivor));
            Stop();
        }

        /// <summary>推进光环来源并按稳定敌人 ID 处理范围内目标。</summary>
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

        /// <summary>敌人移除时清掉其独立光环时钟，避免稳定编号被复用后继承进度。</summary>
        internal void RemoveSource(int sourceId) => Model.ElapsedBySource.Remove(sourceId);
    }
}
