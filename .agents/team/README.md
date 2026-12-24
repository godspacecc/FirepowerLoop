# FirepowerLoop Unity Agent Team

这是 FirepowerLoop 的 Unity-only Agent Team 定义。它复用 Codex 的父子 Agent 能力、项目技能和 `plugins/codex-game-studios` 角色卡，不替代 `AGENTS.md`。

## Team 模式

- `solo`：主 Agent 独立完成小修正或连续判断任务。
- `focused`：Team Lead 加 2 至 4 个互相独立的角色，适合有界新功能。
- `full`：Team Lead 加设计、程序、Unity 专项、资源配置和 QA，适合多模块任务。

根据 `AGENTS.md` 的自动组队条件选择 `solo`、`focused` 或 `full`。符合条件时选择能完成任务的最小团队。

## 角色

- `team-lead`：范围、拆分、调度、整合和最终验证。
- `game-designer`：玩家可见行为、规则、验收条件和领域术语。
- `lead-programmer`：QFramework 分层、数据流、接口和运行时代码方案。
- `unity-specialist`：Unity 生命周期、场景、对象关系和性能。
- `unity-ui-specialist`：UGUI、Prefab、UIRoot、输入和 UI 生命周期。
- `resource-config-specialist`：Luban 配置和 YooAsset 资源链路。
- `qa-reviewer`：证据、回归路径、项目测试规则和最终审查。

## 任务状态

Team Lead 在任务记录中维护这些状态：

- `planned`
- `assigned`
- `in_progress`
- `blocked`
- `review`
- `verified`
- `complete`

任务状态可以写入 `Docs/02-生产计划/执行总清单.md` 的对应事项，不另建与项目总清单冲突的进度真相源。

## 角色选择

一次任务只启动需要的角色。UI 任务不启动 Shader 角色，配置任务不启动叙事或音频角色。每个 Unity 角色最多加载一个对应角色卡。

## 工作文件

- `templates/task-brief.md`：任务简报
- `templates/task-status.yaml`：子任务状态和验证状态
- `templates/team-report.md`：Team 汇总报告

这些文件用于 Team 执行过程，项目任务的最终状态仍记录在 `Docs/02-生产计划/执行总清单.md`。
