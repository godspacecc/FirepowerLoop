---
name: requesting-code-review
description: Use when the user asks for a code review or a confirmed plan explicitly requires a separate review.
---

# Requesting Code Review

Review is read-only unless the user separately authorizes fixes.

## Review Method

1. Read the requested requirements and applicable repository instructions.
2. Inspect the exact diff and relevant call paths. Check correctness, behavior changes, lifecycle, resource ownership, configuration generation, and missing failure handling where relevant.
3. Apply a specialist role card from `plugins/codex-game-studios/references/role-cards/` only if the user or confirmed plan calls for that perspective. It is an in-session reference, not an agent review or delegation. Otherwise perform the review in the current session.
4. Report concrete findings first, with severity, file and line, why the behavior is wrong, and a likely reproduction or impact. Separate verified issues from questions and optional improvements.
5. If there are no findings, state the reviewed scope and evidence. Do not claim the whole project is free of defects.

Do not require a subagent, full test suite, build, or merge just to complete a review. Follow FirepowerLoop's Unity and test restrictions.

## 引入的双轴审查

审查时分别检查实现是否符合项目标准，以及是否满足来源需求或规格。额外检查 QFramework 职责、Unity 生命周期、资源链路和 AGENTS.md 边界。
