# FirepowerLoop Unity Game Studios

This is a Unity-only, project-adapted subset of the Codex-native [Codex Game Studios](https://github.com/DocJlm/Codex-Game-Studios) v2.0.0 plugin.

## Included

- One Codex skill: `cgs-unity`.
- FirepowerLoop Team roles are defined separately under `.agents/team/` and coordinated by `.agents/skills/agent-team-orchestration/`. Long-running production is documented by `Docs/04-AI协作/` and the `studio-mode` skill.
- Five sequential in-session role cards: `unity-specialist`, `unity-ui-specialist`, `unity-shader-specialist`, `unity-dots-specialist`, and `unity-addressables-specialist`.
- FirepowerLoop-specific rules for Unity 2022.3, URP, QFramework, UGUI, and YooAsset.

The source plugin has a much larger general Game Studios workflow library. This integration keeps the Unity role slice requested for FirepowerLoop instead of importing the unrelated workflows, other engine roles, templates, example projects, or runtime hooks. Existing FirepowerLoop project skills remain the implementation checklists.

## Use

Enable the `codex-game-studios` entry in `.agents/plugins/marketplace.json` from the Codex plugin UI if local plugin discovery is available. Then invoke `$cgs-unity` and let it select the one role card that matches the task. If the plugin skill is not discovered, ask Codex to use `plugins/codex-game-studios/skills/cgs-unity/SKILL.md` directly.

Role cards are specialist references for individual Team Agents. The Team orchestration protocol under `.agents/team/` defines when independent Agents may be created, how files are owned, and how results are reviewed. Role cards do not override `AGENTS.md`.

## Source and license

Adapted from DocJlm/Codex-Game-Studios v2.0.0. That Codex-native project identifies Donchitos/Claude-Code-Game-Studios commit `984023ddac0d5e27624f2baacde6105e45de375f` as its upstream basis. This FirepowerLoop subset retains the source MIT license and attribution in [LICENSE](LICENSE) and [NOTICE](NOTICE).

