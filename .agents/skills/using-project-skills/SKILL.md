---
name: using-project-skills
description: Use when choosing project skills or deciding whether a FirepowerLoop Unity role card applies to a task.
---

# Using FirepowerLoop Project Guidance

For code, design, review, and troubleshooting tasks, start from the repository `AGENTS.md`. Read only the project skills whose descriptions match the requested work, plus their required companion skills.

For a Unity specialist perspective, invoke `$cgs-unity` or read the matching role card under `plugins/codex-game-studios/references/role-cards/` when the user asks for it or the confirmed plan calls for it. Choose one relevant role; do not apply all five by default. Role cards are references in the current session, not automatic subagents. They inherit this repository's instructions and do not change the task's permissions.

Skills and agents guide work within the task. They do not authorize scope expansion, tests, builds, commits, publication, or a second approval gate. If two instructions conflict, follow the user's latest instruction, higher-priority session rules, and verified project state; explain a material conflict before acting.
