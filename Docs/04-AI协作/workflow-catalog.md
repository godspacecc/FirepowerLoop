# Studio 工作流目录

## `studio-start`

读取 `AGENTS.md`、`Docs/04-AI协作/README.md` 和当前总清单，判断项目阶段、活跃 Milestone、风险和下一步。

## `studio-design`

使用 `brainstorming`、`domain-modeling` 和 `codebase-design` 形成跨任务设计，必要时写入 `Docs/04-AI协作/Design/` 或 `Architecture/`。

## `studio-plan`

把已确认设计拆成 Milestone、Epic、Story、Team Task 和 Agent Work Item。任务状态仍同步到 `Docs/02-生产计划/执行总清单.md`。

## `studio-team`

选择 `solo`、`focused` 或 `full`，创建 Team 简报，分配角色，收集交付并整合结果。

## `studio-gate`

检查阶段进入或退出条件，列出已满足、未满足和需要用户决定的条件。阶段门不授权额外操作。

## `studio-risk`

登记影响范围、可能性、负责人、缓解措施和证据。风险关闭必须有证据。

## `studio-qa`

使用项目允许的验证方式形成 QA 记录，区分已检查、已验证、未验证和未执行。

## `studio-release`

检查版本、构建前置条件、资源发布、安装包、回滚和已知限制。发布操作仍需单独授权。

## `studio-retro`

复盘一次 Milestone 或 Epic，记录有效流程、失败原因和下一轮改进，不把复盘改成对无关范围的重构授权。

## `bug-handoff-to-fix`

从 Bug 诊断转入修复时的实施前复核流程。要求重新陈述现象、根因、证据、修复因果和未验证边界。证据不足就回到诊断，不直接修改。
