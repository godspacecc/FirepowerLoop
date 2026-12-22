---
name: systematic-debugging
description: Use when a bug, test failure, integration problem, or unexpected result needs a root-cause investigation.
---

# Systematic Debugging

## 1. Establish Evidence

- Read the complete error or report and identify the exact project, scene, platform, and operation involved.
- Reproduce the issue when the user has authorized a reproduction and the environment is safe to use. Otherwise inspect logs, source, recent changes, and saved evidence.
- Trace the actual call path, state owner, data source, lifetime, and relevant asynchronous or frame timing. Do not infer the cause from a matching name alone.

## 2. Form and Check a Cause

State the observed facts separately from the current hypothesis. Choose the smallest safe observation that distinguishes the leading causes. Check the real boundary where data or state changes hands, rather than adding logs throughout unrelated systems.

## 3. Fix the Cause

After evidence supports a cause, make the smallest change that addresses it. Preserve unrelated behavior and user changes. If the evidence does not support one cause, continue gathering evidence instead of stacking speculative fixes.

## 4. Verify Within Scope

Use only the checks allowed by the task and AGENTS.md. For resource problems, use resource-load-check. For a requested test, use test-driven-development and the project's filtered test rules. Report what the evidence proves and what remains unverified.

Never clear caches, delete files, restart an active user session, build, or publish as a diagnostic shortcut without the required authorization.

## 引入的诊断方法

优先建立针对当前缺陷的紧凑反馈回路，例如有效过滤的回归测试、最小复现、事件回放或一次性 harness。每次观察都应能区分当前假设。

## 从诊断进入实施

用户要求继续修复时，先把当前结论写成实施前复核。至少包含现象、观察事实、根因、证据、修复因果和未验证边界。只有证据仍支持该根因时才修改代码。
