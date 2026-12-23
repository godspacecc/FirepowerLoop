---
name: writing-skills
description: Use when creating or editing a reusable project skill or checking whether a task-specific instruction belongs in a skill.
---

# Writing Project Skills

Put durable project-wide rules in `AGENTS.md`, narrow technical procedures in project skills, and Unity specialist perspectives in `plugins/codex-game-studios/references/role-cards/`. Do not create a skill for a one-off task or repeat rules already stated in an authoritative file.

For each skill:

- Use a concise name and a description that says when it applies.
- Keep the steps specific to its domain and current FirepowerLoop files, packages, and workflow.
- State prerequisites and validation boundaries without authorizing broader work.
- Link to companion skills instead of duplicating their procedures.
- Remove platform instructions, commands, and references that do not apply to this Codex project.
- Verify frontmatter, referenced paths, trigger overlap, and consistency with AGENTS.md and the user's authorization.

Do not require subagents, pressure tests, or test-first behavior unless the user explicitly requests that process. When a change is behavior-shaping and a scenario check is authorized, review the scenario against the instructions; otherwise use static consistency checks and describe their limits.

## Agent 文档写法

可参考 writing-for-agents，说明触发条件、前置条件、验证边界和不适用场景，避免复制其他技能的规则。
