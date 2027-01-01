using System;
using FirepowerLoop.MapData;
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

    /// <summary>据点防守设施规则系统，负责建筑选址和单座设施状态。</summary>
    public sealed class DefenseFacilitySystem : AbstractSystem
    {
        /// <summary>建筑交互半径为三米，此值用于平方距离比较。</summary>
        internal const float InteractionDistanceSquared = 9f;
        /// <summary>医疗站在设施配置中的固定标识。</summary>
        internal const string MedicalStationId = "medical_station";

        /// <summary>首版路障占地的半宽与半深，与占位模型共用。</summary>
        internal static readonly Vector2 BarricadeHalfExtents = MapFacilityPlacement.BarricadeHalfExtents;
        /// <summary>主据点和炮塔占地半径来自当前正式 Prefab 的平面尺寸。</summary>
        internal static readonly Vector2 BaseHalfExtents = new Vector2(1.15f, 1.15f);
        private static readonly Vector2 TurretHalfExtents = new Vector2(.4f, .4f);
        /// <summary>医疗站柜体的占地半宽和半深。</summary>
        private static readonly Vector2 MedicalStationHalfExtents = new Vector2(.7f, .6f);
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

        /// <summary>返回当前设施朝向的矩形占地半尺寸。</summary>
        internal static Vector2 GetHalfExtents(string facilityId, byte quarterTurns = 0)
        {
            var extents = facilityId switch
            {
                "barricade" => BarricadeHalfExtents,
                MedicalStationId => MedicalStationHalfExtents,
                DefenseWorkshopSystem.FacilityId => Vector2.one * .5f,
                _ => TurretHalfExtents
            };
            return (quarterTurns & 1) == 0 ? extents : new Vector2(extents.y, extents.x);
        }

        /// <summary>开局注册免费完工的地图设施，使用正式的一级生命值。</summary>
        internal bool TryAddMapPreset(MapFacilityPlacement placement, out string error)
        {
            error = null;
            var definition = FindFacility(placement.FacilityId);
            var level = FindLevel(placement.FacilityId, 1);
            Vector2 extents = GetHalfExtents(placement.FacilityId, placement.QuarterTurns);
            var footprint = new Rect(placement.Position - extents, extents * 2f);
            var player = this.GetSystem<SurvivorPlayerSystem>();
            if (placement.FacilityId != MapFacilityPlacement.BarricadeId || placement.QuarterTurns > 3 ||
                string.IsNullOrEmpty(definition.Id) || level.MaxHealth <= 0 ||
                !player.HasBuildingClearance(placement.Position, extents) || OverlapsFacility(footprint))
            {
                error = $"预设路障配置或占地无效：{placement.Position}";
                return false;
            }

            string id = Guid.NewGuid().ToString("N");
            Model.Facilities.Add(id, new DefenseFacilityState
            {
                InstanceId = id, FacilityId = placement.FacilityId, Position = placement.Position,
                QuarterTurns = placement.QuarterTurns, IsMapPreset = true,
                Level = 1, Health = level.MaxHealth, MaxHealth = level.MaxHealth
            });
            return true;
        }

        /// <summary>读取可建造的设施规则，不依赖场地上预设的建筑坐标。</summary>
        internal bool TryGetBuildOption(string facilityId, out DefenseFacilityDefinition definition)
        {
            definition = config == null ? default : FindFacility(facilityId);
            return !string.IsNullOrEmpty(definition.Id) && definition.BuildSeconds > 0 &&
                (this.GetModel<DefenseWaveModel>().Phase != DefenseWavePhase.Assault || definition.CanBuildDuringWave) &&
                !string.IsNullOrEmpty(FindLevel(facilityId, 1).Id);
        }

        /// <summary>施工和完工建筑均保留占地，拆除后可立即选中释放的区域。</summary>
        internal bool CanPlaceAt(Vector2 position, Vector2 halfExtents)
        {
            var run = this.GetModel<DefenseRunModel>();
            var player = this.GetSystem<SurvivorPlayerSystem>();
            if (run.Phase != DefenseRunPhase.Playing || (player.Position - position).sqrMagnitude > InteractionDistanceSquared ||
                !player.HasBuildingClearance(position, halfExtents)) return false;
            var footprint = new Rect(position - halfExtents, halfExtents * 2f);
            if ((run.BaseHealth > 0 || run.BaseBuildRemainingSeconds > 0f) &&
                footprint.Overlaps(new Rect(run.BasePosition - BaseHalfExtents, BaseHalfExtents * 2f))) return false;
            return !OverlapsFacility(footprint);
        }

        private bool OverlapsFacility(Rect footprint)
        {
            foreach (var facility in Model.Facilities.Values)
            {
                var occupied = GetHalfExtents(facility.FacilityId, facility.QuarterTurns);
                if (footprint.Overlaps(new Rect(facility.Position - occupied, occupied * 2f))) return true;
            }
            return false;
        }

        /// <summary>按最新的场地条件校验并扣费，用建筑实例记录施工位置。</summary>
        internal bool TryBuildAt(string facilityId, Vector2 position)
        {
            if (!TryGetBuildOption(facilityId, out var definition) ||
                !CanPlaceAt(position, GetHalfExtents(facilityId)) ||
                !TryParseCost(definition.BuildCost, out var supplyId, out var cost) ||
                !Supplies.TrySpend(supplyId, cost)) return false;
            var instanceId = Guid.NewGuid().ToString("N");
            Model.Facilities.Add(instanceId, new DefenseFacilityState
            {
                InstanceId = instanceId, FacilityId = facilityId, Position = position,
                Level = 1, BuildRemainingSeconds = definition.BuildSeconds
            });
            return true;
        }

        /// <summary>摧毁设施并立即释放其占地和升级状态。</summary>
        public bool Destroy(string instanceId) => Model.Facilities.Remove(instanceId);

        /// <summary>读取医疗站单次治疗的建材费用，与当前阶段能否新建无关。</summary>
        internal int TreatmentCost => config == null ? 0 : FindFacility(MedicalStationId).TreatmentCost;

        /// <summary>玩家靠近完好的治疗设施时，消耗建材并立即恢复生命。</summary>
        internal bool TryTreatPlayer(string instanceId)
        {
            var player = this.GetSystem<SurvivorPlayerSystem>();
            if (config == null || string.IsNullOrEmpty(instanceId) ||
                this.GetModel<DefenseRunModel>().Phase != DefenseRunPhase.Playing ||
                player.Health <= 0 || player.Health >= player.MaximumHealth ||
                !Model.Facilities.TryGetValue(instanceId, out var facility) ||
                facility.Health <= 0 || facility.BuildRemainingSeconds > 0f ||
                (facility.Position - player.Position).sqrMagnitude > InteractionDistanceSquared)
                return false;

            var definition = FindFacility(facility.FacilityId);
            if (definition.TreatmentCost <= 0 || definition.TreatmentHealPercent <= 0 ||
                definition.TreatmentHealPercent > 100 ||
                !Supplies.TrySpend(DefenseSupplySystem.BuildingMaterialId, definition.TreatmentCost))
                return false;

            var healthToRestore = (int)((long)player.MaximumHealth * definition.TreatmentHealPercent / 100);
            player.TryHeal(Math.Max(1, healthToRestore));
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
                (facility.Position - this.GetSystem<SurvivorPlayerSystem>().Position).sqrMagnitude > InteractionDistanceSquared)
                return false;

            refund = DefenseSupplySystem.GetDemolitionRefund(InvestedMaterials(facility), facility.Health, facility.MaxHealth);
            return true;
        }

        /// <summary>合计初建与已完成升级投入的建材。</summary>
        private long InvestedMaterials(DefenseFacilityState facility, bool includePresetBaseCost = false)
        {
            long invested = facility.IsMapPreset && !includePresetBaseCost ? 0
                : BuildingMaterials(FindFacility(facility.FacilityId).BuildCost);
            for (var level = 2; level <= facility.Level; level++)
                invested += BuildingMaterials(FindLevel(facility.FacilityId, level).UpgradeCost);
            return invested;
        }

        /// <summary>读取附近受损设施的修复费用和工期，修复与升级互斥。</summary>
        internal bool TryGetRepairQuote(string instanceId, out int cost, out float seconds)
        {
            cost = 0;
            seconds = 0f;
            var player = this.GetSystem<SurvivorPlayerSystem>();
            return config != null && !string.IsNullOrEmpty(instanceId) &&
                this.GetModel<DefenseRunModel>().Phase == DefenseRunPhase.Playing && player.Health > 0 &&
                Model.Facilities.TryGetValue(instanceId, out var facility) &&
                facility.BuildRemainingSeconds <= 0f && facility.UpgradeRemainingSeconds <= 0f &&
                facility.RepairRemainingSeconds <= 0f &&
                (facility.Position - player.Position).sqrMagnitude <= InteractionDistanceSquared &&
                DefenseSupplySystem.TryQuoteRepair(InvestedMaterials(facility, includePresetBaseCost: true), FindFacility(facility.FacilityId).BuildSeconds,
                    facility.Health, facility.MaxHealth, out cost, out seconds);
        }

        /// <summary>重新核对设施状态并扣费，锁定本次修复恢复量。</summary>
        internal bool TryRepair(string instanceId)
        {
            if (!TryGetRepairQuote(instanceId, out int cost, out float seconds) ||
                !Supplies.TrySpend(DefenseSupplySystem.BuildingMaterialId, cost)) return false;
            var facility = Model.Facilities[instanceId];
            facility.RepairHealth = facility.MaxHealth - facility.Health;
            facility.RepairRemainingSeconds = seconds;
            return true;
        }

        /// <summary>主动拆除设施，释放点位并且只对本次移除结算返料。</summary>
        internal bool TryDemolish(string instanceId)
        {
            if (!TryGetDemolitionRefund(instanceId, out var refund) || !Destroy(instanceId)) return false;
            Supplies.Add(DefenseSupplySystem.BuildingMaterialId, refund);
            return true;
        }

        /// <summary>按建造规则解析设施消耗的建材数量。</summary>
        internal static int BuildingMaterials(string cost)
            => TryParseCost(cost, out var supplyId, out var amount) && supplyId == DefenseSupplySystem.BuildingMaterialId
                ? amount : 0;

        /// <summary>对设施造成伤害，生命归零时释放建筑占地。</summary>
        public bool TryApplyDamage(string instanceId, int damage)
        {
            if (damage <= 0 || !Model.Facilities.TryGetValue(instanceId, out var facility) || facility.Health <= 0) return false;
            facility.HasTakenDamage = true;
            facility.Health = Math.Max(0, facility.Health - damage);
            if (facility.Health == 0) Destroy(instanceId);
            return true;
        }

        /// <summary>驻守敌人只透过畅通的视线发现玩家，施工中的设施尚未遮挡。</summary>
        internal bool BlocksGuardSight(Vector2 origin, Vector2 destination)
        {
            var delta = destination - origin;
            var run = this.GetModel<DefenseRunModel>();
            if (run.BaseHealth > 0 && run.BaseBuildRemainingSeconds <= 0f &&
                TryGetBuildingEntry(origin - run.BasePosition, delta, BaseHalfExtents, out _)) return true;
            foreach (var facility in Model.Facilities.Values)
                if (facility.Health > 0 && facility.BuildRemainingSeconds <= 0f &&
                    TryGetBuildingEntry(origin - facility.Position, delta, GetHalfExtents(facility.FacilityId, facility.QuarterTurns), out _))
                    return true;
            return false;
        }

        /// <summary>用同一套建筑占地截停玩家，斜向受阻时沿建筑边缘滑行。</summary>
        internal Vector2 ResolvePlayerMovement(Vector2 origin, Vector2 destination, float radius)
        {
            if (!TryBlockMovement(origin, destination, radius, out var stopped, out _)) return destination;
            var xTarget = new Vector2(destination.x, stopped.y);
            TryBlockMovement(stopped, xTarget, radius, out stopped, out _);
            var yTarget = new Vector2(stopped.x, destination.y);
            TryBlockMovement(stopped, yTarget, radius, out stopped, out _);
            return stopped;
        }

        /// <summary>沿角色的移动线段查找最近的完工建筑，并将角色截停在建筑外缘。</summary>
        internal bool TryBlockMovement(Vector2 origin, Vector2 destination, float radius,
            out Vector2 position, out DefenseTargetState blocker)
        {
            position = destination;
            blocker = default;
            var delta = destination - origin;
            if (delta.sqrMagnitude <= .000001f) return false;
            var padding = Vector2.one * Mathf.Max(0f, radius);
            float nearest = float.PositiveInfinity;
            var run = this.GetModel<DefenseRunModel>();
            if (run.BaseHealth > 0 && run.BaseBuildRemainingSeconds <= 0f &&
                TryGetBuildingEntry(origin - run.BasePosition, delta, BaseHalfExtents + padding, out float baseEntry))
            {
                nearest = baseEntry;
                blocker = new DefenseTargetState(DefenseTargetKind.Base, "base", run.BasePosition);
            }
            foreach (var facility in Model.Facilities.Values)
            {
                if (facility.Health <= 0 || facility.BuildRemainingSeconds > 0f)
                    continue;
                var extent = GetHalfExtents(facility.FacilityId, facility.QuarterTurns) + padding;
                if (!TryGetBuildingEntry(origin - facility.Position, delta, extent, out float enter) || enter >= nearest)
                    continue;
                nearest = enter;
                blocker = new DefenseTargetState(DefenseTargetKind.Facility, facility.InstanceId, facility.Position);
            }
            if (float.IsPositiveInfinity(nearest)) return false;
            position = origin + delta * Mathf.Max(0f, nearest - .001f / delta.magnitude);
            return true;
        }

        /// <summary>求位移首次进入建筑占地的比例，允许角色先退出已有重叠。</summary>
        private static bool TryGetBuildingEntry(Vector2 offset, Vector2 delta, Vector2 extent, out float enter)
        {
            enter = 0f;
            if (Mathf.Abs(offset.x) < extent.x && Mathf.Abs(offset.y) < extent.y) return false;
            float exit = 1f;
            return ClipMovementAxis(offset.x, delta.x, extent.x, ref enter, ref exit) &&
                ClipMovementAxis(offset.y, delta.y, extent.y, ref enter, ref exit) && exit > enter;
        }

        /// <summary>返回近战实际接触的建筑表面位置，玩家目标沿用角色坐标。</summary>
        internal Vector2 GetAttackPoint(DefenseTargetState target, Vector2 origin)
        {
            Vector2 extents;
            if (target.Kind == DefenseTargetKind.Base)
                extents = BaseHalfExtents;
            else if (target.Kind == DefenseTargetKind.Facility && Model.Facilities.TryGetValue(target.Id, out var facility))
                extents = GetHalfExtents(facility.FacilityId, facility.QuarterTurns);
            else
                return target.Position;
            var offset = origin - target.Position;
            return target.Position + new Vector2(
                Mathf.Clamp(offset.x, -extents.x, extents.x),
                Mathf.Clamp(offset.y, -extents.y, extents.y));
        }

        /// <summary>工期结束时等待占地内的敌人离开，避免建筑完工时把敌人留在模型里。</summary>
        internal float AdvanceConstruction(float remaining, float seconds, Vector2 position, Vector2 halfExtents)
        {
            if (remaining > seconds) return remaining - seconds;
            return Enemies.HasEnemyOverlappingBuilding(position, halfExtents) ? remaining : 0f;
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
                facility.Health <= 0 || facility.UpgradeRemainingSeconds > 0f || facility.RepairRemainingSeconds > 0f) return false;
            var definition = FindFacility(facility.FacilityId);
            if (string.IsNullOrEmpty(definition.Id) || facility.Level >= definition.MaxLevel) return false;
            var nextLevel = FindLevel(facility.FacilityId, facility.Level + 1);
            if (!Research.CanUpgrade(nextLevel) || nextLevel.UpgradeSeconds <= 0 ||
                !TryParseCost(nextLevel.UpgradeCost, out var supplyId, out var cost) || !Supplies.TrySpend(supplyId, cost)) return false;
            facility.UpgradeRemainingSeconds = nextLevel.UpgradeSeconds;
            return true;
        }

        /// <summary>推进各设施的施工或升级倒计时，完工的建筑从下一步起可参与战斗。</summary>
        internal void TickWork(float seconds)
        {
            if (seconds <= 0f || config == null) return;
            foreach (var facility in Model.Facilities.Values)
            {
                if (facility.BuildRemainingSeconds > 0f)
                {
                    facility.BuildRemainingSeconds = AdvanceConstruction(facility.BuildRemainingSeconds, seconds,
                        facility.Position, GetHalfExtents(facility.FacilityId, facility.QuarterTurns));
                    if (facility.BuildRemainingSeconds <= 0f)
                        facility.Health = facility.MaxHealth = FindLevel(facility.FacilityId, 1).MaxHealth;
                    continue;
                }
                if (facility.Health <= 0) continue;
                if (facility.RepairRemainingSeconds > 0f)
                {
                    facility.RepairRemainingSeconds = Mathf.Max(0f, facility.RepairRemainingSeconds - seconds);
                    if (facility.RepairRemainingSeconds <= 0f)
                    {
                        facility.Health += Math.Min(facility.RepairHealth, facility.MaxHealth - facility.Health);
                        facility.RepairHealth = 0;
                    }
                    continue;
                }
                if (facility.UpgradeRemainingSeconds <= 0f) continue;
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
                if (string.IsNullOrEmpty(level.Id)) continue;
                facility.AttackCooldown = Math.Max(0, facility.AttackCooldown - seconds);
                if (facility.AttackCooldown > 0) continue;
                Enemies.QueryTargets(facility.Position, level.AttackRange, targetIds);
                if (targetIds.Count == 0) continue;
                int nearest = 0;
                float distance = float.PositiveInfinity;
                Vector2 targetPosition = default;
                foreach (int id in targetIds)
                {
                    if (!Enemies.TryGetTarget(id, out var target)) continue;
                    float candidate = (target.Position - facility.Position).sqrMagnitude;
                    if (candidate >= distance || candidate > level.AttackRange * level.AttackRange) continue;
                    nearest = id;
                    distance = candidate;
                    targetPosition = target.Position;
                }
                if (nearest == 0) continue;
                Enemies.ApplyDamage(nearest, level.Damage, facility.Position);
                facility.AttackCooldown = level.AttackIntervalSeconds;
                this.SendEvent(new DefenseTurretFiredEvent(facility.Position, targetPosition));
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
