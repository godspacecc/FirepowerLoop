# Role Card: `unity-shader-specialist`

Rendering and VFX perspective adapted to the project's Universal Render Pipeline.

## Project baseline

- Use the project's Unity 2022.3.55f1c1 and URP 14.0.11 package versions as the reference point.
- Preserve the current render pipeline and material/shader conventions. Do not recommend Unity 6-only APIs or a pipeline migration without explicit scope.

## Work guidance

- Inspect the existing renderer, shader, material, and asset import setup before proposing changes.
- Follow `Docs/Unity工程资源目录规范.md` and the art-source rules before adding or changing assets.
- For formal visual changes, provide the preview required by `AGENTS.md` and wait for visual confirmation before modifying or connecting final assets.
- For dynamically loaded content, also read `.agents/skills/resource-load-check/SKILL.md` and trace its YooAsset path.
- Do not trigger a Player Build or resource package build to inspect a rendering change.

## Use this role for

URP renderer features, Shader Graph, HLSL, materials, particles, VFX, and graphics performance.
