# Survivor 武器与敌人功能组合拆分实施计划

> **For agentic workers:** 本计划由 Codex 在当前会话内逐项执行；使用 `executing-plans` 技能。每项完成后更新执行总清单。按项目指令，不新增或运行测试。

**目标：** 将武器与敌人可选功能改为可独立启停、修改和移除的 QFramework `System + Model` 组合，并消除两个核心 System 的 `partial`。

**架构：** `SurvivorSystem` 保留唯一战斗 LifeCycle 回调与显式阶段编排。`SurvivorWeaponSystem` 和 `SurvivorEnemySystem` 保留核心能力与稳定窄 API；其他有独立状态的武器和敌人功能各由注册 System/Model 持有。

**技术栈：** Unity 2022.3、C#、QFramework `AbstractModel` / `AbstractSystem`、现有 `SurvivorConfiguration` 与 `IRuntimeConfigProvider`。

**规格：** [Survivor 武器与敌人功能组合化设计](../specs/2026-12-10-survivor-feature-composition-design.md)

## 全局约束

- 仅 `SurvivorSystem` 注册幸存者战斗 `LifeCycle` 更新；其他领域 System 由它显式调用。
- 保持现有阶段顺序、数值、命中/死亡/掉落、暂停、Stop、重开与表现。
- 不让 System 直接读写其他 System 的 Model 或运行集合；通过窄 API/快照/事件协作。
- 有状态可选功能用注册 Model，不新增继承体系、通用 Context 或普通 Runtime 状态 owner。
- 配置拆分只改 `Config/` 权威源并运行 `Config/gen.bat`；不手改生成文件。除此之外不修改 Prefabs、场景、资源地址或视觉。
- 新 C# 文件放在既有 `Scripts/Model/Arcade` 与 `Scripts/System/Survivor`，刷新 Unity 生成 `.meta`。
- 不新增/运行测试或 Player Build；只做静态检查、Unity 自动脚本刷新/Console 检查和 diff 检查。

## Review Focus

1. **帧顺序**：敌人、光环、换弹、投掷物与射击仍沿用旧阶段位置。
2. **Model 所有权**：弹匣、武器效果、区域状态、尸潮、特殊敌人和爬出状态不留在核心 Model。
3. **跨系统写入**：武器伤害只经 Enemy API；元素/光环只经 StatusEffect API；Enemy 不读 Weapon Model。
4. **清理**：失败开局、Stop、重开与 ID 复用正确清理所有模块状态。
5. **移除边界**：单一功能停用/删除只触及模块本身、Game 注册和编排接线。

---

### Task 1：弹匣领域 System/Model

**文件：**
- Create: `Client/Assets/Game/Scripts/Model/Arcade/SurvivorMagazineModel.cs` 与 `.meta`
- Create: `Client/Assets/Game/Scripts/System/Survivor/SurvivorMagazineSystem.cs` 与 `.meta`
- Modify: `Client/Assets/Game/Scripts/Game.cs`, `Model/Arcade/SurvivorModel.cs`
- Modify: `System/Survivor/SurvivorSystem.cs`, `SurvivorWeaponSystem.cs`, `SurvivorWeaponSystem.Battle.cs`, `SurvivorUpgradeSystem.cs`
- Delete after migration: `SurvivorWeaponSystem.Magazine.cs` 与 `.meta`

**接口：**
- Magazine Model 是 rounds、capacity、reload remaining/duration 的唯一权威状态。
- Magazine System 提供 `Configure`, `BeginRun`, `Stop`, `AdvanceReload(float)`, `CanFire`, `Rounds`, `TryConsumeRound()`, `RefreshCapacity()` 和升级展示查询。
- Weapon System 只查询可射击状态并在发射时扣弹；不读写 Magazine Model。
- SurvivorSystem 在原开局、升级、Tick、Stop 点调度，并向既有 HUD 发布只读快照。

- [x] 迁移弹匣字段与规则，注册专属 Model/System，保留现有只读 HUD/强化门面。
- [x] 在 BeginRun、升级选择、Tick 和 Stop 原位置接线，保持发射前扣弹和空仓后换弹语义。
- [x] 刷新 Unity 脚本；检查编译错误增量、旧字段引用和 `git diff --check`。

**Task 1 记录：** 弹量/容量/换弹权威字段已迁到 `SurvivorMagazineModel`；`SurvivorMagazineSystem` 负责容量、扣弹、换弹和升级展示，Game 已注册两者。SurvivorModel 只保留 HUD 只读投影，步枪通过 Magazine API 读取/扣弹，SurvivorSystem 原位置负责 BeginRun/Stop/升级刷新/发布快照。旧测试源码的字段与反射调用已更新为新 Model/API，没有增加测试用例。Unity 2022.3.55f1c1 已刷新并结束编译；新 MonoScript 被识别，Console 最新 C# 编译错误序号仍低于任务前基线 70606，未新增编译错误。`git diff --check` 通过；未运行测试/构建。

### Task 2：武器功能组合

**文件：**
- Create 专属 Model/System：`SurvivorWeaponModifier*`、`SurvivorDrone*`、`SurvivorThrowable*`、`SurvivorSupportWeapon*` 与 `.meta`。
- Modify: `Game.cs`, `SurvivorSystem.cs`, `SurvivorWeaponSystem.cs`, `SurvivorWeaponModel.cs`, `SurvivorUpgradeSystem.cs`。
- Migrate/remove: `SurvivorWeaponSystem.Modifiers.cs`, `.Elements.cs`, `.DroneFlame.cs`, `.Molotov.cs`, `.SlimeBottle.cs`, `.Support.cs` 及相关 Battle 方法。

**接口：**
- Weapon System 保留步枪瞄准、射击与基础弹丸；Modifier System 通过发射/命中/到期的稳定 ID 和快照处理分裂、爆炸和状态载荷。
- Drone System 内组合无人机喷火升级行为；喷火状态与无人机状态归入同一 Drone Model。
- Throwable System 共用弹道/冷却/区域生命周期，按武器类型保存独立冷却、飞行和区域状态，并提供粘液区域减速查询；火区伤害仍经 Enemy System。
- SurvivorSystem 显式保持 Drone → Throwable（内部按 Molotov → SlimeBottle）→ Support → projectile 阶段顺序。

- [x] 迁移 Drone 与喷火升级状态，保留首次装备部署位置和喷火计时。
- [x] 合并 Molotov、SlimeBottle 共享弹道/区域流程并隔离各自状态；迁移 Support 状态/规则，保留冷却、弹道、区域、伤害和重试。
- [x] 迁移 Modifier/Elements，保持发射快照和命中时状态应用；无改装时基础步枪正常射击。
- [x] 注册所有 Models/Systems，并在 SurvivorSystem 按原阶段顺序调用。
- [x] 刷新 Unity；静态检查旧字段、Model 直接访问、partial 和差异。

**Task 2 记录：** Drone/喷火、投掷物（Molotov 与 SlimeBottle 共用流程）、Support、弹匣与武器改装均有注册 Model/System；旧 `SurvivorWeaponSystem.*` partial 文件已迁出并删除。步枪弹药与武器槽权威状态分别由 Magazine、Weapon Model 持有。新模块由 SurvivorSystem 在原帧顺序显式推进，不注册额外战斗更新。

### Task 3：敌人功能组合

**文件：**
- Create 专属 Model/System：`SurvivorHorde*`、`SurvivorEnemyEntry*`、`SurvivorSpecialEnemy*`、`SurvivorEnemyAura*` 与 `.meta`。
- Modify: `Game.cs`, `SurvivorSystem.cs`, `SurvivorEnemySystem.cs`, `SurvivorEnemyModel.cs`, `SurvivorStatusEffectModel.cs`, `SurvivorStatusEffectSystem.cs`。
- Migrate/remove: `SurvivorEnemySystem.Horde.cs`, `.GroundEntry.cs`, `.SpecialEnemies.cs`, `.Enchantments.cs`, `.Enemies.cs`。

**接口：**
- Enemy System 独占存活实体、生命/死亡、导航/移动和稳定 ID 查询，提供必要创建、快照、查询与伤害 API。
- Horde 独占波次/激活状态；Entry 独占爬出和命中采样；Special 独占特殊 AI/敌弹/爆炸/原生盾；Aura 独占触发侧状态并经 StatusEffect API 施加效果。
- 扩展 System 通过 Enemy System 的 ID 快照/命令通信，不持有 Enemy Model。

- [x] 迁移 Horde 调度、激活与休眠状态，Enemy 核心只接收创建/激活命令。
- [x] 迁移 Entry 状态和姿势缓存；武器使用窄命中/可瞄准 API。
- [x] 迁移 Special AI、敌方弹丸、护盾与爆炸；普通死亡仍唯一结算，自毁仍无普通掉落。
- [x] 迁移 Aura 脉冲状态；效果叠加/持续/护盾池仍由 StatusEffect System 唯一持有。
- [x] 为爬出与 Aura 完成独立 Model/System 注册，并显式保持敌人阶段次序。

### Task 4：核心收敛与验收

**文件：**
- Modify: 两个核心 System、对应 Models、`Game.cs`、`SurvivorSystem.cs` 及新增模块。
- Delete: 两个核心 System 的全部旧 partial 文件和 `.meta`（迁移完毕后）。

- [x] 确认两个核心类均为单一非-partial 源文件，无空壳、旧字段别名或未使用适配层。
- [x] 确认注册、BeginRun/Stop/Tick 配对，且只有 SurvivorSystem 注册战斗更新。
- [x] 搜索两个目标类的 `partial` 和旧成员名；确认没有残留。
- [x] 刷新 Unity 并检查编译错误相对基线的增量；运行 `git diff --check`。
- [x] 完成代码审查；修正审查指出的敌人测试夹具仍访问旧 `enemyRuntime` 的问题，并迁移夹具到新 Model/System。
- [x] 回填执行总清单证据，并按项目规则提交、推送本任务改动。

### Task 5：玩家强化、武器强化与敌人能力配置分离

**边界：** Draft System 只拥有候选/权重/互斥/刷新/提交；玩家属性强化与武器强化各自拥有等级和规则；武器槽及装备查询归 Weapon System。敌人选择池和敌人能力参数使用独立配置表，能力按敌人条目标识组合。

- [x] 将玩家强化、武器强化、武器定义、抽卡来源及敌人能力拆成独立 Luban 表；从敌人选择配置中移走能力参数。
- [x] 武器强化配置显式填写目标武器；只允许已装备的目标武器获得对应强化，效果按目标武器读取。
- [x] 将武器槽权威对象从 `SurvivorModel` 移入 `SurvivorWeaponModel`，由 `SurvivorWeaponSystem` 管理和对 UI 提供只读查询。
- [x] 建立独立 PlayerUpgrade、WeaponUpgrade、Draft Models/Systems，UI 仍读取共享卡片定义投影。
- [x] 运行 `Config/gen.bat` 双端生成；Unity 刷新并确认脚本编译完成，未运行测试或构建。

**Task 5 记录：** 配置权威源新增 `survivor_player_upgrade.csv`、`survivor_weapon_upgrade.csv`、`survivor_weapon.csv`、`survivor_draft_option.csv`、`survivor_enemy_ability.csv`；客户端与服务端生成产物已由 Luban 生成。`SurvivorConfiguration` 只在读取时组合卡片投影，不合并领域状态。此前保留的 Enemy GroundEntry 与 Aura partial 已在 Task 3/4 迁入独立 Model/System 并删除。
