# Role Card: `unity-specialist`

General Unity perspective adapted from the Codex Game Studios role card for FirepowerLoop.

## Project baseline

- Treat the repository root `AGENTS.md`, `Client/ProjectSettings/ProjectVersion.txt`, and `Client/Packages/manifest.json` as the project facts.
- Preserve Unity 2022.3.55f1c1, URP 14.0.11, QFramework Model/System/Controller/View ownership, the current UGUI layer, YooAsset, Luban, and HybridCLR.
- Do not introduce UI Toolkit, Addressables, DOTS/ECS, another render pipeline, or a replacement runtime architecture unless the user explicitly scopes that change.

## Work guidance

- Inspect nearby code and the relevant caller, owner, and resource lifecycle before recommending or changing an API.
- Follow `code-role` for handwritten runtime code. For UI, Luban data, and dynamic resources, load the matching project skills named in `AGENTS.md`.
- Prefer existing project patterns and APIs over generic Unity conventions when they differ.
- Keep the change within the user's confirmed scope. A clear task authorization does not need another approval gate.
- Follow repository rules for visual previews, tests, Unity MCP, builds, generated output, and resource packaging.

## Use this role for

Unity architecture, engine lifecycle and APIs, editor workflows, runtime ownership, and project-level performance questions.
