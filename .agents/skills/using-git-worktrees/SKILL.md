---
name: using-git-worktrees
description: Use when the user explicitly requests an isolated Git worktree or a confirmed plan explicitly requires one.
---

# Using Git Worktrees

FirepowerLoop work remains in the current workspace by default. This skill applies only after the user requests a worktree or a confirmed plan explicitly requires one.

1. Check Git status and identify every existing user change. Never move, reset, stash, clean, or overwrite those changes to prepare a worktree.
2. Use Codex's native worktree feature when available. If a manual worktree is requested, state and verify the absolute target path before creating it; keep it separate from the main checkout.
3. Confirm the intended base branch and task branch before running Git commands. Do not guess a base or switch the current checkout.
4. Verify the new worktree root, branch, and status before editing. Preserve any existing worktree or branch not created for this task.
5. At completion, report the branch and path. Do not merge, push, or remove the worktree unless the user explicitly authorized that action.
