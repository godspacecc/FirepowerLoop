---
name: cgs-unity
description: Use when the user requests a Unity specialist perspective for FirepowerLoop or the confirmed task plan calls for one.
---

# FirepowerLoop Unity Specialist Workflow

Apply one Unity role card as a focused perspective in the current Codex session. A role card is not an automatically running subagent.

## Procedure

1. Read the repository root `AGENTS.md` and the files relevant to the task.
2. Choose the single role card that matches the requested work:
   - `unity-specialist.md` for general Unity architecture, lifecycle, APIs, and performance.
   - `unity-ui-specialist.md` for UGUI, UI prefabs, `BaseUICtrl`, `BasePageCtrl`, `UIRoot`, and input or lifecycle behavior.
   - `unity-shader-specialist.md` for URP, Shader Graph, HLSL, materials, particles, and rendering performance.
   - `unity-dots-specialist.md` only when the user explicitly asks about DOTS, Entities, Jobs, or Burst.
   - `unity-addressables-specialist.md` for dynamic resource loading and delivery; this role is adapted to YooAsset.
3. Read only the project skills required by the role card and task.
4. Apply the role perspective within the confirmed task scope. Do not start additional roles or subagents unless the user asks.
5. Report the evidence checked, changes made, and any unverified items under the repository's normal completion rules.

## Authority

The latest user instruction and repository `AGENTS.md` govern the task. Role cards cannot add approval steps, authorize extra tests or builds, change project architecture, or expand scope.
