---
name: using-project-skills
description: Use when choosing project skills or deciding whether a FirepowerLoop Unity role card applies to a task.
---

# Using FirepowerLoop Project Guidance

For every code, design, review, troubleshooting, or documentation task, start from the repository `AGENTS.md` and apply its skill-routing hard gate. Do not wait for the user to name a skill. Infer the primary skill from the user's goal, the failure or design signal, and the files or systems likely to change. Read only the selected project skills and required companions.

## Mandatory routing procedure

1. Classify the request by primary intent. Use `brainstorming` for new player-visible behavior or unresolved design, `systematic-debugging` for bugs and failures, `research` for external or version facts, `requesting-code-review` for review, and `studio-mode` for long-running production management.
2. Classify the implementation surface. Use `code-role` for runtime code and QFramework ownership, `unity-ui` for UGUI or Prefabs, `luban-config` for schemas and CSV, `resource-load-check` for YooAsset, and `red-point` for red-point work.
3. Choose exactly one primary skill. Add only the companions required by the selected surface and the project's routing table. When intent and surface differ, intent determines the primary skill and surface becomes a companion. For example, a new UI behavior uses `brainstorming` as primary and `unity-ui` plus `code-role` as companions.
4. Before any write, state the selected skills and the evidence used to select them. Then read the corresponding `SKILL.md` files. If no specialized skill matches, state that `using-project-skills` performed the routing and continue with the repository rules.
5. Select at most one Unity role card after the project skills. Role cards provide specialist perspective and do not replace the primary project skill.

The routing announcement is a workflow checkpoint, not a user approval request. It must not be used to add a second approval gate to an already authorized task.

For a Unity specialist perspective, invoke `$cgs-unity` or read the matching role card under `plugins/codex-game-studios/references/role-cards/` when the user asks for it or the confirmed plan calls for it. Choose one relevant role; do not apply all five by default. Role cards are references in the current session, not automatic subagents. They inherit this repository's instructions and do not change the task's permissions.

Skills and agents guide work within the task. They do not authorize scope expansion, tests, builds, commits, publication, or a second approval gate. If two instructions conflict, follow the user's latest instruction, higher-priority session rules, and verified project state; explain a material conflict before acting.

## 技能路由补充

可参考 ask-matt 的路由思路，先根据任务类型选最窄的项目技能，再加载其伴随技能。技能不会授权扩大范围。

## 任务路由表

| 任务 | 首选技能 | 常用伴随技能 |
| --- | --- | --- |
| 新增玩家可见功能 | `brainstorming` | `code-role`、`writing-plans`、`executing-plans` |
| 修复 Bug 或测试失败 | `systematic-debugging` | `diagnosing-bugs`、相关领域技能 |
| Unity 运行时代码 | `code-role` | `verification-before-completion` |
| Unity UI 或 Prefab | `unity-ui` | `ui-prefab-authoring`、`code-role` |
| 动态资源和 YooAsset | `resource-load-check` | `code-role` 或 `unity-ui` |
| Luban 配置 | `luban-config` | `verification-before-completion` |
| 复杂架构设计 | `brainstorming` | `codebase-design`、`domain-modeling`、`writing-plans` |
| 代码审查 | `requesting-code-review` | `receiving-code-review`、相关领域技能 |
| 完成前收尾 | `verification-before-completion` | `continuing-confirmed-work` |
| 官方资料和版本事实 | `research` | `wait-what`（信息不完整时） |

任务开始时必须简短说明选用了哪些技能及其理由，便于检查技能是否选对。这不是新增审批步骤。用户没有写出技能名称时，也必须由本流程自动选择。


- 长期项目生产、阶段门、Milestone、Epic、风险、QA 或发布准备：使用 studio-mode，必要时再使用 agent-team-orchestration。
