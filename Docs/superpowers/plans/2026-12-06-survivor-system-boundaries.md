# Survivor System Boundaries Implementation Plan

> 历史计划：2026-12-06 至 2026-12-09 的拾取、经济、运行模块及状态效果实现已按当时方案完成。2026-12-10 起，普通 `Survivor*Runtime` 领域状态容器的架构选择由[QFramework 层级明确化设计](../specs/2026-12-10-survivor-qframework-layers-design.md)取代；下一阶段另行计划和验收。

> **For agentic workers:** REQUIRED SUB-SKILL: Use `executing-plans` to implement this plan task-by-task. Steps use checkbox syntax for tracking.

**Goal:** Keep Survivor behavior stable while removing per-frame pickup array allocations and placing economy, pickup, enemy, and weapon state behind clear owners.

**Architecture:** `SurvivorSystem` remains the only battle-frame orchestrator. `SurvivorEconomySystem` owns wallet and character selection writes without a frame callback. Plain runtime modules for pickups, enemies, and weapons are owned and ticked by the battle system in the existing phase order.

**Tech Stack:** Unity C#, QFramework `AbstractSystem`, EditMode NUnit tests, existing `SurvivorGoldFileStore` and runtime configuration provider.

**Spec:** [2026-12-06-survivor-system-boundaries-design.md](../specs/2026-12-06-survivor-system-boundaries-design.md)

## Global Constraints

- Preserve the current local save format and compatibility behavior.
- Do not add a base, expedition, offline reward, or new progression wallet.
- Do not convert every partial file into an `AbstractSystem`.
- Runtime modules do not register their own `LifeCycle` callbacks.
- `SurvivorSceneFlowSystem` retains asynchronous scene entry, exit, cancellation, and rollback.
- Do not change balance values, configuration, dynamic resources, prefabs, scenes, or UI visuals.
- Do not run a Unity build or Player Build.
- Every Unity test invocation uses one real full `testMethod`, `maxTests=1`, and `includePassingTests=true`; never fall back to a full suite.
- New scripts stay under the existing `Client/Assets/Game/Scripts/System/Survivor` category and receive unique `.meta` files.

## Review Focus

1. A failed gold write must retain the coin, display the existing throttled error, and retry after the existing cooldown. Pin with `Game.Tests.SurvivorRuntimeTests.GoldWriteFailureKeepsDropUntilCooldownRetrySucceeds`.
2. Pickup removals must not skip or reorder remaining dictionary entries after copying IDs. Pin with `Game.Tests.SurvivorRuntimeTests.FullDropBudgetMergesExperienceWithoutLoss` and a new `DropUpdateReusesStableScratchBuffers` test.
3. Character purchase, selection, restore, and failed persistence must leave model values and the on-disk wallet consistent. Pin with `Game.Tests.SurvivorCharacterTests.PurchaseSelectionAndStopUseAuthoritativeCatalog` and `Game.Tests.SurvivorCharacterTests.RememberedCharacterRestoresAcrossSessionsAndRejectsFailedWrites`.
4. Pausing and stopping the battle must freeze then clear enemy runtime state without adding another update callback. Pin with `Game.Tests.SurvivorRuntimeTests.PauseFreezesClockEnemiesAndInputPresentation` and `Game.Tests.SurvivorSpecialEnemyTests.PausedFrameAndStopFreezeThenClearSpecialState`.
5. Weapon targeting, projectile damage, and resulting drops must keep the same ordering through module boundaries. Pin with `Game.Tests.SurvivorRuntimeTests.AutoWeaponsWaitUntilTargetIsVisible`, `Game.Tests.SurvivorRuntimeTests.RifleProjectileStopsAtWallBeforeHittingEnemy`, and `Game.Tests.SurvivorRuntimeTests.VisibilityHiddenEnemyStillTakesProjectileDamageAndDropsExperience`.

---

### Task 1: Reuse pickup ID buffers

**Files:**
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorSystem.cs`
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorSystem.Gold.cs`
- Test: `Client/Assets/Tests/EditMode/SurvivorRuntimeTests.cs`

**Interfaces:** Adds separate reusable `List<int>` buffers for experience and gold IDs. The pickup loops copy keys in dictionary iteration order, then look up each ID before processing it. `Stop` clears contents while retaining capacity.

- [x] Add `DropUpdateReusesStableScratchBuffers`; assert the same experience and gold buffer instances are reused after repeated ticks and that entries still collect once.
- [x] Run `Game.Tests.SurvivorRuntimeTests.DropUpdateReusesStableScratchBuffers` (`testMethod`, `maxTests=1`, `includePassingTests=true`); confirmed the missing buffer field failed the test.
- [x] Replace both `ToArray()` snapshots with reusable ID buffers without changing processing order or mutation timing.
- [x] Run `Game.Tests.SurvivorRuntimeTests.DropUpdateReusesStableScratchBuffers` and `Game.Tests.SurvivorRuntimeTests.GoldWriteFailureKeepsDropUntilCooldownRetrySucceeds` as separate bounded calls (`maxTests=1`, `includePassingTests=true`); both pass. Also passed the exact-method checks `GoldPickupPersistsBeforeRemovalAndNewRunKeepsBalance` and `FullDropBudgetMergesExperienceWithoutLoss`.

### Task 2: Move persistent economy ownership

**Files:**
- Create: `Client/Assets/Game/Scripts/System/Survivor/SurvivorEconomySystem.cs` and `.meta`
- Modify: `Client/Assets/Game/Scripts/Game.cs`
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorSystem.Characters.cs`
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorSystem.Gold.cs`
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorSystem.cs`
- Modify callers: `SurvivorSceneFlowSystem`, `SurvivorEntryUICtrl`, `MainMenuShopUICtrl`
- Update focused tests that currently inject `SurvivorSystem.goldStore` or call its character methods.

**Interfaces:** `SurvivorEconomySystem` exposes `TryReadGold`, `TryReadCharacterShop`, `TryPurchaseCharacter`, `TryRestoreSelectedCharacter`, `TrySelectCharacter`, `BeginRun`, and `TryCollectRunGold`. It is registered before `SurvivorSystem`. It is command-driven and has no per-frame callback. `SurvivorSystem` keeps only battle state and asks the economy system to validate/select a character and begin a run.

- [x] Add `EconomySystemOwnsPersistentCharacterOperations`; its bounded RED run confirmed that the independent economy system is missing.
- [x] Update the focused character tests to exercise the economy API and pin sole ownership of `GoldBalance` and `SelectedCharacter`.
- [x] Move wallet, catalog, selection, purchase, run-token, and durable collection operations into `SurvivorEconomySystem`; keep public snapshot/event types stable.
- [x] Update composition and callers; 12 exact EditMode methods passed independently with `maxTests=1` and `includePassingTests=true`, including character, shop, entry, and gold-pickup behavior.

### Task 3: Extract pickup runtime

**Files:**
- Create: `Client/Assets/Game/Scripts/System/Survivor/SurvivorPickupRuntime.cs` and `.meta`
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorSystem.cs`
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorSystem.Gold.cs`
- Update focused tests to access pickup state through its owning module.

**Interfaces:** `SurvivorPickupRuntime` owns both drop dictionaries, random gold drops, global-pickup counters, retry time, visual definitions, and reusable ID buffers. `SurvivorSystem.TickFrame` calls it at the original pickup phase; it calls `SurvivorEconomySystem` for persistent gold collection.

- [x] Add `PickupRuntimeOwnsDropStateWithoutAddingFrameSystem`; its bounded RED run confirmed the runtime module was missing.
- [x] Preserve the original single update callback and tick the module at the prior experience and gold phases; gold retry tests verify retained coins and cooldown behavior.
- [x] Move pickup state and loops to `SurvivorPickupRuntime`; preserve original phase, distance checks, visibility calls, and retry break behavior.
- [x] Run `PickupRuntimeOwnsDropStateWithoutAddingFrameSystem`, `GoldPickupPersistsBeforeRemovalAndNewRunKeepsBalance`, `GoldWriteFailureKeepsDropUntilCooldownRetrySucceeds`, `FullDropBudgetMergesExperienceWithoutLoss`, `DropUpdateReusesStableScratchBuffers`, `GlobalPickupCollectsDistantDropsEveryThirtyActiveSeconds`, and `KillCreatesExperienceOnGroundWithoutRemoteCollection`; all passed as separate exact-method calls (`maxTests=1`, `includePassingTests=true`).

### Task 4: Extract enemy runtime

**Files:**
- Create: `Client/Assets/Game/Scripts/System/Survivor/SurvivorEnemyRuntime.cs` and `.meta`
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorSystem.Enemies.cs`
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorSystem.Horde.cs`
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorSystem.SpecialEnemies.cs`
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorSystem.cs`

**Interfaces:** `SurvivorEnemyRuntime` owns enemy and horde state and exposes `Tick(float dt)`, `Stop()`, and narrow target/damage operations needed by weapons. The battle system remains authoritative for phase ordering and player damage, and passes explicit callbacks for cross-domain effects; no general mutable context object is introduced.

- [x] Add `EnemyRuntimeOwnsEnemyAndHordeStateWithoutAddingFrameSystem`; its bounded RED run confirmed the enemy module was missing.
- [x] Run `Game.Tests.SurvivorRuntimeTests.PauseFreezesClockEnemiesAndInputPresentation`, `Game.Tests.SurvivorSpecialEnemyTests.PausedFrameAndStopFreezeThenClearSpecialState`, and `Game.Tests.SurvivorRuntimeTests.VisibilityHiddenEnemyStillTakesProjectileDamageAndDropsExperience` as separate bounded calls before implementation; all passed.
- [x] Move enemy, horde, special-enemy, navigation-cache, and spatial-index ownership behind `SurvivorEnemyRuntime`; preserve the existing death commit and frame ordering.
- [x] Run the same three methods as separate bounded calls after implementation; all passed. Also passed `SurvivorEnemyCombatTests.SpawnSwitchPausesBothSpawnPathsAndExistingEnemiesKeepMoving` and `SurvivorEnchantTests.DeadTargetStateIsRemovedAndDoesNotLeakToReusedIdentity`.

### Task 5: Extract weapon runtime and finalize boundaries

**Files:**
- Create: `Client/Assets/Game/Scripts/System/Survivor/SurvivorWeaponRuntime.cs` and `.meta`
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorSystem.cs`
- Modify weapon partials: `SurvivorSystem.Modifiers.cs`, `SurvivorSystem.DroneFlame.cs`, `SurvivorSystem.Molotov.cs`, `SurvivorSystem.SlimeBottle.cs`, `SurvivorSystem.Support.cs`, and `SurvivorSystem.Magazine.cs`
- Update focused tests that reflect fields transferred to runtime modules.

**Interfaces:** `SurvivorWeaponRuntime` owns weapon cooldowns, targeting, projectiles, and weapon-specific state. `SurvivorSystem.TickFrame` calls its phases at their existing positions and supplies only the enemy query/damage operations required by weapons.

- [x] Add `WeaponRuntimeOwnsProjectileAndWeaponStateWithoutAddingFrameSystem`; its bounded RED run confirmed the module was missing. Add `WeaponRuntimeAdvancesFromBattleFrameAndStops` to pin the existing frame entry and Stop cleanup.
- [x] Record the TDD deviation: the three behavior baseline methods were not run before extraction; the new ownership test was observed failing before implementation instead.
- [x] Move weapon and projectile state behind `SurvivorWeaponRuntime`; preserve phase order and route enemy deaths through the enemy runtime's single commit path.
- [x] Run `AutoWeaponsWaitUntilTargetIsVisible`, `RifleProjectileStopsAtWallBeforeHittingEnemy`, and `VisibilityHiddenEnemyStillTakesProjectileDamageAndDropsExperience` as separate bounded calls after extraction; all passed. Also passed `WeaponRuntimeAdvancesFromBattleFrameAndStops`, `ReloadFreezesDuringPauseAndResetsForNewRun`, `MolotovCooldownSnapshotTracksThrowPauseAndStop`, `SlimePauseStopAndReuseClearEffects`, and `MissileLocksGroupAcrossWallAndHitsOnlyAfterDescent` as separate exact-method calls.
- [x] Review ownership and call sites; one Survivor `LifeCycle.RegisterUpdate(Tick)` remains, runtime modules add no callbacks, and the experience/gold pickup loops contain no `ToArray()` snapshots.

## Completion Check

- [x] Read the final diff and inspect every changed caller, test, script, and `.meta` file.
- [x] Run each selected test only with its exact full `testMethod`, `maxTests=1`, and `includePassingTests=true`; record actual results.
- [x] Run scoped `git diff --check`; do not stage unrelated workspace changes.
- [x] Update `Docs/Plans/执行总清单.md` with implementation and verification evidence.
- Commit only this task's approved changes with a Chinese commit message and push to `origin` after all checks pass.

---

### Task 6: Add an independent, data-driven Survivor status effect system

**Scope update:** User confirmed on 2026-12-09 that timed weapon effects and enemy enchantments should share an independent status effect owner and source-effect configuration. This extends the earlier completed runtime split; it does not repeat Tasks 1–5.

**Files:**
- Create: `Config/DataCsv/survivor_status_effect.csv`
- Create: `Config/DataCsv/survivor_effect_application.csv`
- Modify: `Config/Defines/beans.xml`, `Config/Defines/tables.xml`, `Config/DataCsv/survivor_upgrade.csv`, `Config/DataCsv/survivor_enemy.csv`
- Modify: `Config/gen.bat`, `Config/README.md`
- Create: `Client/Assets/Game/Scripts/System/Survivor/SurvivorStatusEffectSystem.cs` and `.meta`
- Modify: `Client/Assets/Game/Scripts/Game.cs`, `SurvivorSystem.cs`, `SurvivorEnemyRuntime.cs`, `SurvivorWeaponRuntime.cs`, `SurvivorConfiguration.cs`, `SurvivorEnemyRoster.cs`
- Modify status producers/consumers: `SurvivorSystem.Modifiers.cs`, `SurvivorSystem.Elements.cs`, `SurvivorSystem.Enchantments.cs`, `SurvivorSystem.Enemies.cs`, `SurvivorSystem.Horde.cs`, `SurvivorSystem.SpecialEnemies.cs`, `SurvivorSystem.Gold.cs`
- Modify card display to read application presentation fields while retaining the existing layout and badges: `SurvivorUpgradeBoxCtrl.cs`; update only the needed keys in `Config/Localization/survivor.json` and generated localization through `Config/gen.bat`.
- Update focused tests: `SurvivorConfigTests.cs`, `SurvivorEnchantTests.cs`, `SurvivorRuntimeTests.cs`, `SurvivorSpecialEnemyTests.cs`, `SurvivorRefreshUiTests.cs`; add `SurvivorStatusEffectSystemTests.cs` and `.meta` if existing fixtures cannot express the new owner without broad reflection helpers.

**Interfaces:**
- `SurvivorStatusEffectDefinition` describes an effect ID, supported operation, stack policy, limit and duration policy. Supported operations for this migration are damage over time, movement slow, per-stack maximum-health bonus, per-stack movement-speed bonus and a capped shield pool.
- `SurvivorEffectApplicationDefinition` binds each source kind/ID and trigger pair to one effect ID, duration, magnitude formula and level curve. Weapon upgrades and enemy aura rows use the same application query; adding another source can bind an existing operation without modifying weapon or enemy effect logic. Different effect IDs may share an operation; snapshots aggregate compatible values, while movement applies the strongest active slow over each expiry interval.
- `SurvivorStatusEffectSystem` owns effect instances by target ID. Its public runtime boundary accepts an immutable payload and application count, advances with the existing combat `dt`, returns immutable modifier snapshots, absorbs shield damage, and removes one target or the current run. It never accepts `ArcadeEnemyRuntime`, `SurvivorWeaponRuntime`, a View, or a mutable shared context. The current configuration contract supports the five operations listed above and the two existing source paths; new operation algorithms, trigger paths, or visual kinds require a code adapter.
- `SurvivorSystem` remains the sole `LifeCycle` tick owner and explicitly advances the effect system at the former element/enchantment phase. Periodic damage is submitted through a narrow target host that routes it to `ApplyModifierDamage`; the enemy runtime remains the sole owner of health/death writes.
- `SurvivorWeaponRuntime.ModifierShot` stores immutable configured effect payloads captured at projectile fire time. No per-frame allocation is introduced for status iteration.

- [x] **Step 1: Add the two Luban source tables**
  Add the two e-group beans and `tables.xml` registrations. Put behavior/stack definitions in `survivor_status_effect.csv`; put upgrade/enemy source links, trigger, level curve, duration and display keys in `survivor_effect_application.csv`. Keep enemy aura interval/radius in `survivor_enemy.csv`. Remove the old element fields from upgrade rows and the enchant magnitude/stack/shield fields from enemy rows. Update the two generator table-count guards and documented counts, then run only `Config/gen.bat`. Config and generated-file changes are handled at their formal source boundaries.

- [x] **Step 2: Map and validate configuration references**
  Map generated rows into immutable definitions through `SurvivorConfiguration.FromTables`; reject duplicate IDs, invalid references/source-trigger pairs, unsupported operations/policies and invalid numeric bounds. Verify successful weapon/aura bindings and invalid effect/trigger rejection with exact methods.

- [x] **Step 3: Verify the status system behavior**
  Cover configured source lookup, strongest-value plus duration refresh for burn/frost, fractional damage carry and expiration, capped health/speed stacks, capped/replenishable shield, target removal and run reset with focused exact methods.

- [x] **Step 4: Implement `SurvivorStatusEffectSystem`**
  Register it in `Game.RegisterSystems`, configure it from the validated `SurvivorConfiguration`, and add `BeginRun`, `EndRun`, `Apply`, `Tick`, `TryGetSnapshot`, `TryAbsorbShield`, and `RemoveTarget`. Keep status state and reusable iteration buffers in the system. Submit periodic damage through the narrow host and preserve fractional DoT damage.

- [x] **Step 5: Route weapon and enemy sources through configured applications**
  Replace Fire/Frost switch handling with source application lookup when building the immutable shot payload; apply payloads only on the same first direct-hit path, excluding split children. Convert aura grants to source lookups and application counts. Preserve the aura pulse timing, radius, ground-entry exclusion, strongest slow with SlimeBottle, and current enchant stacking behavior.

- [x] **Step 6: Project effects through the existing combat authority**
  Read effect snapshots for movement, max-health healing delta, speed, shields and presentation. Preserve birth-health gold calculation before removing a dead target's effect state. Clear target effects on normal death and special-enemy removal; clear the run on Stop/restart. Keep the existing single frame order and existing effect presentation API.

- [x] **Step 7: Remove obsolete fields and config-specific UI branches**
  Delete the old status dictionaries/types and legacy numeric fields only after all readers migrate. Bind card text/values and existing Fire/Frost badge selection through the configured application display metadata. Keep the current card geometry and visual assets.

- [x] **Step 8: Verify and record**
  Run the focused config/provider and status integration methods with exact filters, one method per invocation and `includePassingTests=true`; run scoped `git diff --check`; inspect the Unity Console and Boot scene state. Do not run the full test suite, build or Player Build. Update `Docs/Plans/执行总清单.md` with actual results, then commit only this scope and push to `origin`.

**Execution evidence (2026-12-09):** Both new source tables and updated schemas were generated for client and server using `Config/gen.bat`; the documented Luban row counts are 46 source tables, 40 client tables and 35 server tables. No localization source changed because the applications reuse existing Fire/Frost keys. The final focused checks passed across 34 exact EditMode methods and 35 cases (`includePassingTests=true` for every test invocation), covering configuration/provider mapping and validation, permanent upgrade applications, same-operation aggregation, status refresh/expiry/caps/reset, weapon hits and DoT death settlement, aura timing/stacking/shield/birth-health, movement with SlimeBottle, pause/Stop/reused IDs, existing Molotov and shield behavior, card layout, and the no-extra-frame-update topology. A parameterized shield check contributed two cases. Review-driven aggregation, source-validation, fraction-mode, permanent-duration, UI-unit and fixture fixes were each followed by exact passing checks. A permanent upgrade card must use configured trigger/detail text that does not promise a timed expiry; no such card is currently configured. The Unity Boot scene remained clean and not in Play; no C# compiler errors appeared after historical console sequence 70044. The existing presentation projection still maps damage-over-time to Fire and movement slow to Frost, so a future Poison-style visual needs an explicit presentation adapter even when it reuses a supported operation. No full suite, Unity build, or Player Build was run. Final diff and Unity state checks are recorded in `Docs/Plans/执行总清单.md` after completion.

**Review focus:**
1. A burn tick that kills an enemy must use the single kill/drop transaction and preserve fractional damage.
2. Gold drops must use birth health after health enchantments increase `MaxHealth`.
3. A shield hit that breaks the enchant shield must still absorb the entire hit before native shield/health processing.
4. Frost expiration must restore the prior SlimeBottle-only movement multiplier on the exact next movement interval.
5. Death, special self-destruction, Stop and new-run reuse must not leak an effect to a later target with the same integer ID.
