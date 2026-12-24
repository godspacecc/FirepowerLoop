# FirepowerLoop AI 协作指南

这份文档是项目 AI 协作内容的入口。它解释规则、技能、Unity 角色卡、工具和进度记录之间的关系。具体约束以仓库根目录 `AGENTS.md` 为准。

## 五层结构

1. `AGENTS.md` 规定项目范围、技术基线、数据安全、资源规则和验证边界。
2. `.agents/skills/` 提供按任务选择的工作流程。
3. `plugins/codex-game-studios/` 提供 Unity 专业角色卡。角色卡是当前会话的专业视角，不是自动运行的子代理。
4. Unity MCP、PowerShell、`rg` 和其他工具负责实际检查和操作。
5. `Docs/02-生产计划/执行总清单.md` 记录已确认任务、执行状态、证据和剩余阻塞。

技能不会覆盖 `AGENTS.md`，也不会自行授权扩大范围、测试、构建、提交、推送或发布。

## 技能路由硬门

每个任务先根据用户目标、主要动作和预计触及的文件范围选择一个首选 Skill，再选择最少的伴随 Skill。开始写入前，AI 必须在进度说明中列出已选 Skill、选择理由和可能使用的 Unity 角色卡，并读取对应入口文件。用户不需要手动写出 Skill 名称。

判断顺序是先看任务意图，再看实现表面。新行为或未决设计优先使用 `brainstorming`，Bug 和失败优先使用 `systematic-debugging`，运行时代码使用 `code-role`，UI 使用 `unity-ui`，Luban 使用 `luban-config`，YooAsset 使用 `resource-load-check`，长期生产使用 `studio-mode`。意图 Skill 是首选，技术表面 Skill 作为伴随项。

技能路由只决定工作方法，不代表已经获得修改、测试、构建、提交或发布授权。

## 任务路由

| 任务 | 首选技能 | 常用伴随技能 |
| --- | --- | --- |
| 新增玩家可见功能 | `brainstorming` | `code-role`、`writing-plans`、`executing-plans` |
| 需求有隐藏选择 | `grill-me` | `grilling` |
| 复杂架构设计 | `brainstorming` | `codebase-design`、`domain-modeling`、`writing-plans` |
| 修复 Bug 或测试失败 | `systematic-debugging` | `diagnosing-bugs`、相关领域技能 |
| Unity 运行时代码 | `code-role` | `verification-before-completion` |
| Unity UI 或 Prefab | `unity-ui` | `ui-prefab-authoring`、`code-role` |
| 动态资源和 YooAsset | `resource-load-check` | `code-role` 或 `unity-ui` |
| Luban 配置 | `luban-config` | `verification-before-completion` |
| 红点系统 | `red-point` | `code-role`、`unity-ui` |
| 代码审查 | `requesting-code-review` | `receiving-code-review`、相关领域技能 |
| 多步骤已确认任务 | `writing-plans` | `executing-plans`、`continuing-confirmed-work` |
| 完成前收尾 | `verification-before-completion` | `continuing-confirmed-work` |
| 官方资料和版本事实 | `research` | `wait-what`（信息不完整时） |

## 三种工作模式

### 快速修正

适用于单点文案、注释、格式或已确定行为的机械调整。读取相关文件和项目规则，完成最小修改并做静态检查。

### 有界开发

适用于已有明确方案的代码、配置、UI 或资源修改。选择相关技能，说明预期效果和验收条件，然后实施和验证。

### 设计开发

适用于新功能、玩家可见行为、未决产品选择或架构变化。先使用 `brainstorming`，必要时使用 `grill-me`、`grilling`、`codebase-design` 和 `domain-modeling`，再进入计划和实现。

## 确认与开工

- 方案确认不自动覆盖未展示的视觉方案。
- 用户明确授权一个有界修改后，不重复请求同一技术方案的批准。
- 用户说“可以”时，结合上下文判断确认的是方案、视觉、开工，还是整批工作。
- 已确认任务恢复时，先读取总清单中的对应事项和确认记录。

## Unity 角色卡

一次任务只选择一个相关角色卡。常规 Unity 代码使用 `unity-specialist`，UI 使用 `unity-ui-specialist`，URP 和 Shader 使用 `unity-shader-specialist`，动态资源使用适配 YooAsset 的 `unity-addressables-specialist`。只有用户明确要求 DOTS、Entities、Jobs 或 Burst 时才选择 `unity-dots-specialist`。

角色卡不能改变项目技术基线，也不能授权额外测试、构建或发布。

## 完成报告模板

```text
已检查
- ...

已验证
- ...

未验证
- ...

未执行
- 构建、发布或完整测试，原因是 ...
```

## 选择技能时的可见说明

任务开始时，必须简短说明本次使用的技能和理由。例如：

> 本次使用 `brainstorming`、`code-role` 和 `luban-config`，因为任务包含新的玩家可见规则、运行时代码和配置字段。

这句话用于让技能选择可检查，不代表新增审批步骤。

## 旧目录

`.agents/skills/diagnosing-superpowers`、`using-superpowers`、`subagent-driven-development` 和 `finishing-a-development-branch` 目前只保留历史辅助文件，没有正式的 `SKILL.md` 入口。除非后续补齐入口并纳入技能路由，否则不主动使用。

## Unity Agent Team

当用户明确要求 Team，或确认的计划授权独立 Agent 协作时，使用 `agent-team-orchestration`，并读取 `.agents/team/README.md` 和 `.agents/team/protocol.md`。

- `solo`：主 Agent 独立完成。
- `focused`：Team Lead 加少量独立专家。
- `full`：Team Lead 加设计、程序、Unity 专项、资源配置和 QA。

默认使用 `solo`。Team Lead 负责拆分、文件所有权、结果整合和最终验证。子 Agent 不做产品决策，不并行修改同一文件，不绕过项目规则。


## Studio Mode

长期项目生产使用 Docs/04-AI协作/。它负责阶段、长期设计、生产层级、风险、QA 和发布准备，与具体玩法实现解耦。具体玩法仍由用户任务、AGENTS.md、项目技能和总清单决定。



Studio Mode 的正式入口是 studio-mode，用于 Milestone、Epic、Story、阶段门、风险、QA 和发布准备。它与 gent-team-orchestration 配合，但不替代项目技能。


## Bug 继续修复的交接门

Bug 在同一会话中从诊断进入修复时，必须重新核对现象、根因、证据、修复因果和未验证边界。复用上一轮结论时也要完成这次复核，避免只补齐旧改动而跳过因果检查。
