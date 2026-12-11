# Survivor 玩家与恢复领域拆分实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: 使用 superpowers:executing-plans 按任务执行。步骤使用复选框跟踪。

**Goal:** 为 Survivor 玩家行为和回血机制建立独立的 QFramework System/Model，并让 SurvivorSystem 只协调本局与唯一战斗帧顺序。

**Architecture:** SurvivorPlayerSystem/Model 拥有玩家生命、位置、朝向、受伤与移动行为；SurvivorRecoverySystem/Model 拥有恢复状态与规则。现有状态、拾取、敌人、武器 System 通过窄 API 协作，所有帧阶段仍由 SurvivorSystem 显式调用。

**Tech Stack:** Unity C#，QFramework AbstractSystem/AbstractModel，现有 SurvivorConfiguration 与 ISurvivorCombatViewPort。

**Spec:** [Survivor 玩家与恢复领域拆分设计](../specs/2026-12-11-survivor-player-domain-design.md)

## Global Constraints

- SurvivorSystem 是唯一注册 LifeCycle.Update 的 Survivor System。
- 不改输入绑定、帧阶段、玩家数值、敌人/武器/状态行为、HUD 布局、场景、Prefab、动态资源和 Luban 配置。
- PlayerInputCtrl 继续由 SurvivorSystem 管理启停；玩家规则与权威战斗字段归 SurvivorPlayerSystem/Model。
- 现有 PlayerModel/PlayerCameraSystem 保持通用身份/相机用途，不复用为 Survivor 战斗模块。
- 新 C# 文件只放在既有 Model/Arcade 与 System/Survivor 目录，并配套 .meta；不得创建其他运行时状态容器。
- 迁移现有测试源码中对旧状态所有者的引用以保持接口一致；当前任务不新增或运行自动化测试，不运行 Player Build。
- 用户已要求直接开工，本计划在当前主工作区由本代理原地执行；不创建默认 worktree。

## Review Focus

1. 受伤路径：普通接触、特殊近战和敌方弹丸都经过同一无敌门；命中序号仍保持原规则。
2. 恢复条件：实际扣血打断 Safe；零伤害与无敌拦截不打断；Still 在输入移动或实际移动时重置。
3. 生命边界：回血不复活、满血清空小数余量；生命上限强化仍按旧规则增加当前生命。
4. 生命周期：开局、停止、死亡和 Deinit 清理两个新 Model；暂停不推进帧和恢复时间。
5. HUD 快照：从 SurvivorModel.Snapshot 迁移后，Active/Paused/Health/MaximumHealth/Kills/Score/时间/经验字段保持原含义。

---

### Task 1: 新增玩家 System/Model 并迁移玩家状态

**Files:**
- Create: Client/Assets/Game/Scripts/Model/Arcade/SurvivorPlayerModel.cs 与 .meta
- Create: Client/Assets/Game/Scripts/System/Survivor/SurvivorPlayerSystem.cs 与 .meta
- Modify: Client/Assets/Game/Scripts/Game.cs、Model/Arcade/SurvivorModel.cs、System/Survivor/SurvivorSystem.cs
- Modify: System/Survivor/SurvivorEnemySystem.cs、SurvivorEnemyAbilitySystem.cs、SurvivorWeaponSystem.cs、SurvivorDroneSystem.cs、SurvivorSupportWeaponSystem.cs、SurvivorThrowableSystem.cs、SurvivorWeaponModifierSystem.cs
- Modify: Controller/UICtrl/Survivor/SurvivorHudUICtrl.cs、Controller/UICtrl/Home/PauseUICtrl.cs、Controller/Player/PlayerCtrl.cs、Controller/Enemy/EnemyCtrl.cs 与 System/Survivor/SurvivorSceneFlowSystem.cs
- Modify: Tests/EditMode 下直接访问 SurvivorModel 玩家字段/快照或 SurvivorSystem 玩家私有字段的既有夹具

**Interfaces:**
- SurvivorPlayerModel 唯一保存 Health、MaximumHealth、Position、Facing、HurtClock，并提供仅所属 System 使用的重置/变更入口。
- SurvivorPlayerSystem 提供 Configure(config, catalog, layout, obstacles, view)、BeginRun(spawnPosition, maximumHealth)、Stop()、Advance(dt, moveInput, contactMoveMultiplier)、AdvanceHurtClock(dt)、TryApplyDamage(damage, source)、TryHeal(amount)、ApplyHealthUpgrade()、SetFacing(facing)、SyncPositionFromView()、PresentCombatState()。
- SurvivorPlayerSystem 暴露只读 Position、Facing、Health、MaximumHealth、CurrentAimRange、IsInvulnerable、MovedForRecovery、IsInsideVisibility(position)；其他 System 不直接读取或修改 SurvivorPlayerModel。
- SurvivorSystem 提供组合后的只读 Snapshot；不再提供 PlayerPosition、CurrentAimRange、IsInsidePlayerVisibility、TryDamageFromEnemy 玩家所有权门面。实体 ID 与本局状态 API 保留。

- [x] 注册 SurvivorPlayerModel/System；PlayerSystem 不注册自己的 LifeCycle.Update。
- [x] 将玩家移动、位置校正、朝向、HP、最大 HP、无敌时钟、实际受伤事件和玩家本体视图投影迁入 PlayerSystem。
- [x] 更新所有敌人/武器/无人机/投掷物/支援系统经 PlayerSystem 读玩家状态、提交玩家伤害；删除对 SurvivorModel 玩家字段的直接访问。
- [x] 更新升级选择的生命上限效果，让 PlayerSystem 保持旧的当前生命增量语义。
- [x] 将 UI、场景流和敌人/玩家 Controller 的 Snapshot 读取迁到 SurvivorSystem.Snapshot；只改数据来源，不改 Prefab 或布局。
- [x] 更新现有测试夹具对玩家字段、输入/位置私有成员和注册依赖的引用；不新增或运行测试。

### Task 2: 恢复机制独立化并清理 SurvivorSystem partial

**Files:**
- Create: Client/Assets/Game/Scripts/Model/Arcade/SurvivorRecoveryModel.cs 与 .meta
- Create: Client/Assets/Game/Scripts/System/Survivor/SurvivorRecoverySystem.cs 与 .meta
- Modify: Client/Assets/Game/Scripts/Game.cs、System/Survivor/SurvivorSystem.cs、System/Survivor/SurvivorEnemySystem.cs
- Modify: Tests/EditMode 中恢复、伤害、敌人接触/弹丸、HUD 快照及战斗系统注册夹具
- Delete: System/Survivor/SurvivorSystem.Elements.cs 及 .meta
- Delete: System/Survivor/SurvivorSystem.Gold.cs 及 .meta
- Delete: System/Survivor/SurvivorSystem.Recovery.cs 及 .meta

**Interfaces:**
- SurvivorRecoveryModel 保存恢复连续时间、分数余量和本帧受伤标记。
- SurvivorRecoverySystem 提供 Configure(config)、BeginRun()、BeginFrame()、Advance(dt, moving)、Stop()、TryGetRecoveryUpgradeDetails(id, out kind, out delay, out current, out next)。它通过 PlayerHurtEvent 标记受伤、通过 SurvivorUpgradeSystem 读取等级、通过 SurvivorPlayerSystem 查询生命并治疗。
- SurvivorSystem 保留公开 TryGetRecoveryUpgradeDetails 门面以兼容现有卡片查询；帧开始调用 RecoverySystem.BeginFrame，原恢复阶段调用 Advance。
- SurvivorSystem.TickFrame 直接推进现有状态效果与拾取 System；金币失败的本局 LastError/浮动提示仍在协调层汇总。

- [x] 注册 Recovery Model/System；恢复事件订阅只在 OnInit 建立并在 OnDeinit 移除。
- [x] 迁移 Safe/Still/Always 条件、延迟、回血速率、分数余量、详情查询和生命周期重置。
- [x] 让 PlayerSystem 成为所有玩家伤害、无敌门、治疗和死亡生命读取的唯一入口；状态效果对敌人的 DoT 仍走敌人 System。
- [x] 保持原帧顺序并将恢复阶段放在经验拾取之后；移除 Recovery partial。
- [x] 将 Elements 状态阶段直接收回 SurvivorSystem.TickFrame；将 Gold 结果映射收回协调层主文件；删除对应两个 partial 文件。
- [x] 移除 SurvivorSystem 的 partial 修饰；Characters 文件不改名，因为其中没有 partial 声明。
- [x] 更新现有恢复/战斗夹具到新 Model/System 所有者；不新增或运行测试。

### Task 3: 静态整合检查与任务收尾

**Files:**
- Modify: Docs/Plans/执行总清单.md
- Review: Client/Assets/Game/Scripts/System/Survivor、Model/Arcade、Controller 与 Tests/EditMode 中本次受影响的调用点

- [x] 静态搜索确认 SurvivorModel 不再有玩家权威字段读取、三个 SurvivorSystem partial 已删除、SurvivorSystem 是唯一 Survivor Update 注册者。
- [x] 执行 git diff --check；复核新增脚本 .meta 与系统注册、所有调用签名、帧顺序、错误语义和事件订阅清理。
- [x] 不运行测试、Player Build 或资源打包；分别报告 Unity MCP 当前已有 Console 错误与本次源码检查结果。
- [x] 更新执行总清单并以中文提交本次代码/文档改动，完成后推送 origin/main。
