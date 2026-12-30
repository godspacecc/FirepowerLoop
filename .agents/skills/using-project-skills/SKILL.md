---
name: using-project-skills
description: Use when choosing project skills or deciding whether a FirepowerLoop Unity role card applies to a task.
---

# Using FirepowerLoop Project Guidance

For every code, design, review, troubleshooting, or documentation task, start from the repository `AGENTS.md` and apply its skill-routing hard gate. Do not wait for the user to name a skill. Infer the primary skill from the user's goal, the failure or design signal, and the files or systems likely to change. Read only the selected project skills and required companions.

## 路由步骤

1. 根据用户目标、工作阶段和预计触及的文件范围查表，选择一个首选 Skill。任务意图优先于技术领域。修已有 Bug 时先诊断。修复方案涉及新的产品选择时，再进入方案确认。
2. 按实际需要加载伴随 Skill。新会话开工、接续或结项时按 `continuing-confirmed-work` 核对建档授权和接续步骤。需要编写多步骤实施计划时使用规划 Skill，有了已确认计划后进入实施。
3. Unity 任务通过 [cgs-unity](../../../plugins/codex-game-studios/skills/cgs-unity/SKILL.md) 自动选择一张匹配主要技术问题的角色卡。插件入口不可用时读取仓库中的 Skill。
4. 命中表中的生产管理条件时自动使用 `studio-mode`。独立评估 [AGENTS.md](../../../AGENTS.md) 的组队条件，符合时使用 `agent-team-orchestration`。只读探索明确范围后，可更新选择。
5. 在进度说明中简要交代已选 Skill、理由，以及适用的 Unity 角色、Studio Mode 和 Team 模式。写入前读取所选 Skill 的入口。没有专用 Skill 时按项目规则继续。
6. 新玩法或架构设计完成后，先按 `Docs/04-AI协作/Design/功能设计确认清单模板.md` 生成极简清单并等待用户确认，再进入 `writing-plans` 或实现。
7. 清单只保留存在新增或调整项的分组。空分组直接省略。

## 任务路由表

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
| 新会话开工、方案确认或修正、恢复既有任务、用户确认结项 | `continuing-confirmed-work` | 对应领域 Skill、`verification-before-completion` |
| 项目阶段、里程碑、跨任务依赖、生产风险、QA 或发布准备 | `studio-mode` | 按当前工作选择领域 Skill |
| 完成前证据核对 | `verification-before-completion` | 有会话文档待更新时使用 `continuing-confirmed-work` |
| 官方资料、版本事实或外部研究 | `research` | `wait-what` |
