---
name: writing-plans
description: Use when an authorized task has multiple dependent steps, several deliverables, or an architecture decision that needs a durable implementation plan.
---

# Writing an Implementation Plan

For a simple bounded change, use a short checklist or work directly from the request. For multi-step work, make the plan specific enough to execute and review.

Include:

1. Goal and user-facing result.
2. Authorized scope and explicit exclusions.
3. Relevant project facts and prerequisites.
4. Ordered steps with clear file or subsystem boundaries.
5. Validation evidence and any limits on tests, Unity operations, resource collection, builds, or publication.
6. Decisions already confirmed, plus unresolved decisions that block only their dependent steps.

Do not create approval gates for routine implementation choices after the user has authorized a clear bounded task. Do not require a worktree, subagent, or test-first workflow unless the user or task plan explicitly requests it. Store ongoing project progress in its existing authoritative plan, not in a duplicate ledger.

## 引入的规格方法

计划可吸收 	o-spec 的做法，明确目标、范围、验收条件、依赖和未决决策。FirepowerLoop 的总清单仍是任务状态的权威来源。
