using System;
using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>敌人入场管理，负责安排敌人刷新位置、入场动作和活动队列。</summary>
    public sealed class SurvivorEnemyEntrySystem : AbstractSystem
    {
        /// <summary>已验证的幸存者刷怪配置。</summary>
        private SurvivorConfiguration config;
        /// <summary>竞技场安全边界与敌人基础半径。</summary>
        private float halfWidth, halfHeight, enemyContactRadius;
        /// <summary>爬出刷点要避开的正式障碍。</summary>
        private IReadOnlyList<ArcadeObstacleDefinition> obstacles = Array.Empty<ArcadeObstacleDefinition>();
        /// <summary>由敌人系统提供的只读整段导航可达性查询。</summary>
        private Func<float, Vector2, Vector2, bool> validatePath;
        private SurvivorEnemyEntryModel Model => this.GetModel<SurvivorEnemyEntryModel>();

        protected override void OnInit() { }
        protected override void OnDeinit() => Stop();

        /// <summary>设置敌人出现位置和身体动作数据；能否到达由敌人系统检查。</summary>
        internal void Configure(SurvivorConfiguration survivor, SurvivorEnemyRoster roster,
            Dictionary<string, EnemyConfigDefinition> enemyConfigs, float arenaHalfWidth, float arenaHalfHeight,
            float baseEnemyRadius, IReadOnlyList<ArcadeObstacleDefinition> arenaObstacles,
            Func<float, Vector2, Vector2, bool> pathValidator)
        {
            config = survivor ?? throw new ArgumentNullException(nameof(survivor));
            if (roster == null) throw new ArgumentNullException(nameof(roster));
            if (enemyConfigs == null) throw new ArgumentNullException(nameof(enemyConfigs));
            halfWidth = arenaHalfWidth;
            halfHeight = arenaHalfHeight;
            enemyContactRadius = baseEnemyRadius;
            obstacles = arenaObstacles ?? Array.Empty<ArcadeObstacleDefinition>();
            validatePath = pathValidator ?? throw new ArgumentNullException(nameof(pathValidator));

            Model.Crawls.Clear();
            Model.ActiveIds.Clear();
            Model.HitPoses.Clear();
            Model.VisualScales.Clear();
            var provider = this.GetUtility<IRuntimeConfigProvider>();
            foreach (var shape in roster.Entries)
            {
                if (!enemyConfigs.TryGetValue(shape.EnemyId, out var definition))
                    throw new InvalidOperationException("幸存者敌人动作配置缺失：" + shape.EnemyId);
                if (!provider.TryGetDockHitPose(definition.PrefabAddress, out var poses, out var error))
                    throw new InvalidOperationException(error);
                Model.HitPoses.Add(shape.EnemyId, poses);
                Model.VisualScales.Add(shape.EnemyId, shape.VisualScale);
            }
        }

        /// <summary>从玩家附近有界抽样完整爬行路径，优先使用符合方向要求的有效起点。</summary>
        internal bool TrySampleSpawn(float radius, Vector2 player, float minimumDistance,
            out SurvivorGroundEntryState state, Func<Vector2, bool> prefersPosition = null)
        {
            state = default;
            if (config == null || validatePath == null || radius <= 0) return false;
            for (int attempt = 0; attempt < 64; attempt++)
            {
                float angle = (float)Model.Random.NextDouble() * Mathf.PI * 2;
                float range = minimumDistance + 1 + (float)Model.Random.NextDouble() * 8;
                var origin = player + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * range;
                var forward = (player - origin).normalized;
                var end = origin + forward * SurvivorGroundEntryRules.CrawlDistance(SurvivorGroundEntryRules.TotalSeconds);
                float clearance = Mathf.Max(radius, .9f * radius / enemyContactRadius);
                if (Vector2.Distance(end, player) < minimumDistance || !validatePath(radius, origin, end) ||
                    !HasClearance(origin, clearance) || !HasClearance(end, clearance)) continue;
                var candidate = new SurvivorGroundEntryState
                {
                    Started = true,
                    StartX = origin.x,
                    StartZ = origin.y,
                    ForwardX = forward.x,
                    ForwardZ = forward.y,
                };
                if (prefersPosition == null || prefersPosition(origin))
                {
                    state = candidate;
                    return true;
                }
                if (!state.Started) state = candidate;
            }
            return state.Started;
        }

        private bool HasClearance(Vector2 point, float clearance)
        {
            if (Mathf.Abs(point.x) > halfWidth - clearance || Mathf.Abs(point.y) > halfHeight - clearance) return false;
            foreach (var obstacle in obstacles)
                if (Mathf.Abs(point.x - obstacle.Center.x) < obstacle.HalfExtents.x + clearance &&
                    Mathf.Abs(point.y - obstacle.Center.y) < obstacle.HalfExtents.y + clearance) return false;
            return true;
        }

        /// <summary>用稳定编号登记出生进度，后续不把玩法状态塞回通用敌人实体。</summary>
        internal void Track(int enemyId, SurvivorGroundEntryState state)
        {
            if (enemyId > 0 && state.Started) Model.Crawls[enemyId] = state;
        }

        /// <summary>推进指定敌人的爬出并返回旧规则使用的本帧追击资格。</summary>
        internal bool Advance(int enemyId, float deltaTime, out Vector2 position)
        {
            position = default;
            if (!Model.Crawls.TryGetValue(enemyId, out var state) || !SurvivorGroundEntryRules.Advance(ref state, deltaTime))
                return false;
            Model.Crawls[enemyId] = state;
            position = SurvivorGroundEntryRules.Position(state);
            return true;
        }

        /// <summary>按稳定编号读取表现所需的不可变值副本。</summary>
        internal bool TryGetState(int enemyId, out SurvivorGroundEntryState state)
            => Model.Crawls.TryGetValue(enemyId, out state);

        /// <summary>判断敌人是否仍在爬出阶段。</summary>
        internal bool IsActive(int enemyId)
            => Model.Crawls.TryGetValue(enemyId, out var state) && state.Active;

        /// <summary>清理敌人死亡或无奖励移除后的爬出记录。</summary>
        internal void Remove(int enemyId) => Model.Crawls.Remove(enemyId);

        /// <summary>暴露活动爬出 ID 到复用缓冲，供敌人空间索引补齐弹丸候选。</summary>
        internal void AppendActiveIds(List<int> targetIds)
        {
            foreach (int id in Model.ActiveIds)
                if (!targetIds.Contains(id)) targetIds.Add(id);
        }

        /// <summary>在敌人阶段结束时生成一次爬出候选，避免每个弹丸查询全扫状态字典。</summary>
        internal void RebuildActiveIds()
        {
            Model.ActiveIds.Clear();
            foreach (var pair in Model.Crawls)if(pair.Value.Active)Model.ActiveIds.Add(pair.Key);
        }

        /// <summary>敌人站稳后按位置判定命中；爬出时也会检查动作中的身体位置。</summary>
        internal bool TryBodySweep(int enemyId, string configId, Vector2 position, Vector2 from, Vector2 to,
            float height, out float fraction)
        {
            fraction = 0;
            if (!Model.Crawls.TryGetValue(enemyId, out var state) || !state.Active) return false;
            if (!Model.HitPoses.TryGetValue(configId ?? string.Empty, out var poses))
                throw new InvalidOperationException("幸存者爬出身体配置未准备：" + configId);
            var scale = Model.VisualScales.TryGetValue(configId ?? string.Empty, out var foundScale) ? foundScale : Vector3.one;
            ArcadeHitPoint Local(Vector2 point)
            {
                var d = point - position;
                return new ArcadeHitPoint(d.x * state.ForwardZ - d.y * state.ForwardX,
                    height - SurvivorGroundEntryRules.ExtraDepth(state.Age) * scale.y,
                    d.x * state.ForwardX + d.y * state.ForwardZ);
            }
            ArcadeHitPoint Scale(ArcadeHitPoint point)
                => new ArcadeHitPoint(point.X * scale.x, point.Y * scale.y, point.Z * scale.z);

            var a = Local(from);
            var b = Local(to);
            double first = double.PositiveInfinity;
            for (int i = 0; i < poses.CapsulesPerFrame; i++)
            {
                var source = poses.Sample(SurvivorGroundEntryRules.ClipAge(state.Age), i);
                var capsule = new ArcadeHitCapsule(Scale(source.A), Scale(source.B),
                    source.Radius * Math.Max(scale.x, Math.Max(scale.y, scale.z)));
                if (ArcadeHitGeometry.TrySweepSphere(a, b, 0, capsule, out var hit)) first = Math.Min(first, hit);
            }
            if (double.IsInfinity(first)) return false;
            fraction = (float)first;
            return true;
        }

        /// <summary>保持现有瞄准规则：未爬出的敌人可瞄准，露出身体需通过采样扫掠。</summary>
        internal bool CanAimBody(int enemyId, string configId, Vector2 position, Vector2 origin, float height)
        {
            if (!Model.Crawls.TryGetValue(enemyId, out var state) || !state.Active) return true;
            return TryBodySweep(enemyId, configId, position, origin,
                position + (position - origin).normalized * 3, height, out _);
        }

        /// <summary>结束本局只清理敌人身份，不清除已校验的配置缓存。</summary>
        public void Stop() => Model.BeginRun();
    }
}
