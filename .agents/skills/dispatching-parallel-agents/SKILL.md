---
name: dispatching-parallel-agents
description: Use when the user requests agent delegation or a confirmed plan explicitly authorizes independent specialist agents.
---

# Explicit Agent Delegation

Use this skill only when the user asks to delegate work or the confirmed plan authorizes specialist-agent collaboration. A set of available Codex roles does not itself authorize spawning agents.

## Before Delegating

1. Confirm Codex agent tools are available in the current session.
2. Split only independent questions or tasks. If tasks share files, depend on earlier results, or need one continuous judgment, keep them with the main agent or run them sequentially.
3. Choose the smallest relevant set of role cards from `plugins/codex-game-studios/references/role-cards/` when a specialist perspective is needed. Apply a card in the current session; do not turn it into a delegation or start all Unity roles by default.
4. Give each role a bounded goal, relevant files, expected result, and explicit limits. Do not pass secrets, signing contents, or unrelated conversation history.

## Coordination

- Keep the main agent responsible for scope, user communication, integration, and final review.
- Do not ask a delegated agent to make product decisions or obtain permission on the coordinator's behalf.
- Do not allow parallel agents to edit the same file. Resolve shared edits sequentially.
- Review each result against the task and repository AGENTS.md before using it.
- Delegation does not expand the user's authorization or bypass project validation and Git rules.

## FirepowerLoop Team protocol

When the user requests a Team, read .agents/team/README.md, .agents/team/protocol.md, and agent-team-orchestration. Use the smallest mode and return each child result in the protocol format.


