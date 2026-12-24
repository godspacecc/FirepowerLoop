# FirepowerLoop Codex Notes

## 项目范围与技术基线

- 当前主线只开发街机幸存者玩法及其本局强化，同时保留可复用的联机通信、账号、设置、匹配、房间和聊天。旧单人闯关、经典挑战及进房后的双人战斗保留在 `origin/codex/deferred-game-modes`。不新增基地、远征、局外奖励或成长钱包；不读取、迁移或导入 AnotherDay 的玩家数据。
- Unity 工程位于 `Client`。以 `Client/ProjectSettings/ProjectVersion.txt` 和 `Client/Packages/manifest.json` 为当前版本与依赖事实；目前使用 Unity 2022.3.55f1c1、URP 14.0.11、QFramework、YooAsset、Luban 和 HybridCLR。不要默认更换 Unity、渲染管线、资源管理或运行时 UI 架构；Addressables、DOTS/ECS 或 UI Toolkit 迁移须有明确任务范围。
- 主线代码沿用 QFramework 的 Model/System/Controller/View 职责；现有 UGUI、`BaseUICtrl` 和 `UIRoot` 管理运行时界面。项目技能中的 AnotherDay 历史背景不构成新增搜打撤玩法的授权。

## 操作与数据安全

- Unity 已打开时，先用 Unity MCP 检查场景与 Console，并确认连接的是 `E:\GitHub\FirepowerLoop\Client`。不得默认创建 worktree，不得触发 Unity 打包或 Player Build。
- 测试只能使用真实、非空的短 `testClass` 或完整 `testMethod`；声明范围和最大数量，设置 `includePassingTests=true`。不跑完整套件，也不把无效过滤回退成全量测试。
- Boot 场景的临时脏状态可按测试需要从磁盘重载。不同项目之间不共用 MCP 本地配置、Library、UserSettings、服务器数据或发布目录。
- 除非用户明确要求处理签名，否则不要读取、打印、复制或修改 `.codex/signing/` 中的签名材料。

## 架构与权威数据源

- 配置源位于 `Config/Defines` 和 `Config/DataCsv`；修改后用 `Config/gen.bat` 生成客户端和服务端输出，不手改生成 C# 或 bytes。协议只改 `Config/Proto`，再用 `Tools/gen-protocol.ps1` 生成。手写核心类、函数和字段补中文注释。
- 修改运行时代码时按任务使用 `code-role`；Luban、UI、Prefab 列表或动态资源任务分别使用匹配的 `luban-config`、`unity-ui`、`ui-prefab-authoring`、`resource-load-check` 技能。仅加载当前任务适用的技能。
- 界面是否允许打开由调用方在显示前按业务状态判断；`OnShow` 等回调负责呈现，不先打开再自行隐藏。只在实际可达的入口处理错误路径。

## 资源和视觉

- 在 `Client/Assets` 新增、导入、生成、移动或改名资源前，先读 [Unity 工程资源目录规范](Docs/Unity工程资源目录规范.md)。沿用现有目录职责与命名；新增一级分类、改变职责、归属不明或需要例外时，先确认并更新规范。保留资源及 `.meta`。
- 动态加载资源的新增、替换、移动、改名、地址配置和失败排查，必须使用 `resource-load-check`。验证本次请求地址对应的真实 YooAsset 收集结果、下载标签和预加载链路；分别说明源收集、运行和发布包验证边界，不因此触发构建。
- 候选素材放 `Client/Assets/Art/`，正式美术放 `Client/Assets/Game/Art/`，两者不互相引用。素材查找、导入、来源登记和正式接入按 [美术资源库使用约定](Docs/美术资源库使用约定.md) 与 [美术资源来源总目录](Docs/美术资源来源总目录.md) 执行。预览图、视频、音频、报告和日志按任务说明保存在本地临时目录，不进入 Unity 资源目录。
- 涉及动画、美术或视觉表现的改动，先给用户可查看的预览并说明预计效果；等待明确确认后再制作、修改、替换或接入正式资源。静态效果给图，动态效果给可播放预览。视觉未确认时，可继续独立且已授权的代码工作。
- 代码或功能改动开始前，用玩家能理解的语言说明预计效果。任务范围明确且已授权时，不重复请求技术方案审批；目标、范围或影响仍有实质歧义时，只澄清该处。

## 技能、进度与版本控制

### 技能路由硬门

- 每个任务开始时，先依据用户目标、主要动作和预计触及的文件范围，选择一个首选 Skill；需要时再选择最少的伴随 Skill。不能把“Skill 可用”当成“Skill 已选择”。
- 首选 Skill 的判断优先使用下表。若一个任务命中多个类别，按“产品行为／架构 → Bug 诊断 → 配置或资源 → UI → 运行时代码 → 验证收尾”的顺序确定主 Skill，其余只作为伴随 Skill。
- 在开始任何写入前，必须在进度说明中列出“已选 Skill”和选择理由，并先读取对应 `SKILL.md`。用户无需手动指定 Skill；没有匹配项时使用 `using-project-skills` 判断并说明没有专用 Skill。
- 技能路由只决定工作方法，不代表用户已经授权修改、测试、构建、提交或发布。产品选择和视觉确认仍按本文件执行。

| 任务信号 | 首选 Skill | 常用伴随 Skill |
| --- | --- | --- |
| 新增或改变玩家可见行为、玩法、规则 | `brainstorming` | `code-role`、`writing-plans`、`executing-plans` |
| 需求含未决产品选择或隐藏约束 | `grill-me` | `grilling`、`brainstorming` |
| 复杂架构、跨模块边界或领域建模 | `brainstorming` | `codebase-design`、`domain-modeling`、`writing-plans` |
| Bug、报错、测试失败、非预期行为 | `systematic-debugging` | `diagnosing-bugs`、对应领域 Skill |
| Unity 运行时代码、QFramework、生命周期 | `code-role` | `verification-before-completion` |
| Unity UI、UGUI、Prefab、UIRoot、输入 | `unity-ui` | `ui-prefab-authoring`、`code-role` |
| YooAsset 地址、标签、收集、预加载 | `resource-load-check` | `code-role` 或 `unity-ui` |
| Luban schema、CSV、生成产物 | `luban-config` | `verification-before-completion` |
| 红点系统 | `red-point` | `code-role`、`unity-ui` |
| 代码审查 | `requesting-code-review` | `receiving-code-review`、对应领域 Skill |
| 复杂任务已完成设计，需要拆分实施计划 | `writing-plans` | `executing-plans`、对应领域 Skill |
| 用户已确认方案，恢复或继续既有任务 | `continuing-confirmed-work` | 对应领域 Skill、`verification-before-completion` |
| 阶段、Milestone、Epic、风险、QA、发布准备 | `studio-mode` | `agent-team-orchestration` |
| 完成前证据核对 | `verification-before-completion` | `continuing-confirmed-work` |
| 官方资料、版本事实或外部研究 | `research` | `wait-what` |

- 新增或改变玩家可见玩法/行为，或存在尚未确定的设计选择时，使用 `brainstorming`。已明确授权的有界任务按既定范围推进；新增架构、扩展范围或改变已确认方案时再停下来讨论。
- 关键实现确实陌生或高风险、现有代码与本地文档不足以确定方案时，再查找相近开源实现并核对许可证；常规维护不要求额外检索。
- 收到 bug、报错、测试失败、集成问题或非预期行为时，必须先读取并遵循 `systematic-debugging`，再修改代码。由 Codex 根据证据判断问题领域并选择后续相关技能，不要求用户先分类。
- 任务开始时按上面的技能路由硬门选择当前确实相关的 Skill，并使用 `using-project-skills` 完成判断。项目接入的 Codex Game Studios Unity 子集位于 `plugins/codex-game-studios/`；通过 `$cgs-unity` skill 按需应用其中一个 Unity 角色卡。角色卡是当前会话中的专业参考，不是自动子代理；除非用户明确要求，不并行启动多个角色。
- Unity 角色卡必须服从本文件、当前会话权限和已选项目技能，不能扩展任务范围、重复索要已获确认的审批，或更改项目技术基线。完整规则和来源见插件 README。
- 收到方案/预览确认或修正，或恢复多项已确认工作时，使用 `continuing-confirmed-work`。项目进度入口为 [执行总清单](Docs/02-生产计划/执行总清单.md)；优先读取相关活跃事项和引用的确认记录，不把无关历史任务当成当前范围。
- 零散小改动（如文案／注释调整、单点修正）不因单次改动完成、验证通过或会话结束而自动提交推送；先留在工作区，待并入相关工作组成完整、已确认的任务包或计划里程碑后再处理。只有该任务包／里程碑全部完成并验证通过，或用户明确要求提交／推送时，才使用中文提交信息提交并推送到当前分支对应的远端。本项目已授权的远端为 `origin`（`https://github.com/godspacecc/FirepowerLoop.git`）。仅提交该任务包范围内的改动，不夹带其它未完成工作。
- 两个工程的公共修复分别审查和应用，不建立自动同步或共享框架。

