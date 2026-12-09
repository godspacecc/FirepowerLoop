# Survivor System Boundaries Implementation Plan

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
