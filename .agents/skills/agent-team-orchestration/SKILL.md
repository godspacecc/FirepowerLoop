---
name: agent-team-orchestration
description: Use when the user explicitly requests a FirepowerLoop Agent Team or a confirmed plan authorizes independent specialist agents.
---

# FirepowerLoop Agent Team Orchestration

Use the Unity-only team definitions under `.agents/team/` to coordinate independent specialist agents. This skill adds a coordination protocol. It does not override `AGENTS.md`, project skills, Unity role cards, or user authorization.

## Select a mode

- `solo` for small, mechanical, or tightly coupled work.
- `focused` for a bounded feature with 2 to 4 independent specialists.
- `full` for multi-module work that needs design, implementation, resource/config and QA viewpoints.

Default to `solo`. Use `focused` or `full` only when the user requested a team or a confirmed plan authorizes delegation.

## Team Lead workflow

1. Read `AGENTS.md`, `.agents/team/README.md`, and `.agents/team/protocol.md`.
2. Create a task brief from `.agents/team/templates/task-brief.md` when the work has multiple roles.
3. Record work item state and evidence using `.agents/team/templates/task-status.yaml`.
4. Choose the smallest team and one role card per Unity specialist.
5. State the mode, roles, task boundaries, file ownership and expected outputs.
6. Delegate only independent work. Keep shared-file edits sequential.
7. Collect each child Agent's structured result.
8. Review results against `AGENTS.md` and the relevant project skills.
9. Integrate shared changes as Team Lead.
10. Run only the checks allowed by the task.
11. Use `verification-before-completion` and update `Docs/Plans/执行总清单.md` when the task belongs to an existing confirmed item.
12. Summarize the Team with `.agents/team/templates/team-report.md`.

## Hard limits

- Do not start all roles by default.
- Do not let child Agents make product decisions or obtain approval for the Team.
- Do not parallel-edit the same file, Unity scene, Prefab, `.meta`, generated output, or resource address configuration.
- Do not use the team to bypass visual confirmation, resource-load-check, Luban generation, test filters, or Git rules.
- Team participation does not authorize commits, pushes, builds, or publication.




