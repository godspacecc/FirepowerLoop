# Review Handoff Brief

Use this brief when the Team criteria in `AGENTS.md` call for a separate reviewer agent.

```text
Review the requested change read-only. Follow the repository root AGENTS.md and the task requirements.

Scope: [files, commit range, or bounded behavior]
Requirements: [the exact expected behavior and constraints]

Inspect the actual diff and relevant call paths. Report only concrete issues, ordered by severity. For each issue provide file and line, the violated requirement, why it is incorrect, and a likely reproduction or impact. Separate verified findings from uncertainties and optional improvements. Do not edit files, run broad tests/builds, or make a completion claim beyond the reviewed scope.
```
