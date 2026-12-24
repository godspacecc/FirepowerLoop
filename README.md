# FirepowerLoop

低多边形风格的俯视角僵尸生存射击游戏。

## 项目流程与系统架构

![FirepowerLoop 项目流程与系统架构](Docs/架构图/firepowerloop-architecture-preview.svg)

这棵树按玩家游玩情景组织。左侧纵向主干表示阶段顺序，右侧横向分支表示参与该阶段的大功能或系统。系统名称使用“中文职责名（实际类名）”，点击类名可以直接进入代码入口。

- 游戏启动（Boot）
  - 资源服务器配置（[ResourceServerPreference](Client/Assets/Boot/Runtime/ResourceServerPreference.cs)）
  - 应用更新流程（[ApkUpdateFlow](Client/Assets/Boot/Runtime/ApkUpdateFlow.cs) / [WindowsUpdateFlow](Client/Assets/Boot/Runtime/WindowsUpdateFlow.cs)）
  - 资源启动与下载（[ResourceBoot](Client/Assets/Boot/Res/ResourceBoot.cs) / [ResourcePlayMode](Client/Assets/Boot/Res/ResourcePlayMode.cs)）
  - 场景加载交接（[ResourceSceneLoader](Client/Assets/Boot/Res/ResourceSceneLoader.cs)）
  - 资源版本激活（[ResourceVersionActivation](Client/Assets/Boot/Res/ResourceVersionActivation.cs)）
  - 启动失败恢复（[BootFailure](Client/Assets/Boot/Runtime/BootFailure.cs)）
  - 启动诊断与日志（[BootDiagnosticUpload](Client/Assets/Boot/Runtime/BootDiagnosticUpload.cs) / [BootErrorLogStore](Client/Assets/Boot/Runtime/BootErrorLogStore.cs)）
- 游戏大厅
  - 资源更新（[ResourceUpdateSystem](Client/Assets/Game/Scripts/System/ResourceUpdate/ResourceUpdateSystem.cs)）
- 游戏设置
  - 通用设置（[SettingsSystem](Client/Assets/Game/Scripts/System/Settings/SettingsSystem.cs)）
  - 音频设置（[AudioSystem](Client/Assets/Game/Scripts/System/Audio/AudioSystem.cs)）
  - 操作设置（[HotKeySystem](Client/Assets/Game/Scripts/System/Input/HotKeySystem.cs) / [MobileInputSystem](Client/Assets/Game/Scripts/System/Player/MobileInputSystem.cs)）
  - 网络设置（[NetworkConfigProvider](Client/Assets/Game/Scripts/Utility/Network/Adapter/NetworkConfigProvider.cs) / [ResourceServerConfigProvider](Client/Assets/Game/Scripts/Utility/ResourceUpdate/ResourceServerConfigProvider.cs)）
- 游戏商店
  - 角色商店（[SurvivorEconomySystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorEconomySystem.cs)）
- 游戏联机
  - 网络运行时（[NetworkRuntime](Client/Assets/Game/Scripts/Utility/Network/Adapter/NetworkRuntime.cs)）
  - 账号系统（[OnlineAccountSystem](Client/Assets/Game/Scripts/System/Online/OnlineAccountSystem.cs)）
  - 房间系统（[OnlineRoomSystem](Client/Assets/Game/Scripts/System/Online/OnlineRoomSystem.cs)）
  - 房间聊天（[OnlineRoomChatSystem](Client/Assets/Game/Scripts/System/Online/OnlineRoomChatSystem.cs)）
- 游戏准备
  - 角色选择与拥有校验（[SurvivorEconomySystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorEconomySystem.cs)）
  - 对局准入与配置校验（[SurvivorSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorSystem.cs)）
- 游戏加载
  - 玩法资源准备（[OptionalGameplayResourceSystem](Client/Assets/Game/Scripts/System/ResourceUpdate/OptionalGameplayResourceSystem.cs)）
  - 地图加载（[MapSceneSystem](Client/Assets/Game/Scripts/System/Map/MapSceneSystem.cs)）
  - 战斗表现预热（[SurvivorSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorSystem.cs)）
  - 加载流程编排（[SurvivorSceneFlowSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorSceneFlowSystem.cs)）
- 游戏场景
  - 场景环境（[SurvivorArenaPresentationController](Client/Assets/Game/Scripts/Controller/Survivor/SurvivorArenaPresentationController.cs)）
  - 昼夜效果（[DayNightView](Client/Assets/Game/Scripts/Controller/View/Environment/DayNightView.cs) / [SurvivorDayNightRules](Client/Assets/Game/Scripts/Utility/Arcade/SurvivorDayNightRules.cs)）
  - 战斗表现组合（[SurvivorCombatViewController](Client/Assets/Game/Scripts/Controller/Survivor/SurvivorCombatViewController.cs)）
- 游戏战斗
  - 对局编排（[SurvivorSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorSystem.cs)）
  - 玩家战斗（[SurvivorPlayerSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorPlayerSystem.cs)）
  - 武器与弹药（[SurvivorWeaponSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorWeaponSystem.cs) / [SurvivorMagazineSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorMagazineSystem.cs)）
  - 投掷物与支援（[SurvivorThrowableSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorThrowableSystem.cs) / [SurvivorSupportWeaponSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorSupportWeaponSystem.cs) / [SurvivorDroneSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorDroneSystem.cs)）
  - 状态与改装（[SurvivorStatusEffectSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorStatusEffectSystem.cs) / [SurvivorWeaponModifierSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorWeaponModifierSystem.cs)）
- 升级强化
  - 强化候选（[SurvivorDraftSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorDraftSystem.cs)）
  - 玩家强化（[SurvivorUpgradeSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorUpgradeSystem.cs)）
  - 武器强化（[SurvivorWeaponUpgradeSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorWeaponUpgradeSystem.cs)）
  - 武器改装（[SurvivorWeaponModifierSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorWeaponModifierSystem.cs)）
- 游戏敌人
  - 敌群编排（[SurvivorHordeSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorHordeSystem.cs)）
  - 敌人逻辑（[SurvivorEnemySystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorEnemySystem.cs)）
  - 敌人入场（[SurvivorEnemyEntrySystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorEnemyEntrySystem.cs)）
  - 敌人能力（[SurvivorEnemyAbilitySystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorEnemyAbilitySystem.cs)）
  - 敌人光环（[SurvivorEnemyAuraSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorEnemyAuraSystem.cs)）
- 战斗奖励
  - 掉落与拾取（[SurvivorPickupSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorPickupSystem.cs)）
  - 局内金币与奖励入账（[SurvivorEconomySystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorEconomySystem.cs)）
- 游戏结算
  - 结果生成与保存（[SurvivorSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorSystem.cs) / [SurvivorRecoverySystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorRecoverySystem.cs)）
  - 退出与重开流程（[SurvivorSceneFlowSystem](Client/Assets/Game/Scripts/System/Survivor/SurvivorSceneFlowSystem.cs)）

系统代码入口与现有资料统一收录在[系统架构索引](Docs/01-知识库-当前项目/系统架构索引.md)。该索引会在后续补充独立的系统设计页。

## 当前可玩内容

从主菜单开始游戏后，玩家选择角色并进入农场。角色自动攻击敌人，玩家在战斗中移动收集掉落；经验用于升级并选择本局强化，金币用于本局内的奖励与经济规则。生命耗尽后进入结算，可以再来一局或返回主菜单。

## 开发与启动

- **运行客户端：**用 Unity Hub 打开 `Client`，打开 `Assets/Game/Scenes/Boot.unity`，点击 Play。
- **客户端代码：**主要位于 `Client/Assets/Game/Scripts`；Unity 编辑器工具位于 `Client/Assets/Editor`。
- **玩法和地图资料：**实施进度见[执行总清单](Docs/02-生产计划/执行总清单.md)，地图内容见[关卡配置目录](Docs/01-知识库-当前项目/关卡配置/README.md)。
- **修改游戏配置：**配置源在 `Config/Defines` 和 `Config/DataCsv`。修改后运行 `Config/gen.bat`，生成客户端和服务端配置；不要直接修改生成文件。
- **修改通信协议：**协议源在 `Config/Proto`，使用 `Tools/gen-protocol.ps1` 生成对应代码。
- **本地服务端：**服务端工程位于 `Server/GameServer`。在 Unity 菜单 `Tools/游戏服务器/启动本地联机服务器` 启动本地服务。
- **构建和发布资源：**用 `Tools/打包/资源/生成资源包` 构建资源；PC 和 Android 资源服务的生成、更新、启动入口分别位于 `Tools/服务器/PC` 和 `Tools/服务器/Android`。

## 技术与工程能力

客户端基于 Unity 和 C#，使用 QFramework 组织模块。资源通过 YooAsset 构建和管理，配置由 Luban 统一生成，协议由 `Config/Proto` 维护并通过脚本生成。项目使用 HybridCLR 支持热更新，并提供 Unity 编辑器工具处理资源构建、资源服发布及 PC／Android 构建。

- **框架分层：**按 Model/System/Controller/View 分层：Model 持有业务状态，System 负责规则与状态变更，Controller 衔接用户输入和界面。Command 表达业务请求，由对应 System 执行；System 完成状态变更后发布 Event，供其他模块订阅。Utility 封装可复用的通用能力和基础设施适配，不持有业务流程。
- **UI：**`BaseUICtrl` 管理 View 实例及其生命周期，业务层不直接依赖 Prefab 或控件。界面按 `UIRoot` 的层级统一挂载。
- **红点：**红点状态不由业务代码直接写入，而是从业务 Model 推导。状态变更沿“业务事件 → 规则模块计算 → `RedPointSystem` 刷新与聚合 → UI 订阅呈现”流动。
- **联机基础：**客户端通过 TCP 连接 GameGate，由 `NetworkRuntime` 在主线程处理 RPC 和服务端推送；协议从 `Config/Proto` 生成。服务端以 Account/Player Actor 管理注册、登录、玩家 ID 和会话世代，账号数据持久化到 MongoDB。房间由 Room Directory 分配房间码，Room Actor 权威维护成员、房主及连接状态，并支持断线宽限期内恢复。

## 分支说明

- **`main`：**当前开发与发布主线，维护幸存者玩法及可复用的联机基础。
- **`origin/codex/deferred-game-modes`：**保留旧单人闯关、经典挑战及进入房间后的双人战斗实现，供后续查阅或复用；这些玩法不属于当前主线。

`origin/codex/deferred-game-modes` 作为旧玩法存档分支保留，分支内容停留在较早的开发阶段，不会自动同步 `main` 后续的幸存者更新和清理。当前项目状态以 `main` 为准。
