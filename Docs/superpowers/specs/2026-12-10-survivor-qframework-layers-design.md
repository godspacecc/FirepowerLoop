# Survivor QFramework 层级明确化设计

**设计日期：** 2026-12-10

**状态：** 用户于 2026-12-10 确认规格方向并要求开始实施；实现以工作区正在进行的非幸存者清理内容为基线，保留其任务/挑战移除。

## 需求来源与目标

用户在确认“敌人和武器应从普通运行时对象提升为正式 System”后补充：希望 Survivor 的内容都能明确归入 QFramework 层级，避免额外运行时模块让职责定位难以理解。

本次目标是让 Survivor 的**状态所有者、规则执行者、编排者、表现入口和纯数据/算法**都能对应到明确层级。敌人、武器、拾取不再由未注册的 `*Runtime` 类持有完整领域状态；其规则进入注册的 QFramework System，跨系统共享的权威数据归入相应 Model。战斗依旧只保留一个帧驱动入口，由它显式安排各 System 的阶段顺序。

“全部进入 QFramework 层级”指职责可定位到 System、Model、Controller/View 或 Utility；不要求每个数据结构、配置定义或算法类都继承 QFramework 基类。纯数据类型归 Model/配置契约，纯算法归 Utility。不得再以一个未注册的可变 `*Runtime` 类作为敌人、武器或拾取领域的隐形状态所有者。

## 已确认的约束

- 保留单一战斗帧驱动和当前战斗阶段顺序。新 System 不自行调用 `LifeCycle.RegisterUpdate`。
- 运行时各 System 由 `Game.RegisterSystems` 显式注册；可由战斗编排 System 通过明确的 API 调用 `Tick(dt)`。
- 不把每个 partial 文件机械转换成一个 System。边界按领域规则和状态所有权确定。
- 保持现有玩家流程、敌人行为、武器命中、掉落与金币保存、暂停/Stop/重开语义；本次不改平衡、配置、Prefab、场景或表现资源。
- 不使用暴露全部 Model、配置、字典和 View 的通用上下文对象。System 间使用稳定 ID、窄命令/查询、不可变快照或明确的领域事件。
- `SurvivorSceneFlowSystem`、`SurvivorEconomySystem`、`SurvivorStatusEffectSystem` 是已注册的 QFramework System，继续保留各自职责。

## 现状与需要收敛的边界

`Game.RegisterSystems` 当前注册经济、状态效果、战斗和场景流 System；敌人、武器、拾取没有注册为 System。`SurvivorSystem` 持有 `SurvivorEnemyRuntime`、`SurvivorWeaponRuntime`、`SurvivorPickupRuntime`，并提供许多属性别名把这些对象的状态重新暴露给自己的 partial。敌人和武器的 `Tick` 目前还通过 `BindTick` 回调到 `SurvivorSystem`。

因此现状主要是状态容器外移，敌人与武器的规则执行边界仍在 `SurvivorSystem`。本设计替代 2026-12-06 规格中“使用普通运行模块、不拆敌人/武器 System”的架构决定；拾取、敌人、武器拆分的行为验收仍有效，迁移实现需重新按 QFramework 层级落位。

## 推荐层级

```mermaid
flowchart TD
    Game[Game Composition] --> Battle[SurvivorSystem<br/>唯一战斗帧编排]
    Game --> Flow[SurvivorSceneFlowSystem]
    Game --> Economy[SurvivorEconomySystem]
    Game --> Effect[SurvivorStatusEffectSystem]
    Game --> Enemy[SurvivorEnemySystem]
    Game --> Weapon[SurvivorWeaponSystem]
    Game --> Pickup[SurvivorPickupSystem]
    Game --> EnemyModel[SurvivorEnemyModel]
    Game --> WeaponModel[SurvivorWeaponModel]
    Game --> PickupModel[SurvivorPickupModel]
    Game --> EffectModel[SurvivorStatusEffectModel]
    Battle -->|固定阶段 Tick(dt)| Effect
    Battle -->|固定阶段 Tick(dt)| Enemy
    Battle -->|固定阶段 Tick(dt)| Weapon
    Battle -->|固定阶段 Tick(dt)| Pickup
    Enemy --> EnemyModel
    Weapon --> WeaponModel
    Pickup --> PickupModel
    Effect --> EffectModel
    Weapon -->|稳定目标 ID / 伤害命令| Enemy
    Enemy -->|死亡领域事件| Pickup
    Pickup -->|金币持久化命令| Economy
    Enemy -->|状态查询/护盾吸收| Effect
    Controllers[Controller / ViewCtrl] -->|玩家输入与场景意图| Battle
    Battle -->|表现端口| View[SurvivorCombatViewController]
```

| QFramework 层级 | Survivor 职责 |
|---|---|
| `SurvivorSystem : AbstractSystem` | 保留本局准备/开始/停止、暂停和唯一帧编排；按现有顺序推进领域 System。保留当前对 Controller 的稳定战斗 API，内部不再代理敌人/武器/拾取的可变字段。 |
| `SurvivorEnemySystem : AbstractSystem` | 敌人出生、尸潮、导航/移动、近战、特殊敌人、敌方投射物、空间查询和敌人生命/死亡的唯一权威入口。通过稳定 ID 提供武器所需的目标查询与伤害命令。 |
| `SurvivorWeaponSystem : AbstractSystem` | 步枪、无人机、火瓶、粘液瓶、支援武器、弹丸/区域、弹匣、强化快照与武器计时。命中只向 `SurvivorEnemySystem` 提交伤害，不直接写敌人生命或负责移除敌人。 |
| `SurvivorPickupSystem : AbstractSystem` | 经验/金币地面物、生成随机流、回收计时、预算与拾取；金币落盘仍只调用 `SurvivorEconomySystem`。 |
| `SurvivorStatusEffectSystem : AbstractSystem` | 目标状态实例、状态叠加/过期/快照/护盾池。DoT 通过稳定目标 ID 交由敌人伤害事务处理。 |
| `SurvivorEconomySystem : AbstractSystem` | 账户文件、金币账本、角色购买/选择和本局金币入账。 |
| `SurvivorSceneFlowSystem : AbstractSystem` | 异步场景准备/进入/退出/取消/回滚，继续保持现有职责。 |
| `AbstractModel` | `SurvivorModel` 继续保存玩家/本局对外状态。敌人、武器、拾取和状态效果的权威战斗集合/计时分别归 `SurvivorEnemyModel`、`SurvivorWeaponModel`、`SurvivorPickupModel`、`SurvivorStatusEffectModel`；这些 Models 只向所属 System 暴露变更入口，其他 System 通过 owner System 的窄 API 查询/提交命令。System 私有临时缓存可留在 System 内，不为每个字段机械建 Model。 |
| `Controller` / View | 玩家输入、场景和对象创建/回收交给 Controller；角色、敌人、弹丸、掉落表现只由 ViewCtrl 端口处理，不持有玩法权威。 |
| `Utility` / 配置契约 | Luban 映射、`SurvivorConfiguration`、`SurvivorEnemyRoster` 和纯导航/规则算法保持在对应 Utility/配置目录。不可变定义、快照与事件载荷归到明确的 Model 契约目录；不作为隐藏的状态 owner。 |

`SurvivorSystem` 可以继续在一个 System 内处理玩家与本局流程职责，不按每个 partial 新建 QFramework 类型。Recovery 继续由 `SurvivorSystem` 管理，因为它紧贴玩家生命、受伤与移动条件。强化抽取、互斥规则、刷新与升级层数归独立的 `SurvivorUpgradeSystem` / `SurvivorUpgradeModel`；经验、等级、待处理升级机会、生存时间与结束状态仍归 `SurvivorRunState`。`SurvivorSystem` 保留 Controller 稳定 API，并协调强化选择对玩家、武器和拾取领域的应用。任务/挑战玩法已由并行清理移除，本次不恢复。

## 帧顺序与跨系统事务

保留当前暂停门、帧时间裁剪和有效帧条件。战斗编排 System 是唯一注册给 `LifeCycle` 的幸存者更新回调，按当前阶段分别调用领域 System。允许同一个领域 System 在不同战斗阶段提供多个窄推进方法，以维持当前先刷怪、再推进状态/敌人、重建索引、再推进武器、拾取和结算的语义。

敌人移动还要读取粘液瓶区域的减速值。这个跨域查询由 `SurvivorSystem` 在配置 Enemy System 时注入 `SurvivorWeaponSystem` 的窄查询委托；Enemy 不直接查找 Weapon System，也不读取 Weapon Model。其余武器目标和伤害请求仍由 Weapon System 按稳定 ID 调用 Enemy System。

敌人 System 是敌人生命、死亡和移除的唯一写入者；死亡事件包含稳定 ID 及拾取/击杀结算所需的不可变出生快照。武器 System 不写敌人状态。状态效果 System 的周期伤害用目标 ID 请求敌人 System；敌人伤害入口可查询状态系统的护盾吸收结果。事件处理必须保留一次性结算、普通死亡掉落和特殊敌人自毁不掉落的区别。

不新增第二个帧回调，不把帧阶段顺序藏入注册顺序，也不通过 System 间相互持有整个系统实例集合或可变上下文来传递状态。依赖方向、同步事件和命令/查询 API 由实施计划用具体方法签名固定。

## 迁移范围与顺序

1. **注册与数据边界**：新增/调整 Model 和领域 System；在 `Game.RegisterModels` / `Game.RegisterSystems` 注册；增加结构测试，证明没有未注册的可变领域状态 owner，且只有 `SurvivorSystem` 注册战斗更新。
2. **拾取**：将 `SurvivorPickupRuntime` 及 `SurvivorSystem.Gold.cs` 中的领域规则迁入注册的 `SurvivorPickupSystem`；保持经验、金币顺序、预算和保存失败重试。
3. **敌人**：迁入 `Enemies`、`Horde`、`SpecialEnemies`、`GroundEntry` 中的规则；集中敌人状态、空间索引和死亡写入；保留特殊自毁、出生、表现借还和状态效果投影语义。
4. **武器**：迁入 `Modifiers`、`Magazine`、`DroneFlame`、`Molotov`、`SlimeBottle`、`Support` 中的武器规则及发射/弹丸/区域状态；仅经敌人 System API 造成伤害/查询目标。
5. **适配层收敛**：移除 `SurvivorSystem` 中对旧 Runtime 字段的别名和 `BindTick` 回调；明确 `Elements`/`Enchantments` 是状态/敌人系统 API 适配还是迁入相应 System。保留真正属于本局编排、玩家流程和 Controller 稳定契约的入口。
6. **全局核对**：为 Recovery、升级选择和角色/金币门面标出 QFramework owner；确认没有业务状态只因文件名/partial 被隐式共享。任务/挑战不在本次恢复范围。无需为每个 partial 建一个 System。

实施按单个领域垂直切片进行：每切一项先补结构/行为测试，再迁状态和规则，最后检查依赖和生命周期；每一阶段均能独立编译、定向验证及回滚。若敌人损伤、死亡和拾取事务无法在窄接口内保持现有语义，应停止该切片并修订设计，不引入总上下文对象。

## 验收标准

- `Game.RegisterSystems` 明确注册所有 Survivor 领域 System；需要跨 System 的领域状态由已注册 Model 持有。
- 不存在手工 `new SurvivorEnemyRuntime/SurvivorWeaponRuntime/SurvivorPickupRuntime` 作为有状态领域 owner；`SurvivorSystem` 不再通过属性别名访问它们的集合和计时字段。
- `SurvivorSystem` 保持唯一幸存者战斗 `LifeCycle.RegisterUpdate`；所有其他领域推进由显式 `Tick(dt)`/阶段 API 调用。
- 武器只能通过敌人 System 造成伤害；敌人生命和死亡路径唯一；金币账本只能由经济 System 写入；状态效果只能由状态系统持有。
- 逐帧阶段顺序、暂停/Stop/开局失败清理、目标 ID 重用、金币失败重试、DoT 分数伤害、普通死亡/特殊自毁奖励区别保持不变。
- 不改数值平衡、场景、Prefabs、动态资源地址或现有视觉布局。
- 只运行具名、有最大数量的 EditMode 检查；不跑全套、不构建 Player。

## 方案比较

1. **保留普通 Runtime 类并加强命名/文档**：改动最小，但领域状态仍藏在未注册对象中，无法满足用户提出的层级清晰目标。排除。
2. **每个 partial 文件转成独立 `AbstractSystem`，各自注册更新**：类型和更新来源过多，顺序取决于多个更新回调，不同文件间的敌人/武器/死亡事务容易分裂。排除。
3. **按领域注册 System + Model，单一战斗 System 显式编排**：推荐。QFramework 层级清晰，同时保留可确定的战斗阶段顺序；以稳定 ID 和窄接口完成跨域交互。

## 阶段说明

本文中的领域名称、Model 所有权和兼容门面策略已获用户确认。用户于 2026-12-10 再次要求直接实施。非幸存者清理实际改动了部分相同 Survivor 接入文件；用户确认后决定以工作区现状为基线谨慎整合，不恢复任务/挑战路径，也不夹带其它清理内容。

## 范围扩展：强化规则独立 System（2026-12-10）

- 用户审阅拆分评估后回复“可以 开始拆吧”，确认强化领域边界并授权实施；视觉确认不适用。
- 新增注册的 `SurvivorUpgradeSystem` 和 `SurvivorUpgradeModel`。升级层数、候选卡、候选版本和整局刷新预算由 Upgrade Model 唯一保存；`SurvivorRunState` 继续保存经验、等级、待处理升级机会、生存时间和结束状态。
- `SurvivorUpgradeSystem` 负责通用强化配置查询、候选资格、互斥路线、加权抽取、单卡刷新、强化等级及通用数值加成。武器专属资格仍由 `SurvivorWeaponSystem` 判断，武器发射/命中行为仍由它执行。
- `SurvivorSystem` 仍是唯一战斗帧入口及本局流程 owner，接收强化选择 intent 并协调玩家生命、恢复状态、武器、无人机和全图拾取的领域应用；其他 System 不注册 Update。
- UI 从 `SurvivorUpgradeSystem` 读取不可变强化快照；选择效果仍通过 `SurvivorSystem` 稳定 facade 提交。场景流通过 Upgrade System 判断候选是否待展示。保留现有 Prefab、布局、本地化和视觉，不改 Luban 配置。
- 验收：强化状态只有一个 Model 写入者；`SurvivorSystem` 不再实现抽卡/过滤/刷新规则；`SurvivorWeaponSystem` 不再复制通用互斥规则；现有暂停、刷新、首次无人机保底、多级升级和选择后的效果语义保持不变；仅 `SurvivorSystem` 注册战斗帧更新。
