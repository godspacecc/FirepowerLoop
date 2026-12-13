# Survivor 战斗表现控制器拆分实施计划

> **For agentic workers:** 使用 `superpowers:executing-plans` 按任务执行。步骤使用复选框跟踪。

**目标：** 把 Survivor 战斗表现从一个大 `partial` 类型拆成 QFramework Controller/Utility 层内的独立表现模块，并保留现有游戏行为。

**架构：** `SurvivorCombatViewController` 只编排本局表现生命周期；场地、玩家、敌人适配、弹丸/武器特效、投掷物、支援武器和拾取各有一个窄端口及独立控制器。实例池继续归现有 `EnemyCtrl`、`ProjectileCtrl` 和 `LootCtrl`，其他模块经稳定端口转接。

**技术栈：** Unity 2022.3、C#、QFramework `IUtility`、现有 Player/Enemy/Projectile/Loot Controller、YooAsset。

**规格：** [Survivor 战斗表现控制器拆分设计](../specs/2026-12-11-survivor-combat-view-controller-design.md)

## 全局约束

- `SurvivorSystem` 仍是唯一注册幸存者战斗 `LifeCycle.Update` 的 System；表现模块只由它经 facade 显式推进。
- 保持战斗规则、坐标语义、视觉结果、Begin/End/Stop/暂停/重开行为、玩家/HUD/音效反馈和现有资源地址。
- 新 C# 文件放在现有 `Client/Assets/Game/Scripts/Controller/Survivor/`；按 Unity 工程规范使用该既有职责目录，让 Unity 生成 `.meta`。
- 不新增、替换或移动场景、Prefab、美术、配置或动态资源地址；如实现发现必须改资源路径/收集，暂停该部分并更新设计。
- 只改现有 EditMode 夹具以适配新端口/字段所有者；不新增测试用例、不运行测试、不做 Player Build。
- Unity MCP 操作前确认连接 `E:\GitHub\FirepowerLoop\Client`、场景干净和 Console 基线；只执行脚本刷新/编译观察与只读资源收集查询。
- 动态加载代码迁移遵守 `resource-load-check`：核实真实请求地址、YooAsset 源收集项、标签和现有下载/预加载入口；源收集与运行/发布包结论分开。
- 不创建 worktree；本次按项目授权在当前 `main` 工作区完成，改动通过后用中文提交并推送 `origin/main`。

## 文件结构

新增端口契约 `Controller/Survivor/SurvivorCombatViewPorts.cs`；新增 Controller 层模块：

- `SurvivorArenaPresentationController.cs`
- `SurvivorPlayerPresentationController.cs`
- `SurvivorEnemyPresentationController.cs`
- `SurvivorProjectileEffectsPresentationController.cs`
- `SurvivorThrowablePresentationController.cs`
- `SurvivorSupportWeaponPresentationController.cs`
- `SurvivorPickupFeedbackPresentationController.cs`

上述控制器只持有自己领域的表现状态。`SurvivorCombatViewController.cs` 保留 facade；现有小型特效类迁入其唯一所有者或保持为该模块内部对象。新脚本 `.meta` 由 Unity 生成；删除已迁空的旧 partial 时一并删除对应脚本 `.meta`，不触碰被引用的 Prefab、场景和美术资源。

模块由 `Game` 分别创建并注册为 Utility，facade 只持有各表现控制器引用并协调统一生命周期。arena 接收地图根和场地边界，player 接收动态根/地图根与 `ICharacterMotorPort`，enemy 接收地图根、`ICharacterMotorPort`、`IEnemyPresentationPort` 和 `IProjectilePresentationPort`，projectile effects 接收动态根/地图根、Projectile port 与 player port，throwable 与 support 接收动态根并自行加载所属模板，pickup 接收地图根、`ICharacterMotorPort` 与 `ILootPresentationPort`。每个模块有 `End()` 清理入口；需按帧采样的模块由 facade 显式调用 `Tick(float deltaTime)`。不新增通用 context。

异步资源句柄由发起请求的控制器独立持有并释放。Arena、Player、Projectile Effects、Support Weapon 与 Throwable 各自请求 `ArcadeObstacleVisualSet`，保留各自句柄和代次，不跨控制器共享句柄。各模块只校验自己的模板子集并独立报告 readiness/error；单个模板缺失不能用一个全局 bool 关闭所有能力。

### 端口方法归属

- `ISurvivorArenaPresentationPort`：`TryGetSurvivorViewBounds`、`IsArenaTargetVisible`、`IsArenaSpawnHidden`、`BeginSurvivorDayNight`、`SetSurvivorTime`、`SetSurvivorVisibility`、`IsSurvivorPointVisible`、`TickSurvivorBuildingVisibility`、`SetSurvivorEnvironment`、`SetRoundLayout`、`IsRoundLayoutReady`、`RoundLayoutLoadError`、`TryScreenToArena`、`BeginRoundTransition`、`IsRoundTransitionCovered`、`EndRoundTransition`。
- `ISurvivorPlayerPresentationPort`：`TryGetPlayerPosition`、`SetPlayer`、`SetPlayerCombatState`、`SetPlayerDash`、`SetPlayerWeapon`、`SetPlayerFireSequence`、`SetPlayerHealth`、`PlaySurvivorPlayerHit`、`SetPlayerReload`、`SetPlayerAmmo`、`StopPlayerFireAudio`。
- `ISurvivorEnemyPresentationPort`：尸潮预热/唤醒/休眠、`SetEnemy`/`RemoveEnemy`、`SetEnemyMelee`、`SetEnemyScale`、`SetEnemyElementState`、`SetEnemyGroundEntry`、敌方弹丸/爆炸的同步与移除、`PlaySurvivorEnemyHit`、`SetSurvivorEnemyShield`、`SetSurvivorEnemyEnchantment`、`PlaySurvivorEnchantPulse`、`SetSurvivorEnemySpecial`。
- `ISurvivorProjectilePresentationPort`：玩家/支援武器弹丸的投影和移除、无人机弹丸、权威爆炸快照，以及投射物实际引爆后的表现反馈。
- `ISurvivorThrowablePresentationPort`：`IsSurvivorMolotovReady`、新增 `IsSurvivorSlimeBottleReady`、`SurvivorMolotovLoadError`、`SurvivorSlimeBottleLoadError`、燃烧瓶/火区/粘液瓶/粘液区同步与移除。Molotov 与 Slime 的就绪值分别归属控制器自身。
- `ISurvivorSupportWeaponPresentationPort`：`SetMissileStrike`、`SetDrone`、`SetDroneUnit`、`SetDroneFlame`、`SetPowerup`、`SetSupport`、`PlayShieldBlock`、`BeginEffectSync`、`EndEffectSync`。
- `ISurvivorPickupFeedbackPresentationPort`：`SetDrop`、`SetExperienceDrop`、`RemoveDrop`、`PlaySurvivorGoldPickup`。
- 旧宝藏房/出口/牛群/旧关卡内容（如 `SetTreasureRoom`、`SetExits`、`SetHerds`、`SetCreatureState`、`SetFinalDragonState`、`SetNextStageEnemyState`、旧 `PlayTreasurePickup`）不进入新窄端口；按 Task 8 的引用审计结果移除或保留并说明原因。

## Review Focus

1. **异步加载与 End/重开竞态**：保留 `ArcadeEarlyStageLoadingTests.SurvivorLateCallbackAndFailedRetryKeepOwnershipAndClearOverrideOnEnd`、`LateCallbacksCannotRestoreReleasedMap` 与 `SurvivorMolotovPresentationTests.MolotovPresentationIsBoundedReusableAndManuallySampled` 的既有断言并改指新所有者；不重复释放句柄。
2. **必需与可选模板失败**：保留 `ArcadeEarlyStageLoadingTests.SurvivorWaitsForOwnFarmAndReleasesSingleEnvironmentHandle`、`SurvivorMolotovPresentationTests.SlimeTemplateIsCollectedBoundedAndReleased` 的断言；场地/投掷物必需资源仍阻止开始，可选模块失败不污染其他就绪状态。不新增/运行测试。
3. **地图局部/世界坐标转换**：保留 `SurvivorGroundDropTests.RealDropStaysOnGroundAcrossRotationAndRepeatedProjection`、`SurvivorGroundEntryTests.CrawlPreventsMeleeUntilStandingAndProjectsAuthorityAge` 与 `SurvivorSpecialFacingTests.LateralChaseProjectsCurrentTarget` 的断言位置。
4. **生命周期释放**：保留 `SurvivorDayNightTests.EndRestoresExistingLightAndDoesNotEnablePreviouslyDisabledLight`、`SurvivorGroundEntryTests.MapCleanupReleasesSoilAndDuplicateProjectionDoesNotReplay`、现有拾取/投掷物释放断言；Begin/End、Stop、地图替换后不残留对象、音效、HUD 提示或句柄。
5. **跨系统表现端口**：保留 `SurvivorRuntimeTests.VisibilityWakeFailureKeepsAuthorityAndStopsPlay`、`SurvivorRuntimeTests.ExperiencePresentationSendsNoNameOrQuantityLabel`、`SurvivorSpecialEnemyTests.ExploderWarnsThenSelfDestructsWithoutRewards` 与 `SurvivorEnchantTests.EnchantedShieldRefillsWithoutRestoringBrokenNativeShield` 的断言；只更新现有 fixture 的 Utility 注册和 Configure 参数。

---

### Task 1：拆出窄表现端口并更新依赖注入

**文件：**
- Create: `Client/Assets/Game/Scripts/Controller/Survivor/SurvivorCombatViewPorts.cs` 与 Unity 生成的 `.meta`
- Modify: `Controller/Survivor/SurvivorCombatViewController.cs`, `Game.cs`
- Modify: `System/Survivor/SurvivorSystem.cs`, `SurvivorSceneFlowSystem.cs`, `SurvivorPlayerSystem.cs`, `SurvivorEnemySystem.cs`, `SurvivorEnemyAbilitySystem.cs`, `SurvivorWeaponSystem.cs`, `SurvivorWeaponModifierSystem.cs`, `SurvivorThrowableSystem.cs`, `SurvivorDroneSystem.cs`, `SurvivorSupportWeaponSystem.cs`, `SurvivorPickupSystem.cs`
- Modify: `Tests/EditMode` 中实现/注册 `ISurvivorCombatViewPort` 的既有 fixture 与 `SurvivorTestRuntimeAccess.cs`；仅调整依赖注入，不新增断言

**接口：**
- 保留 `ISurvivorCombatViewPort : IUtility` 作为 `IsActive`、`Begin(...)`、`End()` 和显式反馈推进入口。
- 新增 `ISurvivorArenaPresentationPort`、`ISurvivorPlayerPresentationPort`、`ISurvivorEnemyPresentationPort`、`ISurvivorProjectilePresentationPort`、`ISurvivorThrowablePresentationPort`、`ISurvivorSupportWeaponPresentationPort`、`ISurvivorPickupFeedbackPresentationPort`。方法签名从现有接口按设计表逐项原样搬迁；如需坐标类型变更，保留 `Vector2` 地图局部值并由适配器转换。
- `SurvivorSystem` 只取生命周期、场地和玩家端口；`SurvivorSceneFlowSystem` 取生命周期/场地/投掷物就绪端口；其他 System 仅取其实际调用的表现接口。

- [x] 移出当前大接口并按消费职责声明窄接口；各表现控制器直接实现自己的端口，行为保持原样。
- [x] 在 `Game.RegisterControllerPorts` 将现有实现按各窄接口注册；运行 System 的字段和 Configure 参数改成实际使用的窄端口。
- [x] 更新现有 fixture 的注册键、参数类型和共享测试入口，使它们只注册被测 System 使用的接口；不新增测试方法、不运行测试。
- [x] 刷新 Unity 并确认编译没有新增错误；运行 `git diff --check`。

### Task 2：迁移场地与环境表现

**文件：**
- Create: `SurvivorArenaPresentationController.cs` 与 `.meta`
- Modify: `SurvivorCombatViewController.cs`, `Game.cs`, `SurvivorSystem.cs`, `SurvivorSceneFlowSystem.cs`, `SurvivorEnemySystem.cs`, `SurvivorDroneSystem.cs`, `SurvivorSupportWeaponSystem.cs`, `SurvivorThrowableSystem.cs`
- Migrate from: `SurvivorCombatViewController.BaseArena.cs`, `.EarlyStages.cs`, `.DayNight.cs`, `.ElectricTower.cs`, `.Exit.cs` 及 `RoundContent.cs` 中现役布局方法
- Keep in facade during migration: `Content.cs` 中仍未拆出的旧内容模板句柄/代次；Arena 自己持有障碍外观请求及句柄，模块间不共享句柄
- Update existing fixtures: `ArcadeEarlyStageLoadingTests.cs`, `SurvivorDayNightTests.cs`, `SurvivorBarnRoofTests.cs`, `SurvivorFarmLayoutTests.cs`, `ArcadeObstacleVisualTests.cs`

**接口：** `SurvivorArenaPresentationController : ISurvivorArenaPresentationPort`；`Begin(int arenaNumber, float halfWidth, float halfHeight, IReadOnlyList<ArcadeObstacleDefinition> obstacles, Transform mapRoot, Transform baseArenaRoot)` / `End()`；场地和日夜 API 继续采用原接口签名。

- [x] 将当前 Survivor 用到的 round layout、采用环境、日夜、摄像机可见范围、地面边界和过场实现迁入 Arena Controller；保留碰撞布局和异步代次检查。
- [x] 让 facade 把场地生命周期转交给 Arena Controller，`Game` 将场地窄 Utility 注册到 Arena Controller；保持 `SurvivorSystem` 唯一推进昼夜和建筑可见度。
- [x] 逐项核对 `SetHazards`、`SetExits`、`SetRoundContent` 等静态无生产调用入口；不把旧街机行为迁入当前 Arena Controller，待 Task 8 清理。
- [x] 将现有夹具的私有字段/方法反射改指向 Arena Controller；保持断言不变，不运行测试；刷新 Unity 并检查 Console 编译增量。

Task 2 implementation note: current Survivor round layout/environment loading is owned by `SurvivorArenaPresentationController`, including its resource handle, generation checks, readiness/error state, and building visibility preparation. Static production and fixture searches found no current callers for the old round-content methods; those methods and their partial were removed in Task 8 while their referenced assets were preserved.

### Task 3：迁移玩家表现

**文件：**
- Create: `SurvivorPlayerPresentationController.cs` 与 `.meta`
- Modify: `SurvivorCombatViewController.cs`, `Game.cs`, `SurvivorSystem.cs`, `SurvivorPlayerSystem.cs`, `SurvivorWeaponSystem.cs`
- Migrate from: `SurvivorCombatViewController.Dash.cs`, `.FlamethrowerAudio.cs` 和主文件中的玩家/HUD/受击反馈方法
- Update existing fixtures: `SurvivorRuntimeTests.cs`, `PlayerGroundContactTests.cs`, `SurvivorDayNightTests.cs`

**接口：** `SurvivorPlayerPresentationController : ISurvivorPlayerPresentationPort`；`Begin(Transform combatRoot, Transform mapRoot, ICharacterMotorPort playerMotor)` / `End()`；玩家对象仍通过 `ICharacterMotorPort` 控制；玩家血量、生命权威仍由 `SurvivorPlayerSystem` 提供快照。

- [x] 迁移玩家位置/朝向投影、受击与存活反馈、冲刺、武器动作/开火反馈、换弹/弹药 HUD 与停止持枪音频。
- [x] 保持首次生命基线、不补播历史伤害、可见性和受击门语义；特效音频状态只由本控制器持有。
- [x] 将玩家表现端口直接注册到 `SurvivorPlayerPresentationController`；由生命周期组合入口在 `SurvivorSystem` 的唯一表现帧中分发各模块反馈，不新增帧更新；更新现有 Player fixture 的反射目标，不新增/运行测试。Unity 刷新与编译检查无新增 C# 错误。

Task 3 implementation note: `Game` registers `SurvivorPlayerPresentationController` directly for the player port. The facade does not forward player business methods; its only per-frame work is explicit tick coordination for modules that sample feedback.

### Task 4：建立敌人表现适配器

**文件：**
- Create: `SurvivorEnemyPresentationController.cs` 与 `.meta`
- Modify: `SurvivorCombatViewController.cs`, `Game.cs`, `SurvivorEnemySystem.cs`, `SurvivorEnemyAbilitySystem.cs`
- Migrate from: 主文件敌人端口转接以及仍由 Survivor 使用的 `.SpecialZombies.cs` 方法
- Update existing fixtures: `SurvivorGroundEntryTests.cs`, `SurvivorEnchantTests.cs`, `SurvivorSpecialFacingTests.cs`, `SurvivorSpecialEnemyTests.cs`, `SurvivorEnemyCombatTests.cs`, `SurvivorElementVisualTests.cs`

**接口：** `SurvivorEnemyPresentationController : ISurvivorEnemyPresentationPort`；`Begin(Transform mapRoot, ICharacterMotorPort playerMotor, IEnemyPresentationPort enemyPresentation, IProjectilePresentationPort projectilePresentation)` / `End()`；提供敌人唤醒/休眠/预热、血量与朝向投影、受击、附魔/护盾、元素状态、爬出、敌方弹丸和特殊动作投影。敌人实例池和死亡回收仍由 `EnemyCtrl` 唯一拥有，敌方弹丸实例由 `ProjectileCtrl` 持有。

- [x] 把 Survivor 地图 `Vector2` 到 `EnemyCtrl` 世界坐标的转换和 Survivor 专属端口调用迁入适配器；保持稳定敌人 ID 和已有回收路径。
- [x] 更新 Enemy/EnemyAbility System 只依赖敌人表现窄端口和所需场地端口，不直接持有总 facade。
- [x] 对 `Creatures`、`AdoptedCreatures`、`FinalDragon`、`NextStages`、`Herd*` 等旧类别做 production/test/Editor 搜索；当前 Survivor 有调用的保留在适配器，旧玩法专属且无人依赖的放 Task 8 删除。
- [x] 更新直接检查控制器所有权的元素视觉 fixture；其他列出的 fixture 使用窄端口替身而不反射 facade。未增加/运行测试；Unity 刷新与编译检查无新增 C# 错误。

Task 4 implementation note: `Game` registers `SurvivorEnemyPresentationController` directly for the enemy port. The enemy ability System depends only on that port, including hostile projectile projection; the adapter uses `EnemyCtrl` for enemy instances and the shared `ProjectileCtrl` port for enemy-only projectile/blast instances. Legacy facade enemy entry points and obsolete overloads were removed after the reference audit.

### Task 5：迁移 Survivor 投射物与武器特效

**文件：**
- Create: `SurvivorProjectileEffectsPresentationController.cs` 与 `.meta`
- Modify: `SurvivorCombatViewController.cs`, `Game.cs`, `SurvivorWeaponSystem.cs`, `SurvivorWeaponModifierSystem.cs`, `SurvivorEnemyAbilitySystem.cs`, `SurvivorSupportWeaponSystem.cs`, `SurvivorDroneSystem.cs`
- Migrate from: `SurvivorCombatViewController.Bombs.cs`, `.CarrierBarrels.cs`, `.Drone.cs` 中弹丸转接段、`.Evolution.cs`, `.Explosions.cs`, `.Gunfire.cs`, `.PurpleRay.cs` 及相关主文件状态
- Reuse: `IProjectilePresentationPort` / `ProjectileCtrl`; removed unused Survivor-only bomb and Vortex runtime helpers while preserving their assets.
- Update existing fixtures: `SurvivorRuntimeTests.cs`, `BarrelExplosionEffectsTests.cs`, `ArcadePurpleRayVisualTests.cs`, `SurvivorDroneFlameVisualTests.cs`

**接口：** `SurvivorProjectileEffectsPresentationController : ISurvivorProjectilePresentationPort`；`Begin(Transform combatRoot, Transform mapRoot, IProjectilePresentationPort projectilePresentation, ISurvivorPlayerPresentationPort playerPresentation)` / `End()`；内部转交 `IProjectilePresentationPort`，持有枪口起步混合与实际引爆反馈，不持有伤害/碰撞。

- [x] 迁移普通弹丸的地图坐标/方向转换与枪口起步混合，权威敌弹/玩家弹实例仍由 `ProjectileCtrl` 管理。
- [x] 保留 Survivor 当前使用的权威爆炸与引爆反馈；静态生产调用搜索确认进化弹丸、Vortex Barrel、炸弹爆炸和枪弹表面火花接口无调用，移除运行时入口和失效夹具，保留其 Prefab/美术资源。
- [x] 清理旧 Drone partial 中属于 ProjectileCtrl 的 blast/projectile 转接；无人机资源与外观由支援武器模块持有。
- [x] 更新现有弹丸/爆炸 fixture 到新控制器；刷新 Unity、查编译增量并运行 `git diff --check`，不运行测试。

Task 5 implementation note: Survivor enemy abilities now use only the enemy presentation port, which also projects hostile projectile IDs through the existing `ProjectileCtrl` owner. The projectile effects controller exposes only APIs with current Survivor production callers.

### Task 6：迁移支援武器表现

**文件：**
- Create: `SurvivorSupportWeaponPresentationController.cs` 与 `.meta`
- Modify: `SurvivorCombatViewController.cs`, `Game.cs`, `SurvivorDroneSystem.cs`, `SurvivorSupportWeaponSystem.cs`, `SurvivorWeaponSystem.cs`
- Migrate from: `SurvivorCombatViewController.Drone.cs` 的无人机本体/喷火段、`.Missile.cs`、主文件 `EffectVisualEntry` 及 `SetPowerup`/`SetSupport` 同步逻辑
- Update existing fixtures: `ArcadeDronePresentationTests.cs`, `SurvivorDroneFlameVisualTests.cs`, `SurvivorRuntimeTests.cs`

**接口：** `SurvivorSupportWeaponPresentationController : ISurvivorSupportWeaponPresentationPort`；`Begin(Transform combatRoot)` / `End()`；System 只给出无人机、导弹、支援装备的权威位置/阶段/强度快照；表现模块管理这些视觉资源的实例与句柄。

- [x] 迁移无人机与喷火喷嘴、无人机强化阶段、导弹预警/落下、通用强化挂件及支援外观；保持现有资源地址、Revision 回收语义和权威状态不变。
- [x] 让 `SurvivorDroneSystem` 和 `SurvivorSupportWeaponSystem` 只持有支援武器端口；导弹引爆反馈走投射物特效端口。
- [x] 更新现有夹具对 `EffectVisualEntry` 反射的目标到新控制器；不新增/运行测试；刷新 Unity 并检查编译增量。

### Task 7：迁移投掷物并拆分资源就绪状态

**文件：**
- Create: `SurvivorThrowablePresentationController.cs` 与 `.meta`
- Modify: `SurvivorCombatViewController.cs`, `Game.cs`, `SurvivorSceneFlowSystem.cs`, `SurvivorSystem.cs`, `SurvivorThrowableSystem.cs`
- Migrate from: `SurvivorCombatViewController.Molotov.cs`, `.SlimeBottle.cs` 以及 `Content.cs` 中模板绑定/回收相关逻辑
- Update existing fixtures: `SurvivorMolotovPresentationTests.cs`, `SurvivorRuntimeTests.cs`, `ArcadeEarlyStageLoadingTests.cs`

**接口：** `SurvivorThrowablePresentationController : ISurvivorThrowablePresentationPort`；`Begin(Transform combatRoot)` / `End()`；公开 Molotov/Slime readiness 与错误，各自加载并验证模板；实际玩法时钟仍在 `SurvivorThrowableSystem`。

- [x] 迁移燃烧瓶/粘液瓶对象池与区域表现，独立维护两种模板的就绪和错误状态；场地/投掷物必须模板仍遵守现有开局等待要求。
- [x] 从共享 `contentLoadFailed` 移除功能级失败耦合；每个必需模块独立报告错误，可选支援视觉失败不污染其他模块就绪状态。
- [x] 用 `resource-load-check` 核对本次实际请求地址、真实 `BeginCollect("DefaultPackage", true, false)` 地址/路径/标签及既有按需加载/预加载链路；不运行测试或构建。源收集结果和未验证运行包边界写入 `Backup/Artifacts/SurvivorCombatViewController-20261212-Native/`。
- [x] 更新现有加载 fixture 的资源所有权反射目标；刷新 Unity 并检查 Console 编译增量。

### Task 8：迁移 Survivor 拾取投影并清理旧街机入口

**文件：**
- Create: `SurvivorPickupFeedbackPresentationController.cs` 与 `.meta`
- Modify: `SurvivorCombatViewController.cs`, `Game.cs`, `SurvivorPickupSystem.cs`, 受影响的 EditMode fixture
- Migrate from: `SurvivorCombatViewController.Pickup.cs`, `.TreasureFeedback.cs` 及 Survivor 使用的金币/经验掉落代理方法
- Reuse: `ILootPresentationPort` / `LootCtrl`

**接口：** `SurvivorPickupFeedbackPresentationController : ISurvivorPickupFeedbackPresentationPort`；`Begin(Transform mapRoot, ICharacterMotorPort playerMotor, ILootPresentationPort lootPresentation)` / `End()`；将地图本地掉落坐标转成世界坐标交给 LootCtrl；显示金币保存成功后的 Survivor 专属反馈，不裁决拾取。

- [x] 将地面经验/金币实例与状态投影委托给 `LootCtrl`，并迁移金币成功提示、音效和清理生命周期。
- [x] 按实现前检查清单复核静态无生产调用旧接口、partial、测试/Editor 工具引用和资源动态引用；移除已退役表现入口及失效夹具，不恢复/迁移旧玩法，保留 Prefab/美术资源。
- [x] 更新现有 Survivor fixture 的端口/反射所有者；移除不再服务于当前 Survivor 的旧轮级/旧特效 fixture；不增加或运行测试；刷新 Unity 并检查编译增量。

### Task 9：收敛 facade 与最终静态验收

**文件：**
- Modify: `Controller/Survivor/SurvivorCombatViewController.cs`, `Game.cs`, `Docs/Plans/执行总清单.md`
- Delete after migration: 所有 `SurvivorCombatViewController.*.cs` 旧 partial 文件及其 `.meta`
- Review: `Client/Assets/Game/Scripts/Controller/Survivor/`, `System/Survivor/`, `Tests/EditMode/`

- [x] 将 `SurvivorCombatViewController` 收敛为非-partial 生命周期组合入口：Begin 依赖序启动，End/Dispose 逆序清理；不持有各模块的对象池、音效时钟、武器特效或掉落状态。
- [x] 确认 `Game` 中每个窄 Utility 指向唯一负责模块；所有表现模块都不注册 `LifeCycle.Update`。
- [x] 更新现有 fixture 对新端口的注册键；静态搜索确认没有旧 partial 声明、未迁移入口或不再使用的成员别名。
- [x] 用 Unity MCP 核对项目/场景/Console，刷新 C# 脚本并确认没有相对基线新增编译错误；不运行 EditMode/PlayMode 测试、Player Build 或资源打包。
- [x] 运行 `git diff --check`；检查新增 `.meta` GUID、被删脚本 GUID 的引用、Begin/End 配对、资源句柄唯一释放；更新执行总清单。
- [x] 中文提交本次相关实现，提交为 `a7611437`。
- [ ] 推送 `origin/main`；三次尝试均遇到 GitHub HTTPS 连接错误，远端提交状态未确认，网络恢复后继续。

## 执行方式建议

推荐 **Native（当前会话顺序执行，最后做一次独立整体审阅）**。七个 Controller 的接口、地图坐标适配、资源句柄归属和 Begin/End 次序互相依赖，由同一实现者顺序维护更容易保持端口一致。若选择 Subagent-driven，则先完成并审阅 Task 1 的端口契约，再按模块任务委派，最后由主实现者完成集成和整体审阅。

## 当前执行记录

- 用户于 2026-12-11 询问“可以直接开始改吗？”，随后回复“Native”，确认按当前会话顺序实施计划。
- 设计规格与实施计划已在 `e813dff0`、`04f6c63e` 提交并随现有远端基线保留。
- Task 1–9 实现与静态审计完成：facade 仅协调生命周期，七个模块分别持有职责和表现状态；旧未使用表现入口已按引用审计移除，Prefab/美术资源保留。
- Unity `AssetDatabase.Refresh(ForceUpdate)` 完成，编辑器未运行/暂停/编译中，Boot 场景干净，刷新后 Console Error 为 0。YooAsset 源收集地址、路径、标签及启动下载标签链路记录在 [本地资源核验报告](../../../Backup/Artifacts/SurvivorCombatViewController-20261212-Native/README.md)。
- 独立整体审阅未发现阻断问题：Controller/QFramework 层级、敌方弹丸所有权、Begin/End 顺序和资源句柄释放均符合本方案。
- 未新增或运行测试，未运行 Player Build 或资源打包；源收集结果不代表运行/发布包已验证。本地提交 `a7611437` 已创建；三次推送均遇到 GitHub HTTPS 连接错误，远端状态尚未确认。
