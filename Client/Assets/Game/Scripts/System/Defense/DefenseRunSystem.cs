using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>据点防守对局协调系统，只负责生命周期和模块调用顺序。</summary>
    public sealed class DefenseRunSystem : AbstractSystem
    {
        private DefenseRunModel Model => this.GetModel<DefenseRunModel>();
        private DefenseWaveSystem Waves => this.GetSystem<DefenseWaveSystem>();
        private DefenseSupplySystem Supplies => this.GetSystem<DefenseSupplySystem>();
        private DefenseFacilitySystem Facilities => this.GetSystem<DefenseFacilitySystem>();
        private DefenseResearchSystem Research => this.GetSystem<DefenseResearchSystem>();
        private DefenseEnemyTargetSystem Targets => this.GetSystem<DefenseEnemyTargetSystem>();
        private SurvivorEnemySystem Enemies => this.GetSystem<SurvivorEnemySystem>();
        /// <summary>当前对局的主据点重建规则。</summary>
        private DefenseRuleDefinition rule;
        /// <summary>本局复用的幸存者拾取半径。</summary>
        private float pickupRadius;
        /// <summary>当前进攻开始前的休整快照，进攻中的任何变动都不会写入这个快照。</summary>
        private DefenseRunSaveData waveCheckpoint;
        private DefenseWaveModel Wave => this.GetModel<DefenseWaveModel>();

        /// <summary>击败事件订阅随系统释放，进度只在当前据点对局累计。</summary>
        private IUnRegister missionKillSubscription;

        protected override void OnInit()
        {
            missionKillSubscription = this.RegisterEvent<SurvivorEnemyDefeatedEvent>(OnMissionEnemyDefeated);
        }

        protected override void OnDeinit()
        {
            missionKillSubscription?.UnRegister();
            Stop();
        }

        private void OnMissionEnemyDefeated(SurvivorEnemyDefeatedEvent defeated)
        {
            if (Model.Active && Model.Phase == DefenseRunPhase.Playing)
                this.GetSystem<RunMissionSystem>()?.RecordEnemyDefeated(defeated.EnemyId,
                    amount => Supplies.Add(DefenseSupplySystem.BuildingMaterialId, amount));
        }

        /// <summary>玩法开发期暂停据点防手续玩，待本局规则完整后统一实现存档。</summary>
        internal static bool IsPersistenceEnabled => false;

        /// <summary>当前战斗由据点防守规则接管。</summary>
        public bool IsActive => Model.Active;
        /// <summary>已结算的据点防守结果。</summary>
        internal DefenseRunPhase Phase => Model.Phase;

        /// <summary>结算后只清理属于当前局的续玩档。</summary>
        internal bool TryClearCompletedSave(out string error)
        {
            error = null;
            if (!IsPersistenceEnabled) return true;
            var account = this.GetSystem<OnlineAccountSystem>().Snapshot;
            var store = new DefenseRunFileStore(account.PlayerId);
            if (!store.TryRead(out var data, out error)) return false;
            return data?.RunId != Model.RunId || store.TryDelete(out error);
        }

        /// <summary>创建据点防守本局的独立状态，不启动现有幸存者升级或抽卡流程。</summary>
        public bool StartNew(string runId, int characterId, DefenseConfigCatalogDefinition config, out string error)
            => StartRun(runId, characterId, config, true, out error);

        private bool StartRun(string runId, int characterId, DefenseConfigCatalogDefinition config,
            bool addMapPresets, out string error)
        {
            error = null;
            if (Model.Active) { error = "据点防守对局已经开始"; return false; }
            if (config == null || string.IsNullOrEmpty(config.Rule.Id)) { error = "据点防守配置不可用"; return false; }
            if (!this.GetUtility<IRuntimeConfigProvider>().TryGetSurvivor(out var combatConfig, out error)) return false;
            pickupRadius = combatConfig.PickupRadius;
            Model.Clear();
            rule = config.Rule;
            waveCheckpoint = null;
            Model.Active = true;
            Model.RunId = string.IsNullOrEmpty(runId) ? System.DateTime.UtcNow.Ticks.ToString() : runId;
            Model.RuleId = config.Rule.Id;
            Model.MapId = config.Map?.MapId ?? config.Rule.MapId;
            Model.CharacterId = characterId;
            Model.BaseMaxHealth = config.Rule.BaseMaxHealth;
            Model.Phase = DefenseRunPhase.Preparing;
            Waves.Configure(config);
            Supplies.Configure(config);
            Facilities.Configure(config);
            Research.Configure(config);
            Supplies.BeginRun();
            Supplies.Add(config.Supplies.Count > 0 ? config.Supplies[0].Id : string.Empty, config.Rule.InitialSupply);
            foreach (var source in config.SupplySources)
                if (source.RuleId == config.Rule.Id && source.SourceType == "MapPickup")
                    Supplies.RegisterPickup(source.SourceId, source.MaxCount, new Vector2(source.PositionX, source.PositionY));
            Facilities.BeginRun();
            if (addMapPresets && config.Gameplay != null)
                foreach (var preset in config.Gameplay.Facilities)
                    if (!Facilities.TryAddMapPreset(preset, out error))
                    {
                        Stop();
                        return false;
                    }
            Research.BeginRun();
            this.GetSystem<DefenseWorkshopSystem>()?.BeginRun(
                this.GetSystem<OnlineAccountSystem>()?.Snapshot.PlayerId ?? 0);
            Waves.BeginRun();
            Targets.BeginRun(Vector2.zero, Vector2.zero);
            this.GetSystem<DefenseBackpackSystem>()?.Begin(config.BackpackCapacity);
            var groundWeapons = this.GetSystem<DefenseGroundWeaponSystem>();
            if (groundWeapons != null)
            {
                groundWeapons.Begin(config, Model.MapId);
                Enemies.EquipDefenseGuards(groundWeapons);
            }
            Model.Phase = DefenseRunPhase.Playing;
            this.GetSystem<RunMissionSystem>()?.Begin(config.Missions);
            return true;
        }

        private static bool TryParsePosition(string value, out Vector2 position)
        {
            position = default;
            if (string.IsNullOrWhiteSpace(value)) return false;
            var parts = value.Split('|');
            if (parts.Length != 2 || !float.TryParse(parts[0], out var x) || !float.TryParse(parts[1], out var y)) return false;
            position = new Vector2(x, y);
            return true;
        }

        /// <summary>处理敌人对据点的伤害，生命归零后可按现有建造规则重建。</summary>
        public bool TryApplyBaseDamage(int damage)
        {
            if (!Model.Active || damage <= 0 || Model.BaseHealth <= 0) return false;
            Model.BaseHealth = System.Math.Max(0, Model.BaseHealth - damage);
            if (Model.BaseHealth == 0) ClearBaseRepair();
            return true;
        }

        /// <summary>读取玩家靠近时主据点的修复费用及预计工期。</summary>
        internal bool TryGetBaseRepairQuote(out int cost, out float seconds)
        {
            cost = 0;
            seconds = 0f;
            return CanOperateBase && Model.BaseBuildRemainingSeconds <= 0f && Model.BaseRepairRemainingSeconds <= 0f &&
                this.GetSystem<SurvivorPlayerSystem>().Health > 0 &&
                DefenseSupplySystem.TryQuoteRepair(rule.BaseBuildCost, rule.BaseBuildSeconds,
                    Model.BaseHealth, Model.BaseMaxHealth, out cost, out seconds);
        }

        /// <summary>扣费后开始修复主据点，记录本次购买的恢复量。</summary>
        internal bool TryRepairBase()
        {
            if (!TryGetBaseRepairQuote(out int cost, out float seconds) ||
                !Supplies.TrySpend(DefenseSupplySystem.BuildingMaterialId, cost)) return false;
            Model.BaseRepairHealth = Model.BaseMaxHealth - Model.BaseHealth;
            Model.BaseRepairRemainingSeconds = seconds;
            return true;
        }

        /// <summary>清除完工、已拆除或已摧毁主据点的修复状态。</summary>
        private void ClearBaseRepair()
        {
            Model.BaseRepairRemainingSeconds = 0f;
            Model.BaseRepairHealth = 0;
        }

        /// <summary>读取休整期内玩家可拆除的主据点及其预计返料。</summary>
        internal bool TryGetBaseDemolitionRefund(out int refund)
        {
            refund = 0;
            if (!CanOperateBase || Wave.Phase != DefenseWavePhase.Rest || Model.BaseHealth <= 0) return false;
            refund = DefenseSupplySystem.GetDemolitionRefund(rule.BaseBuildCost, Model.BaseHealth, Model.BaseMaxHealth);
            return true;
        }

        /// <summary>主动移除主据点并按剩余耐久返还建材。</summary>
        internal bool TryDemolishBase()
        {
            if (!TryGetBaseDemolitionRefund(out var refund)) return false;
            Model.BaseHealth = 0;
            ClearBaseRepair();
            Supplies.Add(DefenseSupplySystem.BuildingMaterialId, refund);
            return true;
        }

        /// <summary>检查当前是否有资格进入主据点重建选址。</summary>
        internal bool CanRebuildBase => Model.Active && Model.Phase == DefenseRunPhase.Playing && Model.BaseHealth == 0 &&
            Model.BaseBuildRemainingSeconds <= 0f && rule.BaseBuildCost > 0 && rule.BaseBuildSeconds > 0 &&
            Supplies.Count(DefenseSupplySystem.BuildingMaterialId) >= rule.BaseBuildCost;

        /// <summary>在确认的合法位置扣费重建主据点，完工后才重新参与敌人索敌。</summary>
        internal bool TryRebuildBaseAt(Vector2 position)
        {
            if (!CanRebuildBase || !Facilities.CanPlaceAt(position, DefenseFacilitySystem.BaseHalfExtents) ||
                !Supplies.TrySpend(DefenseSupplySystem.BuildingMaterialId, rule.BaseBuildCost)) return false;
            Model.BasePosition = position;
            Model.BaseBuildRemainingSeconds = rule.BaseBuildSeconds;
            return true;
        }

        /// <summary>主据点操作复用固定点的交互距离。</summary>
        private bool CanOperateBase => Model.Active && Model.Phase == DefenseRunPhase.Playing &&
            (this.GetSystem<SurvivorPlayerSystem>().Position - Model.BasePosition).sqrMagnitude <=
            DefenseFacilitySystem.InteractionDistanceSquared;

        /// <summary>主据点的撤离和补弹均要求玩家存活并靠近已完工的建筑。</summary>
        internal bool CanUseCompletedBase => CanOperateBase && Model.BaseHealth > 0 &&
            Model.BaseBuildRemainingSeconds <= 0f &&
            this.GetSystem<SurvivorPlayerSystem>().Health > 0;

        /// <summary>补给不消耗建材，接收请求时重新核对主据点和玩家距离。</summary>
        internal bool TryRefillPlayerAmmo()
            => CanUseCompletedBase && this.GetSystem<SurvivorMagazineSystem>().TryRefill();

        /// <summary>主据点撤离与当前波次阶段无关。</summary>
        internal bool CanEvacuate => CanUseCompletedBase;

        /// <summary>接受一次撤离请求，将本局置为撤离成功。</summary>
        internal bool TryEvacuate() => TryEvacuate(out _);

        internal bool TryEvacuate(out string error)
        {
            error = null;
            if (!CanEvacuate) return false;
            var workshop = this.GetSystem<DefenseWorkshopSystem>();
            if (workshop != null && !workshop.TryCommitEvacuation(out error)) return false;
            Model.Phase = DefenseRunPhase.Evacuated;
            this.GetSystem<RunMissionSystem>()?.Stop();
            return true;
        }

        /// <summary>推进据点防守自身的波次时钟；街机幸存者不会调用此入口。</summary>
        public void Tick(float seconds)
        {
            if (!Model.Active || Model.Phase != DefenseRunPhase.Playing) return;
            if (this.GetSystem<SurvivorPlayerSystem>().Health <= 0)
            {
                Model.Phase = DefenseRunPhase.Failed;
                this.GetSystem<RunMissionSystem>()?.Stop();
                return;
            }
            bool wavesPaused = this.GetSystem<MapBuildSystem>()?.WavesPaused == true;
            if (!wavesPaused && Waves.TryConsumeSpawn(seconds, out var enemyId, out var preferredDirection))
            {
                var before = Enemies.ActiveEnemyCount;
                if (!Enemies.TrySpawnEnemyForMode(enemyId, out var error, preferredDirection, Model.BasePosition))
                    Log.Error($"[DefenseRunSystem] 刷怪失败：{error}");
                if (Enemies.ActiveEnemyCount > before) Waves.ConfirmSpawn();
            }
            this.GetSystem<RunMissionSystem>()?.Tick(seconds);
            Research.Tick(seconds);
            this.GetSystem<DefenseWorkshopSystem>()?.Tick(seconds);
            if (Model.BaseBuildRemainingSeconds > 0f && seconds > 0f)
            {
                Model.BaseBuildRemainingSeconds = Facilities.AdvanceConstruction(Model.BaseBuildRemainingSeconds, seconds,
                    Model.BasePosition, DefenseFacilitySystem.BaseHalfExtents);
                if (Model.BaseBuildRemainingSeconds <= 0f) Model.BaseHealth = Model.BaseMaxHealth;
            }
            if (Model.BaseRepairRemainingSeconds > 0f && seconds > 0f)
            {
                Model.BaseRepairRemainingSeconds = Mathf.Max(0f, Model.BaseRepairRemainingSeconds - seconds);
                if (Model.BaseRepairRemainingSeconds <= 0f)
                {
                    Model.BaseHealth += Mathf.Min(Model.BaseRepairHealth, Model.BaseMaxHealth - Model.BaseHealth);
                    ClearBaseRepair();
                }
            }
            Facilities.TickWork(seconds);
            Facilities.Tick(seconds);
            Supplies.CollectNearby(this.GetSystem<SurvivorPlayerSystem>().Position, pickupRadius);
            var aliveEnemies = Enemies.ActiveWaveEnemyCount;
            Wave.AliveEnemyCount = aliveEnemies;
            if (wavesPaused) return;
            if (IsPersistenceEnabled && Wave.Phase == DefenseWavePhase.Rest && Wave.PhaseRemainingSeconds <= seconds)
                waveCheckpoint = CaptureRestCheckpoint(Waves.PreparationSeconds(Wave.WaveIndex));
            Waves.Tick(seconds, aliveEnemies);
        }

        /// <summary>制作模式暂停时清掉波次敌人，恢复后从当前波休整阶段继续。</summary>
        internal void RestartCurrentWaveForMapBuild()
        {
            if (Wave.Phase == DefenseWavePhase.None || Wave.Phase == DefenseWavePhase.Completed) return;
            Enemies.ClearWaveEnemies();
            Wave.Phase = DefenseWavePhase.Rest;
            Wave.PhaseRemainingSeconds = Waves.PreparationSeconds(Wave.WaveIndex);
            Wave.SpawnedCount = Wave.DefeatedCount = Wave.AliveEnemyCount = 0;
            Wave.SpawnClock = 0;
        }

        /// <summary>休整时保存当前进度，进攻时保存本波开打前的检查点。</summary>
        public bool TrySave(long playerId, out string error)
        {
            if (!IsPersistenceEnabled)
            {
                error = "据点防手续玩存档已暂停";
                return false;
            }
            error = null;
            if (Model.Phase != DefenseRunPhase.Playing)
            { error = "当前没有可续玩的据点防守对局"; return false; }
            var data = Wave.Phase == DefenseWavePhase.Rest
                ? CaptureRestCheckpoint(Wave.PhaseRemainingSeconds)
                : waveCheckpoint;
            if (data == null)
            {
                error = "当前波次尚无可用的休整检查点";
                return false;
            }
            return new DefenseRunFileStore(playerId).TrySave(data, out error);
        }

        /// <summary>复制休整阶段的持久状态，供续玩或重打本波使用。</summary>
        private DefenseRunSaveData CaptureRestCheckpoint(float preparationSeconds)
        {
            var data = new DefenseRunSaveData
            {
                RunId = Model.RunId, RuleId = Model.RuleId, MapId = Model.MapId, CharacterId = Model.CharacterId,
                BaseHealth = Model.BaseHealth, BaseMaxHealth = Model.BaseMaxHealth,
                BasePosition = CapturePosition(Model.BasePosition),
                BaseBuildRemainingSeconds = Model.BaseBuildRemainingSeconds,
                BaseRepairRemainingSeconds = Model.BaseRepairRemainingSeconds,
                BaseRepairHealth = Model.BaseRepairHealth,
                Wave = new DefenseWaveSaveData
                {
                    WaveIndex = Wave.WaveIndex,
                    Phase = DefenseWavePhase.Rest,
                    PhaseRemainingSeconds = preparationSeconds,
                },
                Supply = new DefenseSupplySaveData(),
                Facility = new DefenseFacilitySaveData(),
                Research = new DefenseResearchSaveData(),
            };
            var player = this.GetModel<SurvivorPlayerModel>();
            var magazine = this.GetModel<SurvivorMagazineModel>();
            data.Player = new DefensePlayerSaveData
            {
                X = player.Position.x, Y = player.Position.y, Health = player.Health,
                FacingX = player.Facing.x, FacingY = player.Facing.y, HurtClock = player.HurtClock,
                Rounds = magazine.Rounds, ReloadRemaining = magazine.ReloadRemaining, ReloadDuration = magazine.ReloadDuration
            };
            foreach (var item in this.GetModel<DefenseSupplyModel>().Inventory) data.Supply.Inventory[item.Key] = item.Value;
            foreach (var item in this.GetModel<DefenseSupplyModel>().PickupRemaining) data.Supply.PickupRemaining[item.Key] = item.Value;
            foreach (var item in this.GetModel<DefenseSupplyModel>().PickupPositions)
                data.Supply.PickupPositions[item.Key] = new DefensePickupLocation { X = item.Value.x, Y = item.Value.y };
            foreach (var item in this.GetModel<DefenseFacilityModel>().Facilities.Values)
                data.Facility.Facilities.Add(new DefenseFacilitySaveEntry
                {
                    InstanceId = item.InstanceId, FacilityId = item.FacilityId,
                    Position = CapturePosition(item.Position), BuildRemainingSeconds = item.BuildRemainingSeconds,
                    QuarterTurns = item.QuarterTurns, IsMapPreset = item.IsMapPreset,
                    Level = item.Level, Health = item.Health, MaxHealth = item.MaxHealth,
                    HasTakenDamage = item.HasTakenDamage, AttackCooldown = item.AttackCooldown,
                    UpgradeRemainingSeconds = item.UpgradeRemainingSeconds,
                    RepairRemainingSeconds = item.RepairRemainingSeconds, RepairHealth = item.RepairHealth
                });
            var research = this.GetModel<DefenseResearchModel>();
            data.Research.UnlockedResearchIds.AddRange(research.UnlockedResearchIds);
            data.Research.PendingResearchId = research.PendingResearchId;
            data.Research.RemainingSeconds = research.RemainingSeconds;
            return data;
        }

        /// <summary>将已校验的存档恢复到独立据点防守 Model。</summary>
        public bool TryRestore(DefenseRunSaveData data, DefenseConfigCatalogDefinition config, out string error)
        {
            error = null;
            if (data == null || data.SaveVersion < 1 || data.SaveVersion > DefenseRunSaveData.CurrentVersion ||
                string.IsNullOrEmpty(data.RunId) || data.Wave == null ||
                !DefenseWaveSystem.TryGetWave(config, data.Wave.WaveIndex, out var savedWave))
            {
                error = "据点防守存档内容或版本无效";
                return false;
            }
            if (!StartRun(data.RunId, data.CharacterId, config, false, out error)) return false;
            Model.MapId = data.MapId;
            Model.BaseHealth = data.BaseHealth;
            Model.BaseMaxHealth = data.BaseMaxHealth;
            if (TryRestorePosition(data.BasePosition, out var basePosition)) Model.BasePosition = basePosition;
            Model.BaseBuildRemainingSeconds = data.BaseHealth <= 0 ? RestoreRemaining(data.BaseBuildRemainingSeconds) : 0f;
            if (data.BaseHealth > 0 && data.BaseRepairHealth > 0)
            {
                Model.BaseRepairRemainingSeconds = RestoreRemaining(data.BaseRepairRemainingSeconds);
                if (Model.BaseRepairRemainingSeconds > 0f) Model.BaseRepairHealth = data.BaseRepairHealth;
            }
            Wave.WaveIndex = data.Wave.WaveIndex;
            Wave.Phase = DefenseWavePhase.Rest;
            float preparation = savedWave.PreparationSeconds;
            Wave.PhaseRemainingSeconds = data.Wave.Phase == DefenseWavePhase.Rest
                ? Mathf.Clamp(data.Wave.PhaseRemainingSeconds, 0f, preparation)
                : preparation;
            var supply = this.GetModel<DefenseSupplyModel>();
            supply.Clear();
            if (data.Supply != null)
            {
                foreach (var item in data.Supply.Inventory) supply.Inventory[item.Key] = item.Value;
                foreach (var item in data.Supply.PickupRemaining) supply.PickupRemaining[item.Key] = item.Value;
                if (data.Supply.PickupPositions != null)
                    foreach (var item in data.Supply.PickupPositions)
                        if (item.Value != null && supply.PickupRemaining.ContainsKey(item.Key))
                            supply.PickupPositions[item.Key] = new Vector2(item.Value.X, item.Value.Y);
                foreach (var source in config.SupplySources)
                    if (source.SourceType == "MapPickup" && source.RuleId == config.Rule.Id &&
                        supply.PickupRemaining.ContainsKey(source.SourceId))
                        supply.PickupPositions.TryAdd(source.SourceId, new Vector2(source.PositionX, source.PositionY));
            }
            var facility = this.GetModel<DefenseFacilityModel>();
            facility.Facilities.Clear();
            if (data.Facility?.Facilities != null)
                foreach (var item in data.Facility.Facilities)
                {
                    if (item == null || string.IsNullOrEmpty(item.InstanceId) || IsMergedService(item.FacilityId) ||
                        (!TryRestorePosition(item.Position, out var position) &&
                         !TryRestoreLegacyPosition(config, item.PointId, out position))) continue;
                    var restored = new DefenseFacilityState
                    {
                        InstanceId = item.InstanceId, FacilityId = item.FacilityId, Position = position,
                        QuarterTurns = (byte)(item.QuarterTurns % 4), IsMapPreset = item.IsMapPreset,
                        BuildRemainingSeconds = RestoreRemaining(item.BuildRemainingSeconds),
                        Level = item.Level, Health = item.Health, MaxHealth = item.MaxHealth,
                        HasTakenDamage = item.HasTakenDamage || item.Health < item.MaxHealth,
                        AttackCooldown = item.AttackCooldown,
                        UpgradeRemainingSeconds = RestoreRemaining(item.UpgradeRemainingSeconds)
                    };
                    if (restored.Health > 0 && restored.BuildRemainingSeconds <= 0f &&
                        restored.UpgradeRemainingSeconds <= 0f && item.RepairHealth > 0)
                    {
                        restored.RepairRemainingSeconds = RestoreRemaining(item.RepairRemainingSeconds);
                        if (restored.RepairRemainingSeconds > 0f) restored.RepairHealth = item.RepairHealth;
                    }
                    facility.Facilities[item.InstanceId] = restored;
                }
            if (data.Facility?.PendingBuilds != null)
                foreach (var item in data.Facility.PendingBuilds)
                {
                    if (item == null || string.IsNullOrEmpty(item.FacilityId) || IsMergedService(item.FacilityId) ||
                        RestoreRemaining(item.RemainingSeconds) <= 0f ||
                        !TryRestoreLegacyPosition(config, item.PointId, out var position)) continue;
                    string instanceId = "legacy-build." + item.PointId;
                    facility.Facilities.TryAdd(instanceId, new DefenseFacilityState
                    {
                        InstanceId = instanceId, FacilityId = item.FacilityId, Position = position,
                        Level = 1, BuildRemainingSeconds = item.RemainingSeconds
                    });
                }
            var research = this.GetModel<DefenseResearchModel>();
            research.Clear();
            if (data.Research != null)
            {
                foreach (var researchId in data.Research.UnlockedResearchIds) research.UnlockedResearchIds.Add(researchId);
                if (!string.IsNullOrEmpty(data.Research.PendingResearchId) &&
                    !research.UnlockedResearchIds.Contains(data.Research.PendingResearchId) &&
                    RestoreRemaining(data.Research.RemainingSeconds) > 0f)
                {
                    research.PendingResearchId = data.Research.PendingResearchId;
                    research.RemainingSeconds = data.Research.RemainingSeconds;
                }
            }
            // 兼容早期存档中的掉落编号，避免重开本波时覆盖尚未拾取的旧掉落。
            foreach (var id in supply.PickupRemaining.Keys)
                if (id.StartsWith("enemy.", System.StringComparison.Ordinal) && int.TryParse(id.Substring(6), out int entityId))
                    this.GetModel<SurvivorModel>().ReserveEntityId(entityId);
            if (data.Player != null)
            {
                var player = this.GetModel<SurvivorPlayerModel>();
                player.Position = new Vector2(data.Player.X, data.Player.Y);
                player.Facing = new Vector2(data.Player.FacingX, data.Player.FacingY);
                player.Health = Mathf.Clamp(data.Player.Health, 1, player.MaximumHealth);
                player.HurtClock = Mathf.Max(0, data.Player.HurtClock);
                var magazine = this.GetModel<SurvivorMagazineModel>();
                magazine.Rounds = Mathf.Clamp(data.Player.Rounds, 0, magazine.Capacity);
                magazine.ReloadDuration = Mathf.Max(0, data.Player.ReloadDuration);
                magazine.ReloadRemaining = Mathf.Clamp(data.Player.ReloadRemaining, 0, magazine.ReloadDuration);
            }
            return true;
        }

        /// <summary>旧存档缺少进度字段时按零恢复，忽略无效时钟。</summary>
        private static float RestoreRemaining(float seconds)
            => seconds > 0f && !float.IsInfinity(seconds) ? seconds : 0f;

        /// <summary>用现有检查点坐标格式保存建筑的战场平面位置。</summary>
        private static DefensePickupLocation CapturePosition(Vector2 position)
            => new DefensePickupLocation { X = position.x, Y = position.y };

        /// <summary>旧存档中的独立服务设施已归入主据点，无须恢复占地。</summary>
        private static bool IsMergedService(string facilityId) =>
            facilityId == DefenseFacilitySystem.MedicalStationId || facilityId == DefenseWorkshopSystem.FacilityId;

        private static bool TryRestorePosition(DefensePickupLocation data, out Vector2 position)
        {
            position = default;
            if (data == null || float.IsNaN(data.X) || float.IsInfinity(data.X) ||
                float.IsNaN(data.Y) || float.IsInfinity(data.Y)) return false;
            position = new Vector2(data.X, data.Y);
            return true;
        }

        /// <summary>旧版固定点配置仅用于还原旧检查点里的建筑坐标。</summary>
        private static bool TryRestoreLegacyPosition(DefenseConfigCatalogDefinition config, string pointId, out Vector2 position)
        {
            position = default;
            if (string.IsNullOrEmpty(pointId)) return false;
            foreach (var point in config.BuildPoints)
                if (point.Id == pointId && point.MapId == config.Rule.MapId)
                    return TryParsePosition(point.Position, out position);
            return false;
        }

        public void Stop()
        {
            if (!Model.Active) return;
            this.GetSystem<RunMissionSystem>()?.Stop();
            waveCheckpoint = null;
            Targets.Stop();
            this.GetSystem<DefenseGroundWeaponSystem>()?.Stop();
            this.GetSystem<DefenseBackpackSystem>()?.Stop();
            this.GetSystem<DefenseWorkshopSystem>()?.Stop();
            Model.Clear();
            this.GetModel<DefenseWaveModel>().Clear();
            this.GetModel<DefenseSupplyModel>().Clear();
            this.GetModel<DefenseFacilityModel>().Clear();
            this.GetModel<DefenseResearchModel>().Clear();
        }
    }
}
