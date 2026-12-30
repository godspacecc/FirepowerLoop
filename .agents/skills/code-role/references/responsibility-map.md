# FirepowerLoop Responsibility Map

Use this map to locate likely owners, then verify each path and contract in the current checkout. It is not a substitute for reading implementation and callers.

## Current Project References

- Start with `README.md` and `Docs/README.md` for current mainline scope and the index of current documentation.
- When continuing work, use existing confirmation records and consult the session document if one exists.
- Dated design and validation records are historical unless their status says they remain active. Do not assume old AnotherDay or deferred-mode paths exist in FirepowerLoop's current mainline.

## Framework Composition

- Registration and construction: `Client/Assets/Game/Scripts/Game.cs`.
- QFramework interfaces and lifecycle types: `Client/Assets/Game/Scripts/Framework/QFramework.cs`.
- Shared lifecycle integration: inspect `LifeCycle.Register`, `LifeCycle.Unregister`, `OnInit`, and `OnDeinit` in the nearest current System or Controller.
- View ownership: `Client/Assets/Game/Scripts/Controller/Base/` (`BaseViewCtrl`, `BaseEntityViewCtrl`, `IViewCtrl`, `ViewCtrlRegistry`).
- Runtime UI: `Client/Assets/Game/Scripts/Controller/Base/` and `Controller/UICtrl`, `Controller/UI`, `System/UI`, `Utility/UI`.

## Current Domain Starting Points

| Domain | Current starting points |
| --- | --- |
| Survivor gameplay and rules | `Client/Assets/Game/Scripts/System/Survivor/`, `Utility/Arcade/`, and relevant `Controller/` owners |
| Map lifecycle and scene ownership | `Client/Assets/Game/Scripts/System/Map/MapSceneSystem.cs`, map models, and current map Controllers |
| Combat, enemies, loot, and projectiles | Relevant current `System/`, `Model/`, `Controller/`, and `Utility/Arcade/` files; follow callers and registration |
| Red points | `System/UI/RedPointSystem.cs`, `System/UI/RedPointMod.cs`, concrete modules, `Utility/RedPoint/`, and `Controller/UI/` consumers |
| Configuration | Source under `Config/`; generated client/server outputs and runtime provider under `Client/Assets/Game/Scripts/Utility/Config/` |
| Online services | `Client/Assets/Game/Scripts/Utility/Network/` and the current `Server/GameServer/` owners |

## Cross-Cutting Authorities

- Unit and map identity: inspect current `Model/Unit/` and `System/Unit/` sources.
- Application state: `Model/Application/` and `System/Application/`.
- Runtime configuration boundary: `Utility/Config/IRuntimeConfigProvider.cs`, `RuntimeConfigDefinitions.cs`, and `LubanRuntimeConfigProvider.cs`.
- Generated configuration is output, not source. Use `Config/README.md` and `Config/gen.bat` to verify source and generation paths.
- Resource ownership: `Utility/Res/` plus the nearest Controller that stores the resource handle.
- Save ownership: search `ISaveSectionProvider`, then follow the owning domain System and `SaveSystem`.

## Navigation Rules

1. Start from the request or event and trace to the authoritative write.
2. Read consumers before changing an event or public snapshot.
3. For async creation, inspect request start, callback, cancellation, candidate creation, commit, rollback, unload, and late-callback release together.
4. Before adding a class, check whether an existing owner can take the responsibility without crossing its boundary.
5. If a path or contract is missing from this checkout, mark it `待确认`; do not infer it from a historical plan.
