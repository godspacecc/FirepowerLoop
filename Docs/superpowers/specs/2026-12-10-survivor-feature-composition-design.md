# Survivor 武器与敌人功能组合化设计

**设计日期：** 2026-12-10  
**状态：** 用户已授权实施，并确认组合优于继承；目标是功能可独立修改、停用或删除，尽量不再用 `partial` 拼接大 System。

## 目标与边界

把 `SurvivorWeaponSystem` 和 `SurvivorEnemySystem` 中拥有独立状态、规则和生命周期的可选功能迁成注册的 QFramework `System + Model`。核心 System 保留共享战斗能力和稳定 API；`SurvivorSystem` 仍是唯一帧编排者，按当前顺序显式调用各 System。

本次只清理 `SurvivorWeaponSystem` 与 `SurvivorEnemySystem` 的 `partial`。`SurvivorSystem` 及其他已有 partial 不在范围。边界按可独立启停的功能确定，不按文件数量机械搬移；不引入继承体系、隐藏 Runtime 状态容器或通用可变 Context。

## 当前事实与要求

- 弹匣、步枪投射物改装、无人机、投掷物和支援空袭各有不同状态边界，目前共享 `SurvivorWeaponModel`，并由 `SurvivorWeaponSystem` 的 partial 共同修改。
- 敌人实体核心、尸潮/远近场激活、爬出地面、特殊敌人攻击、敌人光环分别有不同状态边界，目前共享 `SurvivorEnemyModel`，并由 `SurvivorEnemySystem` 的 partial 共同修改。
- 弹药状态还放在 `SurvivorModel`；`SurvivorSystem` 启停、帧更新、HUD 快照和强化展示会访问武器功能。
- 用户要求可单独调整/删除任一功能并采用组合；数值、命中/死亡顺序、暂停、重开和表现保持不变。

## 推荐 QFramework 结构

```mermaid
flowchart TD
    Game[Game 注册 Models 与 Systems]
    Battle[SurvivorSystem<br/>唯一帧编排与本局生命周期]
    Weapon[SurvivorWeaponSystem<br/>步枪与共用弹丸 API]
    Magazine[SurvivorMagazineSystem + Model]
    Modifier[SurvivorWeaponModifierSystem + Model]
    Drone[SurvivorDroneSystem + Model]
    Throwable[SurvivorThrowableSystem + Model<br/>Molotov、SlimeBottle 按类型隔离状态]
    Support[SurvivorSupportWeaponSystem + Model]
    Enemy[SurvivorEnemySystem + Model<br/>实体、生命、移动、查询]
    Horde[SurvivorHordeSystem + Model]
    Entry[SurvivorEnemyEntrySystem + Model]
    Special[SurvivorSpecialEnemySystem + Model]
    Aura[SurvivorEnemyAuraSystem + Model]
    Effect[SurvivorStatusEffectSystem + Model]
    Game --> Battle
    Game --> Weapon
    Game --> Magazine
    Game --> Modifier
    Game --> Drone
    Game --> Throwable
    Game --> Support
    Game --> Enemy
    Game --> Horde
    Game --> Entry
    Game --> Special
    Game --> Aura
    Game --> Effect
    Battle -->|显式 BeginRun / Tick / Stop| Weapon
    Battle -->|显式 BeginRun / Tick / Stop| Magazine
    Battle -->|按原阶段顺序显式调用| Modifier
    Battle -->|按原阶段顺序显式调用| Drone
    Battle -->|按原阶段顺序显式调用| Throwable
    Battle -->|按原阶段顺序显式调用| Support
    Battle -->|固定敌人阶段| Enemy
    Battle -->|刷怪/表现阶段| Horde
    Battle -->|出生/命中查询| Entry
    Battle -->|敌方行为阶段| Special
    Battle -->|光环触发阶段| Aura
    Weapon -->|扣弹 API| Magazine
    Weapon -->|发射/命中快照| Modifier
    Weapon --> Enemy
    Drone --> Enemy
    Throwable --> Enemy
    Support --> Enemy
    Horde --> Enemy
    Special --> Enemy
    Aura --> Enemy
    Aura --> Effect
    Enemy --> Entry
```

### System 所有权

| System | 职责 | 移除时仍保留 |
|---|---|---|
| `SurvivorWeaponSystem` | 步枪目标选择、射击节奏、基础弹丸与共用视线/墙体规则 | 其他武器仍可运行 |
| `SurvivorMagazineSystem` | 弹量、容量、扣弹、自动换弹、弹匣强化展示快照 | 无弹匣时由组合入口选择无弹药限制策略 |
| `SurvivorWeaponModifierSystem` | 步枪齐射/分裂/爆炸及命中状态载荷快照 | 基础步枪射击与其他状态来源 |
| `SurvivorDroneSystem` | 无人机跟随、索敌、射击及喷火升级行为 | 其他武器与敌人核心 |
| `SurvivorThrowableSystem` | 共用投掷索敌、弹道和区域生命周期；Molotov/SlimeBottle 的状态按武器类型隔离，效果按数据/处理规则区分 | 其他武器与敌人核心；移除单个投掷物只清理其配置与对应效果 |
| `SurvivorSupportWeaponSystem` | 支援空袭的独立锁定、预警、爆炸与冷却 | 其他武器与敌人核心 |
| `SurvivorEnemySystem` | 敌人实体、生命/死亡事务、导航移动和稳定 ID 查询 | 不含尸潮、爬出、特殊攻击、光环 |
| `SurvivorHordeSystem` | 尸潮波次、激活/休眠和近远场表现调度 | 可关闭尸潮并由编排层选择常规刷怪 |
| `SurvivorEnemyEntrySystem` | 爬出生成状态、身体命中采样与可瞄准判断 | 普通出生/身体碰撞路径 |
| `SurvivorSpecialEnemySystem` | 特殊 AI、原生盾、敌方弹丸和爆炸 | 普通敌人仍运行 |
| `SurvivorEnemyAuraSystem` | 配置驱动的光环脉冲与效果施加请求 | 状态效果 System 仍服务其他来源 |
| `SurvivorStatusEffectSystem` | 燃烧、冰冻、效果盾等状态实例与规则 | 其他状态来源与效果 |

有权威运行状态的独立功能使用专属 `AbstractModel`。不可变配置、快照和纯算法继续放在现有配置/Utility 约定中，不为无状态小函数新建 System。

## 强化与配置边界（2026-12-11）

强化卡的显示可共享一个稳定 `CardId` 投影；抽卡规则与效果等级必须由不同领域持有：

| QFramework 所有者 | 负责内容 |
|---|---|
| `SurvivorDraftSystem + SurvivorDraftModel` | 候选生成、权重、抽卡互斥组、刷新次数、候选版本和提交时序；不持有任何强化等级 |
| `SurvivorUpgradeSystem + SurvivorUpgradeModel` | 玩家属性/恢复/拾取类强化等级与效果汇总 |
| `SurvivorWeaponUpgradeSystem + SurvivorWeaponUpgradeModel` | 武器改装等级、互斥和武器专属参数；配置显式指定 `TargetWeapon` |
| `SurvivorWeaponSystem + SurvivorWeaponModel` | 独占武器槽、装备等级、槽位数量和装备查询；武器强化 System 不拥有槽位 |
| `SurvivorEnemyAbilitySystem + SurvivorEnemyAbilityModel` | 敌人特殊攻击、敌弹、爆炸和原生盾行为状态 |

策划配置源按责任拆表：`survivor_player_upgrade.csv`、`survivor_weapon_upgrade.csv`、`survivor_weapon.csv`、`survivor_draft_option.csv` 和 `survivor_enemy_ability.csv`。`survivor_enemy.csv` 只描述敌池身份、解锁、倍率与选敌参数；敌人能力表用相同敌池条目 ID 关联，不再把能力参数塞入敌人选择行。武器强化行显式配置目标武器；只有该武器已装备且运行时已有对应实现时，候选才可用。将 Drone 设为 RiflePierce 的目标不会自动创造无人机穿透算法，仍须由已有武器改装处理器支持。

`SurvivorConfiguration.Upgrades` 是供抽卡 UI 与兼容入口读取的稳定卡片投影，`SurvivorDraftOption` 决定来源及 CardId；它不代表玩家强化、武器强化和敌人能力回归一个状态所有者。表结构由 `Config/Defines` 与 CSV 权威源维护，通过 `Config/gen.bat` 同步生成客户端和服务端产物。

## 组合与依赖规则

- 新 Models 由 `Game.RegisterModels` 注册，Systems 由 `Game.RegisterSystems` 注册；可选 System 不自行注册 `LifeCycle.RegisterUpdate`。
- `SurvivorSystem` 是唯一战斗更新入口，按当前阶段顺序显式推进模块。
- 跨 System 只传稳定 ID、只读快照、窄查询/命令或领域事件；不得直接读取/写入对方 Model、集合或 View。
- 删除功能时清理该功能的注册与 `SurvivorSystem` 中的生命周期/帧阶段接线；其他功能不需要改内部状态或算法。
- 既有 `SurvivorSystem` UI/强化门面可保留，HUD 读取只读投影，不拥有弹匣状态。
- `SurvivorStatusEffectSystem` 继续独占效果实例生命周期；改装和光环只提交载荷/API 请求。

## 行为兼容与排除项

- 保持帧顺序、目标选择、命中、护盾、死亡/掉落、暂停、Stop、重开及表现。
- 不改平衡、Luban 表/生成文件、Prefab、场景、动态资源地址、视觉或 UI 层级。
- 不改 `SurvivorSystem` 玩家恢复/本局流程 partial；它们不在本次目标内。
- 不新增或运行测试、不执行 Player Build；做静态边界检查、Unity 脚本刷新/Console 增量检查及 `git diff --check`。

## 实施顺序

1. 抽出 Magazine System/Model，移走 `SurvivorModel` 中的弹匣权威状态，保留 HUD 与强化稳定门面。
2. 将 Modifier、Drone、Throwable、Support 状态与行为按可复用机制迁入独立 System/Model；无人机喷火作为无人机升级行为，Molotov/SlimeBottle 共用投掷物运行机制并按武器类型隔离数据；步枪通过窄 API 消费弹药、报告发射/命中。
3. 将 Horde、GroundEntry、SpecialEnemies、Aura 迁入独立 System/Model；Enemy 核心提供窄实体创建/查询/伤害 API。
4. 更新注册与显式帧编排，删除原 Weapon/Enemy partial 源文件和模型中的跨功能状态。
5. 逐条核对依赖和 BeginRun/Stop，确认两个目标类均无 `partial` 和旧成员引用。

## 验收标准

- `SurvivorWeaponSystem`、`SurvivorEnemySystem` 均为非-partial 类；对应旧 partial 代码与 `.meta` 已迁移/清理。
- 可独立删除的有状态功能各有已注册的 QFramework System 与专属 Model；核心 Model 不持有可选功能状态。
- 只有 `SurvivorSystem` 注册战斗更新；帧顺序与当前实现一致。
- 跨系统不直接访问 Model/运行集合；移除功能的接线点限于注册、配置与编排。
- Unity 刷新后记录编译错误相对本次前 Console 基线的增量；`git diff --check` 通过。
- 不声称行为测试或打包通过；本任务未获授权运行测试/构建。
