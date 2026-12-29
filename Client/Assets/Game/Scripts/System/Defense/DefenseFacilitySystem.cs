using System;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>一次已结算的炮塔射击，提供独立于设施和敌人生命周期的表现坐标。</summary>
    internal readonly struct DefenseTurretFiredEvent
    {
        internal readonly Vector2 Origin;
        internal readonly Vector2 Target;

        internal DefenseTurretFiredEvent(Vector2 origin, Vector2 target)
        {
            Origin = origin;
            Target = target;
        }
    }

    /// <summary>据点防守设施规则系统，管理固定点位和单座设施状态。</summary>
    public sealed class DefenseFacilitySystem : AbstractSystem
    {
        /// <summary>建造点交互半径为三米，此值用于平方距离比较。</summary>
        internal const float InteractionDistanceSquared = 9f;

        /// <summary>首版路障占地的半宽与半深，与占位模型共用。</summary>
        internal static readonly Vector2 BarricadeHalfExtents = new Vector2(.8f, .325f);
        private DefenseFacilityModel Model => this.GetModel<DefenseFacilityModel>();
        private DefenseSupplySystem Supplies => this.GetSystem<DefenseSupplySystem>();
        private DefenseResearchSystem Research => this.GetSystem<DefenseResearchSystem>();
        private SurvivorEnemySystem Enemies => this.GetSystem<SurvivorEnemySystem>();
        private readonly List<int> targetIds = new List<int>();
        private DefenseConfigCatalogDefinition config;

        protected override void OnInit() { }

        protected override void OnDeinit() => Stop();

        public void BeginRun() => Model.Clear();

        public void Stop() => Model.Clear();

        /// <summary>绑定本局已经校验的设施配置。</summary>
        public void Configure(DefenseConfigCatalogDefinition catalog)
            => config = catalog ?? throw new ArgumentNullException(nameof(catalog));

        /// <summary>登记地图固定点位；重复登记会拒绝，避免覆盖运行中设施。</summary>
        public bool RegisterBuildPoint(string pointId)
            => RegisterBuildPoint(pointId, Vector2.zero);

        public bool RegisterBuildPoint(string pointId, Vector2 position)
        {
            if (string.IsNullOrEmpty(pointId) || Model.BuildPoints.ContainsKey(pointId)) return false;
            Model.BuildPoints.Add(pointId, new DefenseBuildPointState { PointId = pointId, Position = position });
            return true;
        }

        /// <summary>在空点位扣费并开始建造；完工前占用点位。</summary>
        public bool TryBuild(string pointId, string facilityId, bool inAssault)
        {
            if (config == null || string.IsNullOrEmpty(pointId) || string.IsNullOrEmpty(facilityId) ||
                !Model.BuildPoints.TryGetValue(pointId, out var point) ||
                point.FacilityInstanceId != null || point.PendingFacilityId != null) return false;
            if (this.GetModel<DefenseRunModel>().Phase != DefenseRunPhase.Playing ||
                !TryGetBuildOption(pointId, facilityId, inAssault, out var definition) ||
                !TryParseCost(definition.BuildCost, out var supplyId, out var cost) ||
                !Supplies.TrySpend(supplyId, cost)) return false;
            point.PendingFacilityId = facilityId;
            point.BuildRemainingSeconds = definition.BuildSeconds;
            return true;
        }

        /// <summary>读取空点的可建造设施定义，供 HUD 显示选项与费用。</summary>
        internal bool TryGetBuildOption(string pointId, string facilityId, bool inAssault,
            out DefenseFacilityDefinition definition)
        {
            definition = default;
            if (config == null) return false;
            var mapId = this.GetModel<DefenseRunModel>().MapId;
            foreach (var configuredPoint in config.BuildPoints)
            {
                if (configuredPoint.Id != pointId || configuredPoint.MapId != mapId) continue;
                if (Array.IndexOf(configuredPoint.AllowedFacilityIds.Split(';'), facilityId) < 0) return false;
                definition = FindFacility(facilityId);
                return !string.IsNullOrEmpty(definition.Id) && definition.BuildSeconds > 0 &&
                    (!inAssault || definition.CanBuildDuringWave) && !string.IsNullOrEmpty(FindLevel(facilityId, 1).Id);
            }
            return false;
        }

        /// <summary>完工后登记设施，使其参与战斗和目标选择。</summary>
        private void CompleteBuild(DefenseBuildPointState point)
        {
            var facilityId = point.PendingFacilityId;
            var level = FindLevel(facilityId, 1);
            point.PendingFacilityId = null;
            if (string.IsNullOrEmpty(level.Id)) return;
            var instanceId = Guid.NewGuid().ToString("N");
            Model.Facilities[instanceId] = new DefenseFacilityState
            {
                InstanceId = instanceId, FacilityId = facilityId, PointId = point.PointId,
                Level = 1, Health = level.MaxHealth, MaxHealth = level.MaxHealth
            };
            point.FacilityInstanceId = instanceId;
        }

        /// <summary>摧毁设施并释放固定点位，旧设施升级随实例一起清除。</summary>
        public bool Destroy(string instanceId)
        {
            if (!Model.Facilities.TryGetValue(instanceId, out var facility)) return false;
            Model.Facilities.Remove(instanceId);
            if (Model.BuildPoints.TryGetValue(facility.PointId, out var point)) point.FacilityInstanceId = null;
            return true;
        }

        /// <summary>读取当前设施已投入的建材，未完成的升级不计入返料。</summary>
        internal bool TryGetDemolitionRefund(string instanceId, out int refund)
        {
            refund = 0;
            if (config == null || string.IsNullOrEmpty(instanceId) ||
                this.GetModel<DefenseRunModel>().Phase != DefenseRunPhase.Playing ||
                this.GetModel<DefenseWaveModel>().Phase != DefenseWavePhase.Rest ||
                !Model.Facilities.TryGetValue(instanceId, out var facility) || facility.Health <= 0 ||
                !Model.BuildPoints.TryGetValue(facility.PointId, out var point) ||
                (point.Position - this.GetSystem<SurvivorPlayerSystem>().Position).sqrMagnitude > InteractionDistanceSquared)
                return false;

            long invested = BuildingMaterials(FindFacility(facility.FacilityId).BuildCost);
            for (var level = 2; level <= facility.Level; level++)
                invested += BuildingMaterials(FindLevel(facility.FacilityId, level).UpgradeCost);

            refund = DefenseSupplySystem.GetDemolitionRefund(invested, facility.Health, facility.MaxHealth);
            return true;
        }

        /// <summary>主动拆除设施，释放点位并且只对本次移除结算返料。</summary>
        internal bool TryDemolish(string instanceId)
        {
            if (!TryGetDemolitionRefund(instanceId, out var refund) || !Destroy(instanceId)) return false;
            Supplies.Add(DefenseSupplySystem.BuildingMaterialId, refund);
            return true;
        }

        private static int BuildingMaterials(string cost)
            => TryParseCost(cost, out var supplyId, out var amount) && supplyId == DefenseSupplySystem.BuildingMaterialId
                ? amount : 0;

        /// <summary>对设施造成伤害，生命归零时释放点位。</summary>
        public bool TryApplyDamage(string instanceId, int damage)
        {
            if (damage <= 0 || !Model.Facilities.TryGetValue(instanceId, out var facility)) return false;
            facility.HasTakenDamage = true;
            facility.Health = Math.Max(0, facility.Health - damage);
            if (facility.Health == 0) Destroy(instanceId);
            return true;
        }

        /// <summary>沿敌人的本帧移动路径查找第一个活着的路障，截停在其外缘。</summary>
        internal bool TryBlockMovement(Vector2 origin, Vector2 destination, float radius,
            out Vector2 position, out DefenseTargetState blocker)
        {
            position = destination;
            blocker = default;
            var delta = destination - origin;
            if (delta.sqrMagnitude <= .000001f) return false;
            var extent = BarricadeHalfExtents + Vector2.one * Mathf.Max(0f, radius);
            float nearest = float.PositiveInfinity;
            foreach (var facility in Model.Facilities.Values)
            {
                if (facility.Health <= 0 || facility.FacilityId != "barricade" ||
                    !Model.BuildPoints.TryGetValue(facility.PointId, out var point)) continue;
                var offset = origin - point.Position;
                // 路障若建在敌人身上，允许敌人离开已有重叠区。
                if (Mathf.Abs(offset.x) < extent.x && Mathf.Abs(offset.y) < extent.y) continue;
                float enter = 0f, exit = 1f;
                if (!ClipMovementAxis(offset.x, delta.x, extent.x, ref enter, ref exit) ||
                    !ClipMovementAxis(offset.y, delta.y, extent.y, ref enter, ref exit) ||
                    exit <= enter || enter >= nearest) continue;
                nearest = enter;
                blocker = new DefenseTargetState(DefenseTargetKind.Facility, facility.InstanceId, point.Position);
            }
            if (float.IsPositiveInfinity(nearest)) return false;
            position = origin + delta * Mathf.Max(0f, nearest - .001f / delta.magnitude);
            return true;
        }

        /// <summary>返回近战实际接触的路障表面位置。</summary>
        internal Vector2 GetAttackPoint(DefenseTargetState target, Vector2 origin)
        {
            if (target.Kind != DefenseTargetKind.Facility ||
                !Model.Facilities.TryGetValue(target.Id, out var facility) || facility.FacilityId != "barricade")
                return target.Position;
            var offset = origin - target.Position;
            return target.Position + new Vector2(
                Mathf.Clamp(offset.x, -BarricadeHalfExtents.x, BarricadeHalfExtents.x),
                Mathf.Clamp(offset.y, -BarricadeHalfExtents.y, BarricadeHalfExtents.y));
        }

        private static bool ClipMovementAxis(float origin, float movement, float extent, ref float enter, ref float exit)
        {
            if (Mathf.Abs(movement) < .000001f) return Mathf.Abs(origin) < extent;
            float near = (-extent - origin) / movement;
            float far = (extent - origin) / movement;
            enter = Mathf.Max(enter, Mathf.Min(near, far));
            exit = Mathf.Min(exit, Mathf.Max(near, far));
            return enter <= exit;
        }

        /// <summary>为指定设施扣费并开始升级，当前等级继续生效。</summary>
        public bool TryUpgrade(string instanceId)
        {
            if (config == null || string.IsNullOrEmpty(instanceId) ||
                !Model.Facilities.TryGetValue(instanceId, out var facility) ||
                facility.Health <= 0 || facility.UpgradeRemainingSeconds > 0f) return false;
            var definition = FindFacility(facility.FacilityId);
            if (string.IsNullOrEmpty(definition.Id) || facility.Level >= definition.MaxLevel) return false;
            var nextLevel = FindLevel(facility.FacilityId, facility.Level + 1);
            if (!Research.CanUpgrade(nextLevel) || nextLevel.UpgradeSeconds <= 0 ||
                !TryParseCost(nextLevel.UpgradeCost, out var supplyId, out var cost) || !Supplies.TrySpend(supplyId, cost)) return false;
            facility.UpgradeRemainingSeconds = nextLevel.UpgradeSeconds;
            return true;
        }

        /// <summary>推进各点位的独立倒计时，摧毁后移除的设施不会完成升级。</summary>
        internal void TickWork(float seconds)
        {
            if (seconds <= 0f || config == null) return;
            foreach (var point in Model.BuildPoints.Values)
            {
                if (point.PendingFacilityId == null) continue;
                point.BuildRemainingSeconds = Math.Max(0f, point.BuildRemainingSeconds - seconds);
                if (point.BuildRemainingSeconds <= 0f) CompleteBuild(point);
            }
            foreach (var facility in Model.Facilities.Values)
            {
                if (facility.Health <= 0 || facility.UpgradeRemainingSeconds <= 0f) continue;
                facility.UpgradeRemainingSeconds = Math.Max(0f, facility.UpgradeRemainingSeconds - seconds);
                if (facility.UpgradeRemainingSeconds > 0f) continue;
                var nextLevel = FindLevel(facility.FacilityId, facility.Level + 1);
                if (string.IsNullOrEmpty(nextLevel.Id)) continue;
                facility.Level = nextLevel.Level;
                facility.MaxHealth = nextLevel.MaxHealth;
                facility.Health = nextLevel.MaxHealth;
            }
        }

        /// <summary>推进炮塔攻击，设施规则自行决定冷却和伤害。</summary>
        public void Tick(float seconds)
        {
            if (seconds <= 0 || config == null) return;
            foreach (var facility in Model.Facilities.Values)
            {
                if (facility.Health <= 0) continue;
                var definition = FindFacility(facility.FacilityId);
                if (definition.Category != "Attack") continue;
                var level = FindLevel(facility.FacilityId, facility.Level);
                if (string.IsNullOrEmpty(level.Id) || !Model.BuildPoints.TryGetValue(facility.PointId, out var point)) continue;
                facility.AttackCooldown = Math.Max(0, facility.AttackCooldown - seconds);
                if (facility.AttackCooldown > 0) continue;
                Enemies.QueryTargets(point.Position, level.AttackRange, targetIds);
                if (targetIds.Count == 0) continue;
                int nearest = 0;
                float distance = float.PositiveInfinity;
                Vector2 targetPosition = default;
                foreach (int id in targetIds)
                {
                    if (!Enemies.TryGetTarget(id, out var target)) continue;
                    float candidate = (target.Position - point.Position).sqrMagnitude;
                    if (candidate >= distance || candidate > level.AttackRange * level.AttackRange) continue;
                    nearest = id;
                    distance = candidate;
                    targetPosition = target.Position;
                }
                if (nearest == 0) continue;
                Enemies.ApplyDamage(nearest, level.Damage, point.Position);
                facility.AttackCooldown = level.AttackIntervalSeconds;
                this.SendEvent(new DefenseTurretFiredEvent(point.Position, targetPosition));
            }
        }

        private DefenseFacilityDefinition FindFacility(string id)
        {
            foreach (var item in config.Facilities) if (item.Id == id) return item;
            return default;
        }

        private DefenseFacilityLevelDefinition FindLevel(string facilityId, int level)
        {
            foreach (var item in config.FacilityLevels) if (item.FacilityId == facilityId && item.Level == level) return item;
            return default;
        }

        private static bool TryParseCost(string value, out string supplyId, out int amount)
        {
            supplyId = null; amount = 0;
            if (string.IsNullOrWhiteSpace(value)) return true;
            var parts = value.Split(':');
            if (parts.Length != 2 || !int.TryParse(parts[1], out amount) || amount <= 0) return false;
            supplyId = parts[0];
            return !string.IsNullOrEmpty(supplyId);
        }
    }
}
