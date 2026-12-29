using System;
using UnityEngine;
using QFramework;

namespace Game
{
    /// <summary>据点防守敌人目标规则，按实际距离选择最近的玩家、设施或据点目标。</summary>
    public sealed class DefenseEnemyTargetSystem : AbstractSystem
    {
        private DefenseRunModel Run => this.GetModel<DefenseRunModel>();
        private DefenseFacilityModel Facilities => this.GetModel<DefenseFacilityModel>();
        private DefensePlayerTargetState player;
        private DefenseTargetState baseTarget;

        protected override void OnInit() { }

        protected override void OnDeinit() => Stop();

        public void BeginRun(Vector2 basePosition, Vector2 playerPosition)
        {
            baseTarget = new DefenseTargetState(DefenseTargetKind.Base, "base", basePosition);
            player = new DefensePlayerTargetState(playerPosition);
        }

        public void Stop()
        {
            player = null;
            baseTarget = default;
        }

        public void SetPlayerPosition(Vector2 position)
        {
            if (player != null) player.Position = position;
        }

        /// <summary>读取最近有效目标；被摧毁或不存在的设施不会进入候选。</summary>
        public bool TryGetNearestTarget(Vector2 enemyPosition, out DefenseTargetState target)
        {
            target = default;
            if (!Run.Active) return false;
            var found = false;
            var bestDistance = float.MaxValue;
            if (Run.BaseHealth > 0) Consider(baseTarget, enemyPosition, ref found, ref bestDistance, ref target);
            if (player != null) Consider(new DefenseTargetState(DefenseTargetKind.Player, "player", player.Position), enemyPosition, ref found, ref bestDistance, ref target);
            foreach (var facility in Facilities.Facilities.Values)
            {
                if (facility.Health <= 0 || !Facilities.BuildPoints.TryGetValue(facility.PointId, out var point)) continue;
                Consider(new DefenseTargetState(DefenseTargetKind.Facility, facility.InstanceId, point.Position), enemyPosition, ref found, ref bestDistance, ref target);
            }
            return found;
        }

        private static void Consider(DefenseTargetState candidate, Vector2 origin, ref bool found, ref float bestDistance, ref DefenseTargetState target)
        {
            if (string.IsNullOrEmpty(candidate.Id)) return;
            var distance = (candidate.Position - origin).sqrMagnitude;
            if (found && distance >= bestDistance) return;
            found = true;
            bestDistance = distance;
            target = candidate;
        }
    }

    /// <summary>据点防守敌人的目标类型和稳定 ID。</summary>
    public readonly struct DefenseTargetState
    {
        public DefenseTargetState(DefenseTargetKind kind, string id, Vector2 position)
        { Kind = kind; Id = id; Position = position; }
        public DefenseTargetKind Kind { get; }
        public string Id { get; }
        public Vector2 Position { get; }
    }

    public enum DefenseTargetKind
    {
        Player,
        Facility,
        Base,
    }

    internal sealed class DefensePlayerTargetState
    {
        internal DefensePlayerTargetState(Vector2 position) => Position = position;
        internal Vector2 Position;
    }
}
