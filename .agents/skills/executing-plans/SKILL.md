---
name: executing-plans
description: Use when implementing a confirmed multi-step plan with dependencies or several independently reviewable deliverables.
---

# Executing a Confirmed Plan

1. Read the confirmed plan, the applicable repository instructions, and only the supporting records it references. Check the current Git status and preserve pre-existing changes.
2. Follow the plan in dependency order. Keep each change within its authorized scope. Do not reopen a settled technical choice or ask for approval again for a bounded step already authorized.
3. Stop for a material unresolved product, visual, data, or architecture decision. Record the blocker and continue independent authorized work where possible.
4. Use a worktree or delegate only when the user asks or the confirmed plan explicitly authorizes it. Do not create either automatically.
5. Verify only the claims and behaviors covered by the plan, using checks allowed by the repository instructions and user request. Do not run broad tests, builds, or resource packaging as a default completion step.
6. Update the existing progress record with what changed, evidence, limits, and remaining work. Before reporting completion, compare the result with the full confirmed scope and review the exact diff.

The plan organizes execution; it does not expand the user's authorization. Follow the repository's visual, testing, asset, and commit rules throughout.
