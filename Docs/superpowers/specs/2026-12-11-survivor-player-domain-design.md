# Survivor 玩家与恢复领域拆分设计

**设计日期：** 2026-12-11

**状态：** 用户于 2026-12-11 确认直接实施；拆分及静态整合检查已完成。

## 目标

将 Survivor 战斗中的玩家状态和行为从 SurvivorSystem 拆到明确的 QFramework Player System/Model；将回血规则与计时拆为 Recovery System/Model；把状态效果和拾取阶段薄转发收回现有领域 System。SurvivorSystem 继续是本局协调者和唯一战斗帧入口。

成功后可以在不阅读 SurvivorSystem 内部实现的情况下，分别定位玩家移动/受伤/生命、恢复规则、状态效果推进和拾取流程的所有者。所有新业务状态都归已注册的 QFramework Model/System，不引入未注册 Runtime 状态容器或第二个帧回调。

## 已核实的现状

- 通用 PlayerModel 只保存稳定的本地 UnitId；PlayerCameraSystem 负责相机生命周期。项目目前没有 SurvivorPlayerSystem 或 SurvivorPlayerModel，不能将这些通用类型误认为 Survivor 战斗玩家模块。
- SurvivorModel 同时保存本局状态、玩家生命/最大生命、位置/朝向/受击保护时钟，以及给 HUD 使用的只读快照。
- SurvivorSystem 持有 PlayerInputCtrl、玩家位置解析、视距/能见度查询、受伤入口、恢复规则，并注册唯一 LifeCycle 更新；武器、敌人和其他领域 System 通过其少量玩家查询/命令或直接访问 SurvivorModel 的玩家字段。
- SurvivorSystem.Elements.cs 只转调 StatusEffectSystem.Tick；Gold.cs 主要把 PickupSystem 的结果映射到全局 LastError/浮动提示；Recovery.cs 包含独立的恢复计时、回血规则、受伤通知和强化详情查询。
- PlayerInputCtrl 是现有 Controller 层输入采集器，同时承载移动、瞄准、攻击及移动端输入；本次保留它及当前输入门控，不复制输入绑定，也不把它误作玩家规则所有者。

## 推荐层级

### SurvivorPlayerSystem + SurvivorPlayerModel

SurvivorPlayerModel 保存战斗玩家的权威生命值、最大生命值、位置、朝向和受击保护时钟。SurvivorPlayerSystem 负责玩家移动、场地/障碍位置解析、视距查询、接收伤害、无敌判定、生命增减、生命强化应用和玩家本体表现投影。

SurvivorSystem 继续持有现有 PlayerInputCtrl 的启停生命周期，将移动意图、帧时间以及敌人接触减速系数交给 SurvivorPlayerSystem。这样避免 SurvivorPlayerSystem 反向依赖 SurvivorEnemySystem；输入采集与玩家运动规则也各有清楚归属。武器、敌人、无人机、支援武器和投掷物通过 SurvivorPlayerSystem 的窄查询/命令读取位置、朝向和视距，不能直接读写 SurvivorPlayerModel。

敌人碰撞和敌方能力弹丸造成的玩家伤害，最终都调用 SurvivorPlayerSystem 的统一伤害入口。无敌时钟只由 SurvivorPlayerSystem 推进和写入。升级获得生命上限时，由 SurvivorPlayerSystem 更新当前与最大生命值，保持原先“增加最大生命的差额也加到当前生命”的规则。

### SurvivorRecoverySystem + SurvivorRecoveryModel

SurvivorRecoveryModel 保存连续条件计时、不到一点生命的分数余量和本帧实际受伤标记。SurvivorRecoverySystem 持有 Still、Safe、Always 三类恢复条件、延迟、回血速率和卡片详情查询；它通过 SurvivorPlayerSystem 查询生命/移动状态并提交治疗，通过现有 SurvivorPlayerHurtEvent 判断实际受伤。

SurvivorSystem 在原恢复阶段显式调用 SurvivorRecoverySystem，并在原帧开始位置清理本帧受伤标记。SurvivorRecoverySystem 不注册 LifeCycle.Update。第一次取得恢复强化及 Stop/BeginRun 时仍重置累积；实际扣血打断 Safe，零伤害及被无敌挡下的攻击不打断；Still 移动即重置；恢复不能复活，满血不保留余量。

### SurvivorSystem 与现有功能 System

SurvivorSystem 保留配置/本局生命周期、暂停/结算、出生调度、跨 System 事务、唯一帧阶段顺序、场地表现协调和总体错误发布。它不再保存玩家权威战斗状态或实现移动、碰撞、伤害、回血规则。

SurvivorSystem 对 Controller 暴露组合后的只读 SurvivorHudSnapshot 查询；快照从本局 Model 与 SurvivorPlayerModel 组合，UI Controller 和场景流不直接拼接两个 Model。SurvivorModel 中旧的 Snapshot 读取点统一迁到该 System 查询，保持字段含义和玩家可见 HUD 不变，不新建冗余 HUD Model。

状态效果阶段直接调用已注册的 SurvivorStatusEffectSystem；对敌人的状态伤害仍由状态系统提交给敌人系统，不经过玩家系统。经验/金币实体及规则继续归 SurvivorPickupSystem；金币保存失败的全局 LastError 和浮动提示仍由 SurvivorSystem 统一转发，因为它们也是场景流/结算流程读取的本局错误状态。删除 Elements、Gold、Recovery 三个 SurvivorSystem partial；Gold 的薄错误映射可留在主协调文件中，不单独建 System。

角色商店数据契约文件 SurvivorSystem.Characters.cs 不是 partial 声明，本次不借机移动或更名。

## 数据流与帧顺序

1. SurvivorSystem 读取原有输入和有效帧条件，推进本局时钟；PlayerInputCtrl 仍由它启停和提供移动意图。
2. SurvivorSystem 将玩家移动意图、帧时间以及敌人接触减速系数交给 SurvivorPlayerSystem；玩家位置/视距随后供敌人和武器领域查询。玩家受击时的 HUD 闪烁计时和角色表现由 SurvivorPlayerSystem 在原阶段推进。
3. 保持现有刷怪、状态效果、敌人、敌方弹丸、武器、拾取、恢复及表现阶段相对顺序；SurvivorRecoverySystem 仍在经验拾取之后推进。
4. 敌人接触和敌方能力命中等玩家伤害由 SurvivorPlayerSystem 集中提交；实际生命损失发布现有受伤事件，SurvivorRecoverySystem 据此更新 Safe 状态。对敌人施加的燃烧、冰冻等持续效果仍由 SurvivorStatusEffectSystem 与 SurvivorEnemySystem 协作处理。
5. SurvivorSystem 从本局 Model 与 SurvivorPlayerModel 读取状态生成 HUD 快照，发布 SurvivorChangedEvent；死亡判断读取 SurvivorPlayerSystem 当前生命。

所有 Survivor 功能 System 仍由 SurvivorSystem 显式调用，不按注册顺序更新，也不另行注册 Update。

实施清单见[玩家与恢复领域拆分实施计划](../plans/2026-12-11-survivor-player-domain.md)。

## 保持不变与排除项

- 保持玩家输入绑定、镜头/地图系统、移动速度和障碍解析规则、玩家视觉与 HUD 布局、受伤提示、敌人接触减速、敌方弹丸命中、无敌帧、生命强化、三种恢复行为和本局结算结果。
- 保持当前帧阶段、暂停门、帧时间上限、BeginRun/Stop/Deinit 清理、金币保存失败重试与错误展示。
- 不改 Luban 配置、数值平衡、场景、Prefab、动态资源地址或美术资源；不恢复被移除的旧玩法。
- 更新已有 UI/场景读取代码以使用 SurvivorSystem 的聚合快照；只改数据访问，不改任何视觉布局。
- 迁移既有测试夹具对字段/快照所有者的引用以保持源码一致；不新增测试或运行测试，除非用户另行要求测试/验证。

## 方案比较

1. **继续把玩家、回血留在 SurvivorSystem，仅合并 partial 文件：** 改动最小，但系统仍同时拥有帧编排、玩家控制和恢复规则，不能满足可独立修改玩家/恢复功能的目标。
2. **新增 SurvivorPlayerSystem/Model，并将恢复作为独立 System/Model；其余薄阶段转发归回已有 System：** 推荐。玩家和恢复都获得清楚的 QFramework 所有者；帧顺序与现有功能 System 保持不变，不增加 Update 或无必要的功能 System。
3. **把所有玩家功能与恢复合并成一个 SurvivorPlayerSystem：** 类型更少，但将运动/生命控制与可单独调整、关闭的恢复卡机制再次耦合，违背功能可拆改的要求。

## 验收标准

- Game 显式注册 SurvivorPlayerModel/System 和 SurvivorRecoveryModel/System。
- SurvivorModel 不再权威保存玩家 HP、位置、朝向或受击保护计时；这些状态只由 SurvivorPlayerModel 保存，并只由 SurvivorPlayerSystem 修改。
- SurvivorRecoveryModel/System 是恢复累积状态和规则的唯一所有者；伤害、治疗及死亡读取均经 SurvivorPlayerSystem。
- SurvivorSystem 是唯一 LifeCycle 更新注册者；状态效果、拾取、恢复和玩家移动仍按既有帧次序显式推进。
- SurvivorSystem.Elements.cs、SurvivorSystem.Gold.cs、SurvivorSystem.Recovery.cs 删除；SurvivorSystem 主类不再声明 partial。
- 现有 UI/场景快照读取保持字段语义，HUD 外观不变；敌人/武器/状态效果行为、暂停、Stop、开局重置和结算语义不变。
- 本次不新增或运行自动化测试，不运行 Player Build；变更完成后只报告实际执行的静态审查与 Unity 检查，不夸大未做的运行验证。
