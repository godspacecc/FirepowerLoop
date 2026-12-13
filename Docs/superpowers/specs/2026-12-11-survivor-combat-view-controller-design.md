# Survivor 战斗表现控制器拆分设计

**设计日期：** 2026-12-11
**状态：** Native 实施完成；七个独立表现 Controller 已注册，静态审计和 Unity 刷新完成，未运行测试、Player Build 或资源打包。

## 目标与验收

用户希望把 `SurvivorCombatViewController` 中按 `partial` 分散的职责拆成可独立阅读、替换和维护的控制器，减少一个类型同时拥有场地、玩家、投射物和武器特效状态的情况。玩家可见效果、战斗规则和资源地址保持现状。

完成后应满足：

- `SurvivorCombatViewController` 是小型组合入口，负责战斗表现生命周期和模块装配，不再用 `partial`，不持有各功能的对象池、特效时钟或特性状态。
- 场地、玩家、敌人投影、投射物特效、投掷物、支援武器、拾取反馈分别由有单一职责的表现控制器持有。
- 敌人、弹丸和掉落的实例池与通用状态投影继续由已有 `EnemyCtrl`、`ProjectileCtrl`、`LootCtrl` 持有；Survivor 表现控制器只做本地坐标转换、Survivor 专用表现和端口转接，不复制通用实例管理。
- 玩法 System 只依赖其需要的窄表现接口，不再全部依赖一个包含百余项成员的大接口。组合入口统一启停表现模块，不新增第二个战斗帧更新源。
- 保持当前开始、暂停、停止、重开和场景卸载语义；资源缺失时仍由相应玩法就绪状态处理，互不相关的模板校验失败不能再错误地标记所有功能失败。
- 不改变玩家可见表现、游戏数值、场景、Prefab、资源地址或动态资源标签。

## 已核实现状

- `SurvivorCombatViewController` 当前由主文件及 30 个 `partial` 文件组成，合计约 4,368 行；主文件约 1,257 行。`RoundContent` 约 587 行，场地内容与其他表现逻辑在同一个类型内共享私有字段。
- `ISurvivorCombatViewPort` 同时覆盖场地就绪、玩家反馈、敌人/投射物/掉落代理、枪械和进化效果、投掷物、无人机/支援武器及拾取反馈。幸存者多个 System 都保存此接口。
- `Game` 在 Controller 组合阶段创建 `SurvivorCombatViewController`，随后将其作为 `ISurvivorCombatViewPort` Utility 注册。敌人、投射物和掉落自身已分别通过 `IEnemyPresentationPort`、`IProjectilePresentationPort`、`ILootPresentationPort` 提供给全局 `EnemyCtrl`、`ProjectileCtrl`、`LootCtrl`。
- 当前 `LoadContentAsync` 一次加载多个不同用途的模板，并以一个 `contentLoadFailed` 影响燃烧瓶/粘液瓶就绪状态；该加载还包含部分没有幸存者正式调用点的旧街机内容模板。战斗开始同时检查场地布局和投掷物就绪状态。
- 静态调用搜索没有在当前生产 System 中找到部分旧街机接口的直接调用点，例如旧宝藏房、出口、牛群和旧关卡敌人投影。移除前仍需计划阶段检查测试、编辑器工具和动态资源引用。

## 推荐结构

```mermaid
flowchart TD
    Game[Game 组合与 Utility 注册] --> Facade[SurvivorCombatViewController\n生命周期组合入口]
    Facade --> Arena[SurvivorArenaPresentationController]
    Facade --> Player[SurvivorPlayerPresentationController]
    Facade --> Enemy[SurvivorEnemyPresentationController]
    Facade --> Fx[SurvivorProjectileEffectsPresentationController]
    Facade --> Throw[SurvivorThrowablePresentationController]
    Facade --> Support[SurvivorSupportWeaponPresentationController]
    Facade --> PickupFx[SurvivorPickupFeedbackPresentationController]
    EnemySystem[Survivor Enemy Systems] --> EnemyViewPort[ISurvivorEnemyPresentationPort]
    Enemy --> EnemyViewPort
    EnemyViewPort --> EnemyPort[IEnemyPresentationPort]
    EnemyPort --> EnemyCtrl[EnemyCtrl]
    EnemyViewPort --> HostileProjectilePort[IProjectilePresentationPort]
    HostileProjectilePort --> ProjectileCtrl[ProjectileCtrl]
    WeaponSystem[Survivor Weapon Systems] --> ProjectileViewPort[ISurvivorProjectilePresentationPort]
    Fx --> ProjectileViewPort
    ProjectileViewPort --> ProjectilePort[IProjectilePresentationPort]
    ProjectilePort --> ProjectileCtrl
    PickupSystem[SurvivorPickupSystem] --> LootPort[ILootPresentationPort]
    PickupFx --> LootPort
    LootPort --> LootCtrl[LootCtrl]
    System[SurvivorSystem] --> Facade
    System --> ArenaPort[场地窄接口]
    System --> PlayerPort[玩家窄接口]
```

### 控制器职责

| 控制器 | 只负责 | 复用与边界 |
|---|---|---|
| `SurvivorCombatViewController` | 作为战斗表现组合入口；启动/停止本场表现模块、连接 `Game` 已有场景对象与端口、确保退出时按依赖反序释放 | 不保留任何具体武器、敌人、掉落或场地功能的池和业务状态；不注册帧更新 |
| `SurvivorArenaPresentationController` | 当前轮场地布局与采用环境、日夜/可见范围、场地遮挡/过场及仍在用的场地表现 | 只接管当前 Survivor 生产路径；退出/旧闯关表现不因搬文件而恢复 |
| `SurvivorPlayerPresentationController` | Survivor 玩家投影、受击/存活反馈、冲刺、武器动作与弹药 HUD 的表现适配 | 正式玩家动画和位移仍通过 `PlayerViewCtrl` 提供的 `ICharacterMotorPort` |
| `SurvivorEnemyPresentationController` | Survivor 地图坐标与 `EnemyCtrl` 世界坐标的转换、敌人投影命令的窄适配 | `EnemyCtrl` 继续拥有敌人表现池、创建/回收和尸体预算；本控制器不拥有敌人规则或实例池 |
| `SurvivorProjectileEffectsPresentationController` | Survivor 玩家/支援弹丸坐标转换、枪口起步过渡、当前使用的爆炸视觉与相关音效状态 | 弹丸及权威爆炸实例仍由 `ProjectileCtrl` 持有；规则伤害不进入表现控制器 |
| `SurvivorThrowablePresentationController` | 燃烧瓶与粘液瓶的投掷物、区域对象及各自有界池 | 两者作为同类投掷物放在同一个独立模块；不处理敌人燃烧/冰冻规则状态 |
| `SurvivorSupportWeaponPresentationController` | 无人机、导弹预警/打击、支援武器/强化外观的投影 | 不持有选敌、计时或伤害权威；由对应 Weapon System 提供快照 |
| `SurvivorPickupFeedbackPresentationController` | Survivor 掉落本地坐标适配、金币/经验掉落投影及成功后的专属反馈 | 普通掉落实例仍由 `LootCtrl` 创建、显示和回收；此模块不裁决拾取或奖励 |

Dash、场地危险、塔等仍在用的小型表现对象留在所属模块内部，不再让主入口拥有细节状态。静态生产调用审计确认 Survivor 当前不使用 Bomb Blast、Vortex Barrel、进化投射物、Bullet Impact 和旧空投反馈入口；对应运行时代码及失效夹具已移除，Prefab/美术资源保留。普通敌人及其已有状态表现继续由 `EnemyCtrl`/`IEnemyPresentationPort` 承担，不新建重复敌人控制器。

## 接口与调用关系

把现有大接口按消费方拆成场地、玩家、敌人、投射物特效、投掷物、支援武器和拾取反馈窄接口。各表现模块实现自己的接口并由 `Game` 直接注册为 Utility；`SurvivorCombatViewController` 仅保留本场表现的组合生命周期。`SurvivorEnemyAbilitySystem` 通过敌人表现端口投影敌方特殊弹丸，避免依赖玩家武器弹丸端口。

将普通敌人/弹丸/掉落代理调用改为由对应 Survivor 表现适配器转交现有表现端口。`SurvivorEnemyPresentationController`、`SurvivorProjectileEffectsPresentationController`、`SurvivorPickupFeedbackPresentationController` 分别处理本地/世界坐标转换并调用 `EnemyCtrl`、`ProjectileCtrl`、`LootCtrl` 的稳定端口；不把池、尸体预算或掉落实例所有权复制进 Survivor。需要跨模块查询的场地可见范围等能力由场地窄接口提供；不新增通用可变 context，也不让各模块直接查找其他模块或持有全部系统实例。若某个 `SurvivorSystem` 只需一个端口，就只注入该端口。

## 生命周期与资源失败

- 组合入口创建当前战斗的动态根，并向各模块注入明确的父 Transform 与现有 Controller 端口；每个模块自行请求和校验自己所需模板，不创建承载全部可变字段的 `SurvivorRuntimeContext`。
- 每个异步资源句柄由发起它的控制器独立持有和释放；不同控制器可以请求同一 YooAsset 地址，但不能共享跨模块生命周期的句柄。各模块只校验自己的模板子集，并独立报告就绪状态和错误。
- 异步加载仍校验场次代次和动态根身份；停止或重开时先销毁各模块的实例/对象池，再分别释放其句柄和动态根，晚到回调不得重新创建对象。
- 场地布局和当前开局必需的投掷物资源仍按当前规则阻止战斗开始。无人机、导弹等可选视觉资源故障只影响所属视觉能力，不把场地、玩家及其他模块标记成加载失败。
- 按 `resource-load-check` 核实动态请求 `Prefabs/SceneObjects/Arcade/ArcadeObstacleVisualSet` 对应 YooAsset 源收集路径与 `arcade` 标签；`Boot.ResourceBoot.GetStartupResourceTags()` 与运行更新检查器的下载标签入口一致。源收集证据写入实施记录；运行/发布包未验证，不触发打包。

## 旧接口清理边界

本次不迁移旧街机玩法回主分支。实现计划需逐个核对静态无生产调用的接口和 partial：测试/Editor 工具是否依赖，是否仍被当前 Survivor 配置或资源动态加载，是否属于另一玩法分支。仅确认属于已退役玩法且无当前 Survivor 或工具链依赖的入口，才从当前战斗表现接口与实现移除；存在不确定资源/工具调用的内容先保留并明确标注，不通过新增模块把它们藏起来。

## 保持不变与风险

- 战斗系统仍是唯一业务帧驱动者；表现反馈有需要时由当前战斗帧显式调用，不新增 `LifeCycle.RegisterUpdate`。
- 表现模块不能判断伤害、命中、投掷物命中或拾取资格；只能按 System 给出的权威快照显示。
- 主要风险是生命周期顺序、资源句柄重复释放、跨场地重开后残留对象，以及把可选视觉资源错误纳入开局门禁。每一步需确认旧端口语义和失败状态仍一致。
- 本次不改正式视觉资源，故无需视觉预览；代码重构不会改变游戏画面目标。

## 实施验收

- `SurvivorCombatViewController` 不再是 `partial`，仅组合和调度职责；七个表现模块各自在独立文件中持有其功能状态，敌人/弹丸/掉落实例池仍归现有全局 Controller。
- 生产 System 按职责注入窄端口；普通敌人/投射物/掉落使用现有 Controller 的端口。敌人能力系统只依赖敌人表现端口。
- 逐一搜索确认没有 `SurvivorCombatViewController.*.cs` partial 声明遗留，也没有由重复 facade 继续转发已移交的方法。
- 对照基线保持 begin/end、暂停/stop、重新开局和地图切换行为，检查资源加载失败只影响对应模块。
- 本次按当前执行约束未运行测试；Unity 刷新/编译观察与静态检查通过。未做 Unity Player Build 或资源打包。
- 没有 YooAsset 动态地址或正式资源变化；若实现意外要求改变资源路径/收集，停止该部分并重新确认设计。

## 方案比较

1. **继续保留 partial**：改动最小，但状态仍属于同一大类型，无法独立移除功能，不满足目标。
2. **只把实现搬进若干帮助类，继续让所有 System 依赖大接口**：能减少主文件内容，却保留消费者耦合和单一共享故障标记，排除。
3. **一个生命周期组合入口、七个 Controller 层表现模块、窄 Utility 端口，并复用现有 Enemy/Projectile/Loot Controller**：推荐。模块有明确 owner，规则系统按需依赖，仍由一个组合入口管理开始/停止，符合 QFramework Controller/Utility 层且不增加多个帧驱动源。

## 审阅记录

- 用户于 2026-12-11 回复“那就先这样拆吧”，确认此前呈现的模块方向；随后询问“可以直接开始改吗？”，要求继续推进实施。根据 `brainstorming` 的架构级硬门，书面规格与实施计划仍须分别审阅，产品代码暂未实施。
- 静态核查及 Unity MCP 基线已在本任务前一阶段完成：当前连接项目为 `E:\GitHub\FirepowerLoop\Client`，编辑器未运行、未暂停、未编译中，Boot 场景未修改；Console 的既有错误已记录在执行总清单，不作为本次改动结果。
