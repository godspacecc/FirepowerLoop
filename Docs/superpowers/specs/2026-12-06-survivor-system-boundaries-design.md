# Survivor 系统边界与渐进拆分设计

**设计日期：** 2026-12-06

**状态：** 用户已确认结构方向；实现范围与实施计划待书面审阅。

## 目标

1. 保留 Survivor 当前玩家流程、局内规则、金币账本与角色商店行为。
2. 先完成已确认的高收益低风险优化：经验与金币拾取循环复用 ID 缓冲区，减少掉落物存在时的逐帧数组分配。
3. 逐步降低 `SurvivorSystem` 内部状态耦合；只在状态所有权和使用边界清晰时增加真正独立的 QFramework System。
4. 战斗运行期间维持单一帧编排者，明确敌人、武器、拾取、任务和结算的推进次序。

## 约束

- 不改变当前本地存档格式、旧数据兼容行为、敌人和升级规则、掉落数值及场景进出语义。
- 不新增基地、远征、局外奖励或新的成长钱包。
- 不把每个 partial 文件一对一转换成 `AbstractSystem`。
- 运行模块由 `SurvivorSystem` 持有和调用，不自行向 `LifeCycle` 注册帧回调。
- `SurvivorSceneFlowSystem` 继续拥有异步开局、退出、取消及场景回滚流程。
- 无 UI 外观、配置表、动态资源、Prefab 或场景改动；不打包或执行 Player Build。

## 当前实现证据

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
    Combat --> Enemy[SurvivorEnemyRuntime<br/>敌人、尸潮与空间索引]
    Combat --> Weapon[SurvivorWeaponRuntime<br/>射击、投射物与武器效果]
    Combat --> Pickup[SurvivorPickupRuntime<br/>经验与金币地面物]
    Combat --> Mission[现有任务逻辑<br/>先保留]
    Economy --> Store[SurvivorGoldFileStore]
    Pickup --> Economy
```

### QFramework System 边界

| 所有者 | 职责 | 更新方式 |
| --- | --- | --- |
| `SurvivorSceneFlowSystem` | 地图异步加载、战场准备、退出、重开与失败回滚 | 现有异步入口；不推进战斗帧 |
| `SurvivorEconomySystem` | 金币余额、角色商品目录、购买、选择，以及金币局令牌和领取落盘事务 | 命令式 API；不注册独立逐帧更新 |
| `SurvivorSystem` | 本局生命周期、战斗状态和唯一的 `TickFrame` 阶段顺序 | 唯一 Survivor 战斗帧回调 |

### 战斗运行模块

- `SurvivorEnemyRuntime`：逐步接管敌人状态、尸潮调度、导航缓存、空间索引、爬出、附魔、元素和特殊敌人状态。
- `SurvivorWeaponRuntime`：逐步接管步枪弹药、 modifier 子弹、无人机、燃烧弹、粘液瓶及支援武器状态。
- `SurvivorPickupRuntime`：接管经验／金币地面物、拾取候选和对应的表现调用；金币持久化通过 `SurvivorEconomySystem` 执行。
- Mission 与恢复先保留现有边界，待前述模块稳定后再根据调用图决定是否拆分。

这些模块不是 QFramework System；它们不自行注册 `LifeCycle` 回调，也不改变当前单一帧驱动。`SurvivorSystem.TickFrame` 仍在原阶段调用模块，避免执行次序依赖多个回调的注册顺序。

## 状态所有权与数据流

1. `SurvivorEconomySystem` 成为 `SurvivorModel.GoldBalance` 和 `SelectedCharacter` 的唯一写入者，并拥有 `SurvivorGoldFileStore` 与相关事务序号。
2. `SurvivorSystem` 继续拥有本局战斗字段，包括运行时生命、升级、结算、`RunCharacter` 和 `RunGold`；读取角色选择并请求经济 System 做有效性检查。
3. `SurvivorPickupRuntime` 在原 `TickFrame` 顺序处理经验与金币。经验入账仍发生在当前拾取阶段；金币只有账本写入成功后才移除并反馈。写入失败继续保留掉落、限频提示并冷却重试。
4. 敌人击杀仍由战斗权威结算；武器模块通过窄查询／伤害 API 与敌人模块交互，掉落通过明确的击杀快照或受控回调交给拾取模块。
5. 不创建一个暴露所有模型、配置、字典与端口的通用上下文对象。每次提取只增加满足该边界所需的最小输入和输出。

## 迁移顺序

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

- 不在本轮设计中拆出独立敌人／武器 `AbstractSystem`。
- 不修改任务、恢复、地图流、战斗规则数值、配置权威源、YooAsset 收集或表现资源。
- 不移除历史 partial 文件或实施历史目录迁移；文件移动／改名另作审阅。
