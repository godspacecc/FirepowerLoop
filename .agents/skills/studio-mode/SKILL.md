---
name: studio-mode
description: Use when managing a FirepowerLoop Milestone, Epic, Story, project phase, cross-task design, production risk, QA gate, release preparation, or long-running Agent Team.
---

# FirepowerLoop Studio Mode

Use the Unity-only Studio Mode documents under `Docs/历史/AI协作/` to manage long-running project production. This skill coordinates project state and documentation. It does not define gameplay, override `AGENTS.md`, or authorize code changes, tests, builds, commits, pushes, or release actions.

## Start

1. Read `AGENTS.md`, `Docs/历史/AI协作/README.md`, `Docs/历史/AI协作/stage-model.md`, and the relevant production documents and any session document being resumed.
2. Identify the current stage, Milestone, Epic, active Story, risks, dependencies, and required decision.
3. Choose the smallest workflow from `Docs/历史/AI协作/workflow-catalog.md`.

## Cross-task design

Use `brainstorming`, `domain-modeling`, and `codebase-design` for decisions that affect multiple tasks. Store durable decisions in `Docs/历史/AI协作/Design/`, `Architecture/`, or `Decisions/`. Do not create a durable design document for a one-off mechanical change.

## Production planning

Use the templates under `Docs/历史/AI协作/Production/` for Milestones and Stories. Break confirmed work into Team Tasks and Agent Work Items using `.agents/team/templates/`. If a session document exists, update it with work in progress.

## Phase gates

Use `Docs/历史/AI协作/phase-gates.md` when entering or leaving a stage. Record evidence, unmet conditions, and user decisions. A phase gate is a status check, not an approval shortcut.

## Team coordination

Evaluate the Team criteria in `AGENTS.md` once the work is scoped. When they are met, use `agent-team-orchestration`, `.agents/team/README.md`, and `.agents/team/protocol.md` to start the smallest suitable Team. Otherwise use `solo`.

## QA and release

Use the QA and release documents to separate checked, verified, unverified, and not executed work. Apply project test filters, Unity MCP checks, resource-load-check, and visual confirmation rules. Release preparation does not itself authorize a build or publication.

## Completion

Before reporting a Milestone, Epic, Story, or phase complete, use `verification-before-completion` and report the result, remaining risks, and unverified boundaries. Update the session document if one exists.

## Bug 诊断到实施的交接门

当一个会话已经完成诊断，用户要求继续修复时，实施前必须重新写出：

- 观察到的现象和事实
- 当前确认的根因
- 支持根因的证据
- 修改为什么能解决根因
- 仍未验证的替代原因和边界

如果根因证据不足，继续诊断，不直接补齐已有改动。上一轮的结论可以复用，但必须在实施前重新核对关键边界。
