# FirepowerLoop

低多边形风格的俯视角僵尸生存射击游戏。

## 项目流程与系统架构

![FirepowerLoop 项目流程与系统架构](Docs/架构图/firepowerloop-architecture-preview.svg)

**[按游戏流程查阅系统知识库](Docs/01-知识库-当前项目/系统架构索引.md)** · 点击中文功能名查看设计说明，点击英文类型名打开源码。

## 当前可玩内容

从主菜单选择「新游戏」后，可选择街机幸存者或据点防守，再进入选角。

- **街机幸存者**。在农场移动并收集掉落，角色自动攻击敌人。获得经验后可升级并选择本局强化，生命耗尽后进入结算。
- **据点防守**。抵御敌人波次，采集物资，在建造点建造和升级设施。有可读取的防守存档时，可从主菜单继续。

## 开发与启动

- **运行客户端：**用 Unity Hub 打开 `Client`，打开 `Assets/Game/Scenes/Boot.unity`，点击 Play。
- **客户端代码：**主要位于 `Client/Assets/Game/Scripts`；Unity 编辑器工具位于 `Client/Assets/Editor`。
- **玩法和地图资料：**玩法和实现说明见[项目知识库](Docs/01-知识库-当前项目/README.md)，地图内容见[关卡配置目录](Docs/01-知识库-当前项目/关卡配置/README.md)。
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

- **`main`：**当前开发与发布主线，维护街机幸存者、据点防守及可复用的联机基础。
- **`origin/codex/deferred-game-modes`：**保留旧单人闯关、经典挑战及进入房间后的双人战斗实现，供后续查阅或复用；这些玩法不属于当前主线。

`origin/codex/deferred-game-modes` 作为旧玩法存档分支保留，分支内容停留在较早的开发阶段，不会自动同步 `main` 后续的幸存者更新和清理。当前项目状态以 `main` 为准。
