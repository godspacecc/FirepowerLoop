# Survivor 系统边界与渐进拆分设计

**设计日期：** 2026-12-06

**状态：** 本文记录 2026-12-06 至 2026-12-09 已实施工作的历史方案。2026-12-10 用户确认改为所有领域职责都明确落在 QFramework 层级；此前“使用未注册普通运行模块承载拾取、敌人、武器状态”的决定已被[新规格](2026-12-10-survivor-qframework-layers-design.md)覆盖。后续层级化实施见[新计划](../plans/2026-12-10-survivor-qframework-layers.md)，待非幸存者玩法清理形成稳定基线后执行。

## 2026-12-09 更新：独立状态效果系统

本节记录用户新增确认的边界，并覆盖本文早期版本中“本轮不改配置”及“不拆独立状态系统”的冲突内容。原有经济 System、拾取／敌人／武器运行模块和唯一战斗帧编排继续保留。

### 目标与边界

- 将燃烧、冰冻和敌人附魔等目标状态的定义、持续时间、叠加、过期与查询归入独立 `SurvivorStatusEffectSystem : AbstractSystem`。
- 武器命中、敌人光环等来源仅按配置提交目标 ID、效果 ID、来源 ID 和本次强度快照，不直接管理目标身上的状态生命周期。
- 状态系统不持有或改写 `ArcadeEnemyRuntime`。敌人运行时继续通过既有伤害／击杀路径拥有生命与死亡，通过状态快照计算最终移动等属性。
- `SurvivorSystem` 仍是唯一战斗帧编排者；它在现有元素状态推进阶段显式调用状态系统，保持暂停和阶段顺序确定。状态系统不另行注册 `LifeCycle` 帧回调。
- 以稳定 ID 和窄结果契约隔离状态系统与武器、敌人运行模块。当前实现限定在 Survivor；后续第二个实际使用方出现后，再评估抽取跨玩法核心，不提前引入通用 GAS 框架。
- Molotov、SlimeBottle 等持续区域仍由武器运行时管理区域位置与覆盖判定；区域可以贡献移动或伤害修正，但不转成目标身上的计时状态。

### 推荐结构与数据流

```mermaid
flowchart TD
    Game --> Flow[SurvivorSceneFlowSystem<br/>场景事务]
    Game --> Economy[SurvivorEconomySystem<br/>钱包与角色商店]
    Game --> Combat[SurvivorSystem<br/>本局状态与唯一帧编排]
    Game --> Effects[SurvivorStatusEffectSystem<br/>目标状态与效果规则]
    Combat --> Enemy[SurvivorEnemyRuntime<br/>敌人、尸潮与空间索引]
    Combat --> Weapon[SurvivorWeaponRuntime<br/>武器、投射物与命中快照]
    Combat --> Pickup[SurvivorPickupRuntime<br/>经验与金币地面物]
    Combat -->|固定战斗阶段 Tick| Effects
    Weapon -->|配置的命中效果| Effects
    Enemy -->|配置的光环效果| Effects
    Effects -->|伤害请求、属性快照、护盾吸收| Enemy
    Economy --> Store[SurvivorGoldFileStore]
    Pickup --> Economy
```

`SurvivorStatusEffectSystem` 拥有运行中状态实例、层数、持续时间和堆叠策略。周期伤害经敌人既有伤害／死亡事务提交；移速和最大生命等修正通过只读效果快照交给敌人运行时投影；护盾吸收由现有伤害阶段按效果系统返回值裁决。表现层只消费现有只读快照。

### 配置边界

- 新增 `survivor_status_effect.csv`，定义稳定 `EffectId`、受支持的行为类型、默认持续策略、叠加规则、层数上限和周期触发参数。
- 新增 `survivor_effect_application.csv`，以来源类别／来源 ID／触发类型关联 `EffectId`，配置来源等级曲线、持续时间、强度和概率（仅当前玩法需要的字段纳入首版）。
- `survivor_upgrade.csv` 保留强化卡权重、等级、互斥组和展示身份；原燃烧／冰冻持续时间与强度移至来源关联配置。
- `survivor_enemy.csv` 保留附魔来源的光环间隔与范围；生命、移速、护盾效果的增量和上限移至来源关联配置。
- 在 `Config/Defines/beans.xml` 定义 bean、在 `Config/Defines/tables.xml` 注册两张 e 组表；来源配置和效果定义与现有 Survivor 表同组生成，便于跨表引用。更新 `Config/gen.bat` 的客户端／服务端预期表数及 `Config/README.md` 统计，再由 `SurvivorConfiguration` 读取并验证引用。生成 C# 和 bytes 不手改。
- 行为类型是代码支持的有限操作集合；策划可通过数据组合已有操作、为新来源绑定效果及调数值。新增一种行为算法仍需增加一次运行时代码实现。
- 强化卡文案继续使用现有 UI 布局；`SurvivorUpgradeBoxCtrl` 按效果 ID／本地化键查询展示，保持现有视觉资产不变。新增徽标或表现资源不在本次范围。

### 迁移顺序与行为保持

1. 建立效果定义和来源关联配置，并接入 Luban 运行时定义、引用校验和正式生成链。
2. 注册独立 `SurvivorStatusEffectSystem`，由 `SurvivorSystem.TickFrame` 在原元素推进位置驱动；将 `SurvivorEnemyRuntime` 中的燃烧、冰冻和附魔状态字典迁到该系统。
3. 将步枪命中快照改为配置驱动的效果请求；弹丸仍在发射时捕获效果值，后续升级不改写在途弹。
4. 将敌人附魔光环改为按来源配置施加同一效果 API；敌人范围、间隔和来源判定沿用当前规则。
5. 移除旧的效果专用数值字段及 `Fire`／`Frost`／附魔分支，改由统一状态 API 和配置驱动展示。

验收保持当前语义：燃烧续时且保留小数伤害、强度不被弱命中覆盖；冰冻续时且采用较强减速；附魔层数／护盾上限、生命增量补血和护盾吸收规则不变；死亡、Stop、重开时清除对应目标状态。区域减速与燃烧仍按区域覆盖规则执行。不得产生第二条生命值或死亡写入路径。

## 目标

1. 保留 Survivor 当前玩家流程、局内规则、金币账本与角色商店行为。
2. 先完成已确认的高收益低风险优化：经验与金币拾取循环复用 ID 缓冲区，减少掉落物存在时的逐帧数组分配。
3. 逐步降低 `SurvivorSystem` 内部状态耦合；只在状态所有权和使用边界清晰时增加真正独立的 QFramework System。
4. 战斗运行期间维持单一帧编排者，明确敌人、武器、拾取、任务和结算的推进次序。
5. 将燃烧、冰冻和敌人附魔等目标状态归入独立状态效果 System，并通过来源关联配置供武器和敌人复用。

## 约束

- 不改变当前本地存档格式、旧数据兼容行为、敌人和升级规则、掉落数值及场景进出语义。
- 不新增基地、远征、局外奖励或新的成长钱包。
- 不把每个 partial 文件一对一转换成 `AbstractSystem`。
- 运行模块由 `SurvivorSystem` 持有和调用，不自行向 `LifeCycle` 注册帧回调。
- `SurvivorSceneFlowSystem` 继续拥有异步开局、退出、取消及场景回滚流程。
- 允许新增状态效果配置及对应运行时读取；卡片沿用现有 UI 外观，不改动态资源、Prefab 或场景；不打包或执行 Player Build。

## 初次审计基线（2026-12-06，拆分实施前）

- `System/Survivor` 下有 17 个 `SurvivorSystem*.cs` 源码文件，共约 2,137 行；这些文件声明同一个 `SurvivorSystem` partial 类型。
- `Game.RegisterSystems` 只注册一个 `SurvivorSystem`。其 `OnInit` 将唯一的 `Tick` 注册给共享 `LifeCycle`。
- `TickFrame` 按固定顺序推进移动、刷怪、敌人及状态效果、空间索引、武器与投射物、拾取、恢复、任务和结算。击杀会联动敌人、元素、经验掉落、金币掉落与表现。
- `Stop` 统一清理多个玩法状态。敌人、武器、Mission、Gold 等 partial 通过同一个私有 `Model`、配置、敌人字典、视图端口与身份序号互相调用。
- `SurvivorModel` 同时暴露本局字段和钱包／角色选择字段；`SurvivorGoldFileStore` 同时承载金币账本与已购买／已选角色数据。
- `SurvivorSceneFlowSystem`、`SurvivorNavigation`、`SurvivorEnemySpatialIndex` 已独立于战斗主 System，说明适合独立的生命周期或算法可单独拥有边界。
- 经验与金币拾取当前分别在活动帧中调用 `ToArray()`，以便遍历时移除字典条目；权威配置将掉落数限制为 80。

## 推荐结构

```mermaid
flowchart TD
    Game --> Flow[SurvivorSceneFlowSystem<br/>场景事务]
    Game --> Economy[SurvivorEconomySystem<br/>钱包与角色商店]
    Game --> Combat[SurvivorSystem<br/>本局状态与帧编排]
    Game --> Effects[SurvivorStatusEffectSystem<br/>目标状态生命周期]
    Combat --> Enemy[SurvivorEnemyRuntime<br/>敌人、尸潮与空间索引]
    Combat --> Weapon[SurvivorWeaponRuntime<br/>射击、投射物与命中快照]
    Combat --> Pickup[SurvivorPickupRuntime<br/>经验与金币地面物]
    Combat --> Mission[现有任务逻辑<br/>先保留]
    Combat -->|固定战斗阶段 Tick| Effects
    Weapon -->|配置的命中效果| Effects
    Enemy -->|配置的光环效果| Effects
    Effects -->|伤害请求、属性快照、护盾吸收| Enemy
    Economy --> Store[SurvivorGoldFileStore]
    Pickup --> Economy
```

### QFramework System 边界

| 所有者 | 职责 | 更新方式 |
| --- | --- | --- |
| `SurvivorSceneFlowSystem` | 地图异步加载、战场准备、退出、重开与失败回滚 | 现有异步入口；不推进战斗帧 |
| `SurvivorEconomySystem` | 金币余额、角色商品目录、购买、选择，以及金币局令牌和领取落盘事务 | 命令式 API；不注册独立逐帧更新 |
| `SurvivorSystem` | 本局生命周期、战斗状态和唯一的 `TickFrame` 阶段顺序 | 唯一 Survivor 战斗帧回调 |
| `SurvivorStatusEffectSystem` | Survivor 目标状态实例、叠加、计时、过期和效果快照 | 由 `SurvivorSystem.TickFrame` 在固定阶段显式推进；不独立注册帧回调 |

### 战斗运行模块

- `SurvivorEnemyRuntime`：拥有敌人实体、尸潮调度、导航缓存、空间索引、爬出和特殊敌人行为；目标状态由 `SurvivorStatusEffectSystem` 拥有。
- `SurvivorWeaponRuntime`：拥有步枪弹药、modifier 子弹、无人机、燃烧弹、粘液瓶及支援武器状态，并保留发射时的效果应用快照；目标状态由 `SurvivorStatusEffectSystem` 拥有。
- `SurvivorPickupRuntime`：接管经验／金币地面物、拾取候选和对应的表现调用；金币持久化通过 `SurvivorEconomySystem` 执行。
- Mission 与恢复先保留现有边界，待前述模块稳定后再根据调用图决定是否拆分。

这些运行模块不自行注册 `LifeCycle` 回调，也不改变当前单一帧驱动。`SurvivorSystem.TickFrame` 仍在原阶段调用运行模块，并显式推进独立的状态效果 System，避免执行次序依赖多个回调的注册顺序。

## 状态所有权与数据流

1. `SurvivorEconomySystem` 成为 `SurvivorModel.GoldBalance` 和 `SelectedCharacter` 的唯一写入者，并拥有 `SurvivorGoldFileStore` 与相关事务序号。
2. `SurvivorSystem` 继续拥有本局战斗字段，包括运行时生命、升级、结算、`RunCharacter` 和 `RunGold`；读取角色选择并请求经济 System 做有效性检查。
3. `SurvivorPickupRuntime` 在原 `TickFrame` 顺序处理经验与金币。经验入账仍发生在当前拾取阶段；金币只有账本写入成功后才移除并反馈。写入失败继续保留掉落、限频提示并冷却重试。
4. 敌人击杀仍由战斗权威结算；武器模块通过窄查询／伤害 API 与敌人模块交互，掉落通过明确的击杀快照或受控回调交给拾取模块。
5. 不创建一个暴露所有模型、配置、字典与端口的通用上下文对象。每次提取只增加满足该边界所需的最小输入和输出。
6. `SurvivorStatusEffectSystem` 是目标状态与堆叠规则的唯一所有者；效果来源使用稳定 ID 提交请求，敌人运行时只负责消费效果快照、调用既有伤害事务和投影实体属性。

## 当前实施基线（2026-12-09）

- 经验／金币缓冲复用、`SurvivorEconomySystem`，以及拾取、敌人和武器运行模块均已完成；唯一战斗帧仍由 `SurvivorSystem` 编排。
- 状态效果仍未拆分：`SurvivorEnemyRuntime` 保存元素状态和附魔状态；`SurvivorSystem` 的元素／附魔分部执行施加、计时和属性修改；步枪命中快照使用 Fire/Frost 专用字段及分支。
- 燃烧／冰冻的卡片数值仍在 `survivor_upgrade.csv`；敌人附魔数值仍在 `survivor_enemy.csv`。这些是本次迁移源，运行时代码尚未变化。

## 原拆分迁移顺序（2026-12-06 计划；阶段已实施）

### 阶段 0：拾取快照优化

- 在经验和金币循环分别维护可复用的整数 ID 缓冲区。
- 先复制键，再按原字典顺序读取值、执行副作用与移除。
- `Stop` 清空缓冲区内容并保留其容量；金币失败时仍按现有逻辑立即停止当帧处理。

### 阶段 1：经济 System

- 新增 `SurvivorEconomySystem`，并在 `Game.RegisterSystems` 中注册。
- 迁移角色商店读取、购买、选择／恢复，以及金币账本和本局金币领取事务。
- 将 `MainMenuShopUICtrl`、`SurvivorEntryUICtrl`、`SurvivorSceneFlowSystem` 与战斗开局／拾取改为调用唯一的经济 API。
- 将 `GoldBalance` 与 `SelectedCharacter` 的写入收敛到经济 System；不迁移或改写已存在的玩家文件。

### 阶段 2：拾取运行模块

- 把经验、金币地面物集合和拾取循环迁入 `SurvivorPickupRuntime`。
- 由 `SurvivorSystem.TickFrame` 在现有阶段调用，保留全局回收时机、距离判定、金币重试及表现顺序。

### 阶段 3：敌人与武器运行模块

- 先迁移敌人及尸潮状态，定义武器所需的最小目标查询和伤害入口。
- 再迁移武器与投射物状态，确保死亡、经验／金币掉落和敌人移除仍通过唯一权威路径提交。
- 每个模块单独迁移、核对调用者和消费者，再决定是否继续；不预先承诺迁移所有 partial。

## 验收与风险控制

- 两个拾取循环不再逐帧调用 `ToArray()`；预热后 ID 缓冲区容量复用。
- 经验、金币入账和失败重试语义保持不变；金币本地文件格式不变。
- `Game` 中新增的经济 System 只拥有账本／选角状态；同一状态不得由两个 System 写入。
- Survivor 战斗仍由一个帧回调推进，阶段顺序和暂停、退出、重开行为保持不变。
- 迁移阶段覆盖选角与购买、开局与重开、金币成功拾取、金币落盘失败重试、暂停、结算及返回菜单。
- 测试仅使用真实具名短 `testClass` 或完整 `testMethod` 过滤，声明最大数量且 `includePassingTests=true`；不运行完整套件或无效过滤回退。
- Unity MCP 当前不可用，无法读取编辑器 Console／场景或提供实机 Profiler 数据；源码侧的数组复用不能被描述为已测得帧耗或 GC 改善。

## 明确排除

- 不拆出独立敌人／武器 `AbstractSystem`；本次新增独立状态效果 System 属于确认的状态所有权边界。
- 不修改任务、恢复、地图流、非状态效果战斗数值、YooAsset 收集、Prefab、场景或正式表现资源。
- 不移除历史 partial 文件或实施历史目录迁移；文件移动／改名另作审阅。
