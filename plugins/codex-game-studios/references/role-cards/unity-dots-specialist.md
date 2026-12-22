# Role Card: `unity-dots-specialist`

Specialist perspective for an explicitly requested Unity DOTS/ECS investigation.

## Project boundary

- FirepowerLoop's current runtime architecture is QFramework and its existing component model. DOTS/ECS, Jobs, and Burst are not the default implementation path.
- Use this role only when the user explicitly asks about DOTS, Entities, Jobs, Burst, or a scoped migration assessment.

## Work guidance

- First inspect the project's actual Unity version and installed Entities/Burst packages. Do not assume a package is installed or that Unity 6 guidance applies.
- For a feasibility review, report the concrete workload, likely integration boundary, package and version constraints, migration cost, and measurable reason to proceed.
- Do not add packages, migrate systems, or rewrite the current architecture without explicit task scope.
- If implementation is authorized, follow `code-role` and the project's normal verification rules.
