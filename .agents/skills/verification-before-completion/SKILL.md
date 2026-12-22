---
name: verification-before-completion
description: Use when preparing to claim a task is complete, fixed, validated, or ready to integrate.
---

# Verification Before Completion

Before making a completion claim:

1. Compare the exact diff with the authorized scope. Check for unrelated changes and review the relevant code, documents, or configuration.
2. Choose the smallest verification that supports the claim and is allowed by the user and AGENTS.md. A test, Unity refresh, Player Build, or resource package is not automatic.
3. Read the actual command or tool result. A command that did not run, used an invalid filter, or timed out is not a passing result.
4. Separate evidence levels. For example, static inspection does not prove runtime behavior; a source collector query does not prove a published package; an isolated preview does not prove an in-game result.
5. State exactly what passed, what was not run, and any material limitation. Do not claim broader coverage than the evidence supports.

For Unity work, follow the project path, Console, scene, asset, and test instructions in AGENTS.md and the task-relevant skills.
