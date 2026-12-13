# Survivor 错误码枚举化实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use `superpowers:executing-plans` to implement this plan task-by-task.

**Goal:** 将幸存者钱包、角色和场景流的机器错误类型改为枚举，并让相关界面统一用生成式 `Texts` 文案显示。

**Architecture:** `SurvivorErrorCode` 是 Utility、System、Controller 共用的错误类型。生产者返回枚举并把可读诊断信息单独放入 `errorDetail`；`SurvivorSceneFlowResult` 同样保存 `ErrorCode` 与 `ErrorDetail`。Controller 基础层的 `SurvivorErrorText` 统一映射到现有 `Texts` 属性。

**Tech Stack:** Unity 2022.3.55f1、C#、QFramework、现有 `TextsGenerated.cs`。

**Spec:** [2026-12-12-survivor-error-codes-design.md](../specs/2026-12-12-survivor-error-codes-design.md)

## Global Constraints

- 已核实的 `wallet.*`、`character.*` 机器错误码使用 `SurvivorErrorCode` 枚举，不以字符串决定分支或文案。
- 异常、文件、地图的可读详情保存在独立的 `errorDetail`，不参与错误类别判断。
- 固定玩家提示复用已有 `Texts` 属性；不新增本地化 JSON 键，不改全项目其他 `Loc.T` 调用。
- 不改变玩法规则、资源地址或正式视觉。
- 不运行测试、Player Build 或资源打包；实施时保留工作区中其他任务的未提交改动。

## Review Focus

- 钱包账本损坏：枚举为 `WalletReadFailed`，异常详情可用于日志，玩家看到既有读取失败文案。
- 余额不足购买：枚举为 `WalletInsufficient`，玩家看到既有余额不足文案。
- 角色未拥有：枚举为 `CharacterNotOwned`，开局和选角界面得到相同文案。
- 角色配置或外观准备失败：使用具体枚举成员，不能再借异常消息字符串识别类别。
- 地图加载或未知异常失败：使用场景错误类别并保留 `ErrorDetail`，不会被错误映射为钱包或角色错误。

---

## Files and ownership

- Create `Client/Assets/Game/Scripts/Utility/SurvivorErrorCode.cs`: shared enum and typed exception for known Survivor errors.
- Modify `Client/Assets/Game/Scripts/Utility/Save/SurvivorGoldFileStore.cs`: emit wallet/character codes plus optional diagnostic detail.
- Modify `Client/Assets/Game/Scripts/Utility/Config/IRuntimeConfigProvider.cs` and `LubanRuntimeConfigProvider.cs`: type the character catalog and icon configuration failures.
- Modify `Client/Assets/Game/Scripts/System/Survivor/SurvivorEconomySystem.cs`, `SurvivorSystem.cs`, and `SurvivorPickupSystem.cs`: propagate typed codes and details.
- Modify `Client/Assets/Game/Scripts/System/Survivor/SurvivorSceneFlowResult.cs` and `SurvivorSceneFlowSystem.cs`: carry enum and detail through entry, restart, and return flows.
- Modify `Client/Assets/Game/Scripts/Controller/Player/PlayerCtrl.cs`: throw the typed appearance failure.
- Create `Client/Assets/Game/Scripts/Controller/Base/SurvivorErrorText.cs`: map codes to existing generated text properties.
- Modify `Client/Assets/Game/Scripts/Controller/UICtrl/Home/StartUICtrl.cs`, `MainMenuShopUICtrl.cs`, `PauseUICtrl.cs`, `Client/Assets/Game/Scripts/Controller/UICtrl/Survivor/SurvivorEntryUICtrl.cs`, and `SurvivorResultUICtrl.cs`: use the shared mapper.
- Update existing callsites/assertions for the changed API in `Client/Assets/Tests/EditMode/CharacterEntryFailureTests.cs`, `CharacterUiTests.cs`, `MainMenuShopInteractionTests.cs`, `SurvivorCharacterTests.cs`, `SurvivorGoldEntryInteractionTests.cs`, `SurvivorGoldStoreTests.cs`, and `SurvivorRuntimeTests.cs`; do not add or run tests.

### Task 1: Define shared typed error contract

**Files:**
- Create: `Client/Assets/Game/Scripts/Utility/SurvivorErrorCode.cs` and Unity `.meta`.

**Interfaces:**
- Produces `SurvivorErrorCode` with the values in the spec, including `None`, wallet/character categories, `CharacterAppearanceFailed`, flow categories, and `Unexpected`.
- Produces `SurvivorErrorException(SurvivorErrorCode code, string detail = null)` for known typed failures that must cross an exception-only boundary.

- [x] Add the enum and exception in the existing `Game/Scripts/Utility` responsibility, with Chinese comments for the hand-written type and members.
- [x] Confirm only the two planned C# files are new and the `.meta` is present with a unique GUID.

### Task 2: Convert wallet, economy, and character configuration producers

**Files:**
- Modify: `Client/Assets/Game/Scripts/Utility/Save/SurvivorGoldFileStore.cs`
- Modify: `Client/Assets/Game/Scripts/Utility/Config/IRuntimeConfigProvider.cs`
- Modify: `Client/Assets/Game/Scripts/Utility/Config/LubanRuntimeConfigProvider.cs`
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorEconomySystem.cs`
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorSystem.cs`
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorPickupSystem.cs`
- Modify: `Client/Assets/Game/Scripts/Controller/UI/Survivor/SurvivorCharacterPortraitSet.cs`

**Interfaces:**
- Store and economy `Try...` methods return `out SurvivorErrorCode errorCode, out string errorDetail` for failures.
- Character config methods `TryGetSurvivorCharacters` and `TryGetSurvivorCharacterIcons` use the same typed outputs.
- `SurvivorSystem.TryPrepare` and `TryStart` propagate typed codes/details to scene flow. Gold pickup discards optional error outputs while preserving the existing retry behavior.

- [x] Replace store literals for wallet read, insufficient balance, invalid product, inactive run, transaction failure, unknown character, and unowned character with enum members; capture exception messages only in `errorDetail`.
- [x] Propagate the typed outputs through `SurvivorEconomySystem` and the two character config methods; update their direct callers in systems and portrait preparation.
- [x] Replace the hard-coded `wallet.read_failed` assignment in `SurvivorSystem` with `SurvivorErrorCode.WalletReadFailed`; preserve other non-code failure messages in details.
- [x] Search the changed producer paths for remaining string error identifiers and confirm their output signatures are consistently typed.

### Task 3: Convert scene-flow result and failure boundaries

**Files:**
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorSceneFlowResult.cs`
- Modify: `Client/Assets/Game/Scripts/System/Survivor/SurvivorSceneFlowSystem.cs`
- Modify: `Client/Assets/Game/Scripts/Controller/Player/PlayerCtrl.cs`

**Interfaces:**
- `SurvivorSceneFlowResult` exposes `bool Success`, `SurvivorErrorCode ErrorCode`, and `string ErrorDetail`.
- `SurvivorSceneFlowResult.Fail(SurvivorErrorCode errorCode, string errorDetail = null)` is the only failure factory; no `Fail(string)` overload remains.
- `SurvivorSceneFlowResult.Ok()` carries `SurvivorErrorCode.None`; `Fail` rejects `None`.
- `SurvivorSystem.TryPrepare`, `TryStart`, and economy selection from Task 2 provide typed results; map/exception detail remains separate.

- [x] Replace all scene-flow `Fail(string)` calls with a named enum and optional detail, including busy, active-run, cancellation, map load, preparation, save, and unexpected exceptions.
- [x] Convert `character.appearance_failed` to `SurvivorErrorException(SurvivorErrorCode.CharacterAppearanceFailed)` and classify it by exception type in scene flow.
- [x] Update restart, return-to-menu, battle-failure, and all `SurvivorSceneFlowResult` consumers to use `ErrorCode`/`ErrorDetail` without changing cleanup or retry sequencing.
- [x] Search all `SurvivorSceneFlowResult.Fail` calls and verify none passes a string error code or diagnostic as the category.

### Task 4: Centralize player-facing text mapping

**Files:**
- Create: `Client/Assets/Game/Scripts/Controller/Base/SurvivorErrorText.cs` and Unity `.meta`.
- Modify: `Client/Assets/Game/Scripts/Controller/UICtrl/Home/StartUICtrl.cs`
- Modify: `Client/Assets/Game/Scripts/Controller/UICtrl/Home/MainMenuShopUICtrl.cs`
- Modify: `Client/Assets/Game/Scripts/Controller/UICtrl/Home/PauseUICtrl.cs`
- Modify: `Client/Assets/Game/Scripts/Controller/UICtrl/Survivor/SurvivorEntryUICtrl.cs`
- Modify: `Client/Assets/Game/Scripts/Controller/UICtrl/Survivor/SurvivorResultUICtrl.cs`

**Interfaces:**
- `SurvivorErrorText.Format(SurvivorErrorCode errorCode, string errorDetail = null) -> string`.
- `None` maps to an empty string. Known wallet/character codes use `Texts.CharacterInsufficient`, `Texts.CharacterReadFailed`, `Texts.CharacterNotOwned`, or `Texts.CharacterError`; scene errors preserve detail or use `Texts.SurvivorErrorOpen` when detail is empty.

- [x] Implement the single enum-to-text mapping with no raw error-code strings or dynamically assembled localization keys.
- [x] Replace duplicate formatter methods and direct result error display in the listed controllers with the shared formatter.
- [x] Search those controllers to confirm `wallet.*`/`character.*` string comparisons and `Loc.T("ui.character." + ...)` are gone.

### Task 5: Align existing callers and assertions, then complete static review

**Files:**
- Modify: `Client/Assets/Tests/EditMode/CharacterEntryFailureTests.cs`
- Modify: `Client/Assets/Tests/EditMode/CharacterUiTests.cs`
- Modify: `Client/Assets/Tests/EditMode/MainMenuShopInteractionTests.cs`
- Modify: `Client/Assets/Tests/EditMode/SurvivorCharacterTests.cs`
- Modify: `Client/Assets/Tests/EditMode/SurvivorGoldEntryInteractionTests.cs`
- Modify: `Client/Assets/Tests/EditMode/SurvivorGoldStoreTests.cs`
- Modify: `Client/Assets/Tests/EditMode/SurvivorRuntimeTests.cs`
- Modify: `Client/Assets/Tests/EditMode/SurvivorEntryTests.cs` (the result contract also removes its former `Error` property).
- Modify: `Docs/Plans/执行总清单.md`

- [x] Update existing test-source method calls for typed outputs, error assertions, and formatter reflection to the new enum contract; add no new test cases.
- [x] Run a targeted source search for string identifiers matching `wallet.*`, `character.*`, string-taking `SurvivorSceneFlowResult.Fail`, duplicate formatters, and dynamic `ui.character` key assembly.
- [x] Run `git diff --check` on task-touched files and review the diff against the spec; preserve unrelated workspace changes.
- [x] If Unity is open, first query the connected project path and Console via Unity MCP, then refresh scripts and inspect only for new compile errors; do not enter Play Mode or run tests/builds.
- [x] Update the execution checklist with final changed files and verification status.

## Execution handoff

Tasks depend on the shared enum and result signatures, so implementation should stay in one coordinated pass. Recommended execution method: **Native** in the current session; this keeps the interface changes and the pre-existing shared-workspace edits visible together. Do not stage or commit unrelated worktree changes.

## Implementation result

- Tasks 1–5 are complete. Existing test sources were updated for the typed signatures; no new test cases were added and no tests were run, as required by the plan.
- Static source searches found no production string error identifiers, duplicate error formatters, string-taking `SurvivorSceneFlowResult.Fail`, or dynamic `ui.character` key assembly. `git diff --check` passed on task-touched files.
- Unity MCP confirmed `E:/GitHub/FirepowerLoop/Client/Assets`, Boot scene clean, and Editor not playing. A follow-up Console query on 2026-12-13 returned zero Error records; the earlier unrelated `SurvivorSupportWeaponPresentationController.cs` errors are no longer present. No tests, builds, or packaging were run.
