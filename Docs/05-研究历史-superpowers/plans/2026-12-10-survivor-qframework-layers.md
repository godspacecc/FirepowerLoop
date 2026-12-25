# Survivor QFramework 层级明确化实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use `executing-plans` to implement this plan task-by-task. Steps use checkbox syntax for tracking.

**Goal:** 将 Survivor 的拾取、敌人、武器、状态效果和强化运行状态归入注册的 QFramework Model/System，消除未注册的领域 Runtime 状态所有者。

**Architecture:** `SurvivorSystem` 保留唯一战斗 LifeCycle 回调与明确阶段编排。拾取、敌人、武器、状态效果和强化成为注册的 `AbstractSystem`；可跨系统访问的运行状态进入对应注册 Model，跨域操作通过稳定 ID、窄查询/命令及不可变事件载荷传递。现有 Economy、StatusEffect、SceneFlow System 保留职责。

**Tech Stack:** Unity C#, QFramework `AbstractModel` / `AbstractSystem`, 现有 `IRuntimeConfigProvider`, Unity EditMode NUnit。

**Spec:** [Survivor QFramework 层级明确化设计](../specs/2026-12-10-survivor-qframework-layers-design.md)

## 前置依赖与工作区基线

- 当前工作区有一项尚未提交的非幸存者玩法清理，改动了本计划部分接入文件。用户于 2026-12-10 明确要求直接开始；实际文件有重叠，但任务移除与本次幸存者领域迁移语义相容。
- 以工作区现有内容为实施基线，保留任务/挑战移除及其它清理差异；不从 HEAD 恢复重叠文件，不新增已移除的任务路径。本次与清理同文件的改动需谨慎整合，最终只能选择性记录本计划的变更。
- 不创建默认 worktree。开始前已读取 `Docs/Unity工程资源目录规范.md`；新增代码只放到现有 `Model/Arcade` 与 `System/Survivor` 职责目录。

## 实施结果（2026-12-10）

- 代码迁移已完成：四个 Model、敌人/武器/拾取三个 System 在 `Game` 注册；战斗阶段仍由唯一 `SurvivorSystem` 更新回调显式编排。
- 普通敌人死亡通过 `SurvivorEnemyDefeatedEvent` 将不可变快照交给拾取 System；武器按稳定 ID 调用敌人 System 查询与提交伤害。领域实体状态放在所属 Model，不再保留三个未注册 `Survivor*Runtime` owner。
- Unity Editor 已刷新并完成脚本编译；结束时 `isCompiling=false`、未播放，最新编译没有新增 Error。Console 中较早的错误消息为历史记录。
- 独立只读代码审查未发现本次 Model/System 迁移的 Critical、Important 或 Minor 问题；审查范围排除了并行非幸存者清理。
- 未运行测试或 Player Build。项目级指令限制本轮不运行测试；以下行为测试清单保留为后续获准验证项，不能据此宣称行为测试通过。

## 全局约束

- 保留唯一 `SurvivorSystem` 战斗 `LifeCycle.RegisterUpdate`；其他 Survivor System 不自行注册 Update。
- 保持有效帧门、暂停门和当前战斗阶段顺序。
- `SurvivorEnemySystem` 是敌人生命/死亡的唯一写入者；武器只向其提交伤害和目标查询。
- `SurvivorPickupSystem` 是地面掉落的唯一所有者；金币持久化仍由 `SurvivorEconomySystem` 执行。
- `SurvivorStatusEffectSystem` 是状态生命周期唯一所有者；DoT 通过稳定目标 ID 回到敌人伤害事务。
- 不按 partial 文件数量创建 System，不引入通用可变 context。
- 保留配置源、现有平衡、场景、Prefabs、表现资源和动态资源地址；不得手改 Luban 生成代码/bytes。
- 本轮用户授权的是实施，未单独要求新增或运行测试；按工作区执行指令，本轮不新增/运行测试。若之后获准测试，只用真实完整 `testMethod`，单方法、`maxTests=1`、`includePassingTests=true`；不运行全量套件或 Unity Build/Player Build。
- 任何 C# 新增/移动都要生成/保留对应 `.meta`；核心手写类、字段及方法加中文注释。

## Review Focus

1. **只有一个战斗 LifeCycle 更新**：`SurvivorSystem` 是唯一注册者；领域 System 被显式阶段 API 调用，不依赖注册顺序。
2. **目标死亡单次结算**：普通死亡的击杀计数、状态清理、金币/经验掉落仍恰好一次；特殊自毁仍不触发普通击杀奖励。
3. **系统清理与 ID 复用**：Stop/新局清空各领域 Model，旧状态不能泄漏到复用实体 ID。
4. **帧顺序与跨域伤害**：DoT、敌人移动、敌方弹丸、玩家武器、拾取结算的相对先后保持当前行为。
5. **持久化失败**：金币保存失败时现场掉落保留，原冷却与重试行为不变。

---

### Task 1: 注册领域 Models 与 Systems

**Files:**
- Create: `Client/Assets/Game/Scripts/Model/Arcade/SurvivorEnemyModel.cs` and `.meta`
- Create: `Client/Assets/Game/Scripts/Model/Arcade/SurvivorWeaponModel.cs` and `.meta`
- Create: `Client/Assets/Game/Scripts/Model/Arcade/SurvivorPickupModel.cs` and `.meta`
- Create: `Client/Assets/Game/Scripts/Model/Arcade/SurvivorStatusEffectModel.cs` and `.meta`
- Create: `Client/Assets/Game/Scripts/System/Survivor/SurvivorEnemySystem.cs` and `.meta`
- Create: `Client/Assets/Game/Scripts/System/Survivor/SurvivorWeaponSystem.cs` and `.meta`
- Create: `Client/Assets/Game/Scripts/System/Survivor/SurvivorPickupSystem.cs` and `.meta`
- Modify: `Client/Assets/Game/Scripts/Game.cs`
- Modify/Test: `Client/Assets/Tests/EditMode/SurvivorRuntimeTests.cs`

**Interfaces:**
- `Game.RegisterModels` registers four domain state Models before Systems.
- `Game.RegisterSystems` registers the three new domain Systems before `SurvivorSystem`; existing Economy, StatusEffect and SceneFlow Systems remain registered.
- `SurvivorModel` gains the shared player position/facing and a monotonically increasing `NextEntityId()` method. No other System writes its upgrade choices or persistent wallet fields.
- Each domain Model exposes mutation only to its owning System; tests and cross-domain callers use System APIs.

- [ ] Add `DomainSystemsAreRegisteredAndOnlyBattleSystemRegistersUpdate`; assert four Models and three Systems are resolvable from the architecture and `SurvivorSystem` is the sole Survivor LifeCycle owner.
- [ ] Run the exact structural test and confirm it fails because the registered domain Systems/Models are absent.
- [x] Add Models with Chinese comments and only state required by their owners: enemy/horde state, weapon clocks/projectiles/zones, pickup collections/timers/random state, status target effects.
- [x] Add System shells with `Configure(...)`, `BeginRun()`, `Stop()` and explicit phase methods; do not register additional LifeCycle callbacks.
- [x] Register them through `Game.cs`; structural test execution is deferred.

### Task 2: Move pickup behavior into `SurvivorPickupSystem`

**Files:**
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorPickupSystem.cs`
- Modify: `Client/Assets/Game/Scripts/Model/Arcade/SurvivorPickupModel.cs`
- Modify after cleanup baseline: `SurvivorSystem.cs`, `SurvivorSystem.Gold.cs`, `SurvivorPickupRuntime.cs`, `SurvivorSceneFlowSystem.cs`
- Modify/Test: `Client/Assets/Tests/EditMode/SurvivorRuntimeTests.cs`, `SurvivorGoldEntryInteractionTests.cs`

**Interfaces:**
- `SurvivorPickupSystem.TryDropExperience(Vector2 position)` and `TryDropGold(Vector2 position,int birthHealth,int damage)` consume the shared `SurvivorModel` entity sequence. `SurvivorEnemyDefeatedEvent` carries the immutable death snapshot into pickup settlement.
- `TickExperienceDrops(bool collectAll,Vector2 player,double pickupRadius,SurvivorRunState state,ISurvivorCombatViewPort view)` and `TickGold(float dt,Vector2 player,double pickupRadius,SurvivorEconomySystem economy,ISurvivorCombatViewPort view,out string error)` preserve order and failure result.
- Presentation and distance use the existing View port; gold writes use Economy System; drop state is in Pickup Model.

- [ ] Update structure test to `PickupSystemOwnsDropStateWithoutAddingFrameSystem`; assert `SurvivorPickupSystem` is registered and no `SurvivorPickupRuntime` field is held by `SurvivorSystem`.
- [ ] Keep and adapt exact behavior tests: `DropUpdateReusesStableScratchBuffers`, `GoldWriteFailureKeepsDropUntilCooldownRetrySucceeds`, `FullDropBudgetMergesExperienceWithoutLoss`, `GlobalPickupCollectsDistantDropsEveryThirtyActiveSeconds`, `KillCreatesExperienceOnGroundWithoutRemoteCollection`.
- [x] Move drop generation, reusable ID buffers, budgets, random streams, global collection and retry timers into Pickup Model/System.
- [x] Keep `SurvivorSystem` as caller/facade for pickup phase, error tip presentation and Stop; publish death snapshots for pickup settlement and remove `SurvivorPickupRuntime`.
- [ ] Run each exact method separately and confirm pass.

### Task 3: Move status instances into `SurvivorStatusEffectModel`

**Files:**
- Modify: `Client/Assets/Game/Scripts/Model/Arcade/SurvivorStatusEffectModel.cs`
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorStatusEffectSystem.cs`
- Modify: `Client/Assets/Game/Scripts/Game.cs`
- Modify/Test: `Client/Assets/Tests/EditMode/SurvivorStatusEffectSystemTests.cs`, focused status fixtures

**Interfaces:**
- The registered System keeps validated effect definitions and public commands/queries; target IDs, effect stacks, shield pools, aura clocks and fractional damage live in the registered Model.
- Existing `Apply`, `Tick`, `MovementSeconds`, `TryGetSnapshot`, `TryAbsorbShield`, `RemoveTarget`, `BeginRun`, and `EndRun` semantics remain.

- [ ] Add `StatusInstancesLiveInRegisteredModel`; verify System state dictionary is removed and Model is architecture-resolvable.
- [ ] Run the exact new method and confirm it fails before moving state.
- [x] Move mutable status instances and aura clocks to Model; keep configuration definitions and algorithms in System.
- [x] Route periodic status damage through `SurvivorEnemySystem` as the single enemy damage/death owner.
- [ ] Run exact status behavior methods for burn fractions, movement expiry/aggregation, shield pool aggregation, aura timing, target removal and Stop.

### Task 4: Move enemy and horde ownership/behavior into `SurvivorEnemySystem`

**Files:**
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorEnemySystem.cs`
- Modify: `Client/Assets/Game/Scripts/Model/Arcade/SurvivorEnemyModel.cs`
- Move/refactor after cleanup baseline: `SurvivorSystem.Enemies.cs`, `.Horde.cs`, `.SpecialEnemies.cs`, `.GroundEntry.cs`, relevant portions of `SurvivorSystem.cs`, `.Enchantments.cs`
- Modify/Test: `SurvivorRuntimeTests.cs`, `SurvivorSpecialEnemyTests.cs`, `SurvivorEnemyCombatTests.cs`, `SurvivorSpecialFacingTests.cs`, `SurvivorElementTests.cs`

**Interfaces:**
- `TickHorde(float dt)`, `AdvanceEnchantments(float dt)`, `TickEnemies(float dt)`, `AdvanceHostileProjectiles(float dt)`, and `RebuildHordeSpatial()` are explicit stages called by `SurvivorSystem`.
- `TryGetTarget(int id,out SurvivorEnemySnapshot snapshot)`, `QueryTargets(...)`, `CanAimGroundBody(...)`, `TryGroundBodySweep(...)`, `ApplyEffectPayload(...)`, and `ApplyDamage(int id,int damage,Vector2? source)` are narrow cross-system APIs. Special self-destruction is resolved internally by the Enemy System without normal rewards.
- Enemy movement receives the SlimeBottle area-slow query as an injected narrow delegate from `SurvivorSystem`; Enemy does not look up `SurvivorWeaponSystem` or read its Model.
- Normal death emits one immutable `SurvivorEnemyDefeatedEvent` with position, birth health and damage needed by Survivor/Pickup settlement. Special self-destruction follows the non-reward path.

- [ ] Update structure test to `EnemySystemOwnsEnemyAndHordeStateWithoutAddingFrameSystem`; verify registered System/Model and no `SurvivorEnemyRuntime`/`BindTick` owner.
- [ ] Add a damage transaction test asserting one death event, one kill settlement and one pickup request for a normal kill; add/retain a special self-destruction test asserting no normal reward.
- [x] Move enemy/horde/special state and methods into Enemy Model/System. Replace direct weapon dictionary access with stable-ID queries and damage commands.
- [x] Keep presentation through `ISurvivorCombatViewPort`, and player/run inputs through `SurvivorModel` plus narrow System APIs.
- [ ] Run exact tests: `PauseFreezesClockEnemiesAndInputPresentation`, `HordePausedFrameDoesNotAdvanceOrExpand`, `PausedFrameAndStopFreezeThenClearSpecialState`, `VisibilityHiddenEnemyStillTakesProjectileDamageAndDropsExperience`, plus the new death transaction checks.

### Task 5: Move weapon behavior into `SurvivorWeaponSystem`

**Files:**
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorWeaponSystem.cs`
- Modify: `Client/Assets/Game/Scripts/Model/Arcade/SurvivorWeaponModel.cs`
- Move/refactor after cleanup baseline: `SurvivorSystem.Modifiers.cs`, `.Magazine.cs`, `.DroneFlame.cs`, `.Molotov.cs`, `.SlimeBottle.cs`, `.Support.cs`, and weapon methods in `SurvivorSystem.cs`
- Modify/Test: `SurvivorRuntimeTests.cs`, `SurvivorElementTests.cs`, `SurvivorEnchantTests.cs`, `SurvivorSpecialEnemyTests.cs`, `SurvivorRefreshUiTests.cs`

**Interfaces:**
- `Tick(float dt,Vector2 moveInput)` retains current weapon sub-order: visual effects, rifle reload, fire, drone, Molotov, SlimeBottle, support, then projectiles.
- Weapon target selection uses `SurvivorEnemySystem` snapshots/spatial queries; hits call `SurvivorEnemySystem.ApplyDamage`. Weapon state never writes enemy health or removes enemy identities.
- Preserve existing public modifier/weapon upgrade detail queries through `SurvivorSystem` as a façade during this migration.

- [ ] Update structure test to `WeaponSystemOwnsWeaponStateWithoutAddingFrameSystem`; assert no `SurvivorWeaponRuntime` owner, no `BindTick`, and only one frame registration.
- [ ] Add a same-frame contract test: direct weapon hit resolves enemy damage/death before the same frame's pickup phase; no split/area child inherits direct-hit status unless currently specified.
- [x] Move weapon state, timers, flight/zone snapshots, aiming and projectile advancement into Weapon Model/System.
- [x] Keep each hit/area damage call routed through Enemy System; keep player cooldown presentation through the View port.
- [ ] Run exact methods: `AutoWeaponsWaitUntilTargetIsVisible`, `RifleProjectileStopsAtWallBeforeHittingEnemy`, `VisibilityHiddenEnemyStillTakesProjectileDamageAndDropsExperience`, `MolotovBurnsForThreeSecondsWithoutSpendingRifleAmmo`, `AllThreeKindsCoexistAndSpeedIsLinear`, and the focused weapon pause/reload/Stop methods.

### Task 6: Reduce `SurvivorSystem` to explicit orchestration and audit remaining partials

**Files:**
- Modify after cleanup baseline: `SurvivorSystem.cs` and remaining `SurvivorSystem.*.cs`
- Modify: `Client/Assets/Game/Scripts/Game.cs`, `SurvivorModel.cs`
- Historical scope: focused Survivor tests and the [execution record at the time](https://github.com/godspacecc/FirepowerLoop/blob/1b763eeb5f3cade4f6e94f04dd4ce105138ce84e/Docs/02-%E7%94%9F%E4%BA%A7%E8%AE%A1%E5%88%92/%E6%89%A7%E8%A1%8C%E6%80%BB%E6%B8%85%E5%8D%95.md).

**Interfaces:**
- `SurvivorSystem.TickFrame` keeps the exact current pause gate and phase order, calling registered Systems explicitly.
- Existing UI and SceneFlow public API remains during this refactor; private field aliases to domain Models are removed.
- Player movement/run state and player damage/recovery stay in `SurvivorSystem`/`SurvivorModel`; upgrade drafting moves to the separate owner in Task 7. Removed non-Survivor mission/challenge logic is not recreated.

- [x] Replace runtime aliases and delegates with registered System calls; remove `SurvivorEnemyRuntime`, `SurvivorWeaponRuntime`, and `SurvivorPickupRuntime` source/meta files.
- [x] Confirm all remaining `SurvivorSystem` partials are explicitly the same registered System and cover its player/run orchestration responsibilities; no hidden mutable subsystem owner remains.
- [ ] Run focused integration tests individually, one exact method per call, for pause, Stop, re-entry, DoT death, pickup persistence and weapon targeting.
- [x] Verify Unity is not in Play, Boot is not dirty, new C# assets have `.meta`, and only one Survivor `LifeCycle.RegisterUpdate` exists. No authoritative config source or generated bytes were changed for this refactor.
- [x] Update execution checklist with actual results and boundaries. Do not claim the concurrent non-Survivor cleanup as part of this refactor.

---

### Task 7: Extract upgrade drafting into `SurvivorUpgradeSystem`

**Files:**
- Create: `Client/Assets/Game/Scripts/Model/Arcade/SurvivorUpgradeModel.cs` and `.meta`
- Create: `Client/Assets/Game/Scripts/System/Survivor/SurvivorUpgradeSystem.cs` and `.meta`
- Modify: `Client/Assets/Game/Scripts/Game.cs`, `Model/Arcade/SurvivorModel.cs`, `Utility/Arcade/SurvivorRules.cs`
- Modify: `System/Survivor/SurvivorSystem.cs`, `SurvivorSystem.Recovery.cs`, `SurvivorWeaponSystem.cs`, `SurvivorWeaponSystem.Modifiers.cs`, `SurvivorWeaponSystem.Battle.cs`, `SurvivorSceneFlowSystem.cs`
- Modify: `Controller/UICtrl/Survivor/SurvivorUpgradeUICtrl.cs`
- Update existing compile-time references in Survivor runtime, rules, element, recovery and refresh EditMode sources; do not add tests or run them.

**Interfaces:**
- `SurvivorUpgradeSnapshot` is immutable and contains copied choices, choice revision and remaining refresh budget. `SurvivorUpgradeSystem.Snapshot` returns the current copy; `HasOffer` is the scene-flow readiness query.
- `SurvivorUpgradeSystem.Configure(SurvivorConfiguration)`, `BeginRun(int refreshes,int seed)`, `Stop()`, `Offer()`, `TryChoose(int revision,int upgradeId,out SurvivorUpgradeDefinition definition)`, `CanRefresh(int revision,int slot)`, `Refresh(int revision,int slot)`, `LevelOf(int id)`, `Bonus(string kind)` and generic detail queries own the upgrade flow and state; the run seed preserves deterministic weighted choices.
- `SurvivorRunState` retains pending choices; only a successful `SurvivorUpgradeSystem.TryChoose` consumes one, after validating the current revision, visible candidate, eligibility and run state.
- `SurvivorWeaponSystem.CanChooseModifier` owns weapon-specific eligibility and reads `SurvivorUpgradeModel`. General exclusive-group validation is owned only by `SurvivorUpgradeSystem`.
- `SurvivorSystem` keeps its stable choose/refresh/detail facade and coordinates selected effects through their owning Systems. `SurvivorUpgradeUICtrl` reads the immutable upgrade snapshot directly but submits choice/refresh intent through `SurvivorSystem`.

- [x] Register the new Model/System in `Game`; move upgrade levels, offers, revision and refresh budget out of `SurvivorRunState` and `SurvivorModel`; add `SurvivorRunState.ConsumePendingChoice()`.
- [x] Move eligibility, shared route exclusivity, weighted offer, first-drone preference, refresh and generic bonus/detail queries into `SurvivorUpgradeSystem`; preserve the single LifeCycle callback.
- [x] Rewire SurvivorSystem, weapon/recovery rules, scene-flow readiness and upgrade UI; keep weapon/pickup/player effect application in their existing owners.
- [x] Update existing code/test-source references to the new state owner without adding test cases. Do not run tests.
- [x] Run static reference and diff checks, refresh the Unity AssetDatabase, inspect Console error deltas, and complete read-only code review. Do not run tests or builds.
- [ ] Refresh Unity scripts and inspect the full compile-error delta against the recorded baseline. Run `git diff --check`; do not run Unity tests or builds.
- [ ] Record actual evidence in the task checklist; commit only this task's code/docs and its checklist hunk, then push to `origin` if verification is clean.