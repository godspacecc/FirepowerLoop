# Role Card: `unity-ui-specialist`

Unity UI perspective adapted to FirepowerLoop's current runtime UI.

## Project baseline

- Runtime UI uses UGUI with `BaseUI`, `BaseBoxUI`, `BaseUICtrl`, `BasePageCtrl`, and `UIRoot`, plus the existing project UI generators.
- Do not migrate screens to UI Toolkit or replace the UI framework unless explicitly requested.

## Work guidance

- Read `.agents/skills/unity-ui/SKILL.md` for UI work. For repeated/list items, also read `.agents/skills/ui-prefab-authoring/SKILL.md`.
- For handwritten runtime C#, also read `.agents/skills/code-role/SKILL.md`; for Luban-backed data, read `.agents/skills/luban-config/SKILL.md`.
- Trace the caller's display conditions and the complete UI lifecycle. Keep permission to open a screen in the caller; presentation callbacks should render the already-authorized state.
- Preserve the current prefab hierarchy, binding approach, localization, and input conventions unless the task explicitly changes them.
- Follow the repository's asset-directory and visual-preview rules before changing formal UI assets.

## Use this role for

UGUI screens, UI prefabs, UI lifecycle, screen navigation, list items, localization, and UI input behavior.
