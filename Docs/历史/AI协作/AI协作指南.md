# FirepowerLoop AI 协作指南

这份文档是项目 AI 协作内容的入口。它解释规则、技能、Unity 角色卡、工具和进度记录之间的关系。具体约束以仓库根目录 `AGENTS.md` 为准。

## 五层结构

1. `AGENTS.md` 规定项目范围、技术基线、数据安全、资源规则和验证边界。
2. `.agents/skills/` 提供按任务选择的工作流程。
3. `plugins/codex-game-studios/` 提供 Unity 专业角色卡。角色卡是当前会话的专业视角，不是自动运行的子代理。
4. Unity MCP、PowerShell、`rg` 和其他工具负责实际检查和操作。
5. 会话文档保存当前工作的接续信息，知识库保存结项后长期适用的成果。

技能不会覆盖 `AGENTS.md`，也不会自行授权扩大范围、测试、构建、提交、推送或发布。

## 任务路由

描述目标即可。Codex 会按 [using-project-skills](../../../.agents/skills/using-project-skills/SKILL.md) 自动选择工作流程，并在进度说明里交代依据。

- “修复 HUD 显示错位”会进入 Bug 诊断，匹配 Unity UI 技能与专项角色。
- “继续上次已确认的方案”可从已有会话文档恢复任务进度。未建档时，依据用户指令、已有方案和可核对的工作状态接续。
- “梳理下个版本的里程碑、依赖和验收”会进入 Studio Mode。可并行交付的部分按项目组队条件处理。

新玩法或架构设计完成后，Codex 会先输出功能设计确认清单。清单按 Model、System、Utility、ViewCtrl、界面与 Prefab、配置与导表分组，每行只写“中文名（英文名）——一句话职责”，保存到 `Docs/历史/AI协作/Design/`，确认后才进入实现计划。
没有新增或调整内容的分组会省略。

## 三种工作模式

### 快速修正

适用于单点文案、注释、格式或已确定行为的机械调整。读取相关文件和项目规则，完成最小修改并做静态检查。

### 有界开发

适用于已有明确方案的代码、配置、UI 或资源修改。选择相关技能，说明预期效果和验收条件，然后实施和验证。

### 设计开发

适用于新功能、玩家可见行为、未决产品选择或架构变化。先使用 `brainstorming`，必要时使用 `grill-me`、`grilling`、`codebase-design` 和 `domain-modeling`，再进入计划和实现。

## 确认与开工

- 方案确认不自动覆盖未展示的视觉方案。
- 用户明确授权一个有界修改后，不重复请求同一技术方案的批准。
- 用户说“可以”时，结合上下文判断确认的是方案、视觉、开工，还是整批工作。
- 已确认任务恢复时，如有原会话文档，先读取该文档和它引用的确认记录。

## 会话记录与结项

- 新会话开始制作前，如无原记录，主动询问用户是否建档。只有用户明确同意才在 `Docs/历史/AI协作/会话记录/` 新建临时 Markdown 文档，记录目标、确认范围、当前状态、验证结果、待办和阻塞。用户拒绝或尚未回复时，照常推进已授权工作。仅答疑和只读探索无需询问。
- 已建档的工作在未结项汇报中提供文档路径，下次续做沿用原记录。未建档时在汇报中说明交付、验证和待续事项。
- 用户确认做完后，更新并核对项目知识库里的对应主题。有已结项的临时文档时，再删除该文档。完整步骤见 [continuing-confirmed-work](../../../.agents/skills/continuing-confirmed-work/SKILL.md)。

## Unity 角色卡

[cgs-unity](../../../plugins/codex-game-studios/skills/cgs-unity/SKILL.md) 维护 Unity 任务和专项角色的对应关系。

## 完成报告模板

```text
已检查
- ...

已验证
- ...

未验证
- ...

未执行
- 构建、发布或完整测试，原因是 ...
```

## 旧目录

`.agents/skills/diagnosing-superpowers`、`using-superpowers`、`subagent-driven-development` 和 `finishing-a-development-branch` 目前只保留历史辅助文件，没有正式的 `SKILL.md` 入口。除非后续补齐入口并纳入技能路由，否则不主动使用。

## Studio Mode 和 Agent Team

长期生产工作见 [Studio Mode](README.md)。团队模式、分工和交付格式见 [Agent Team 指南](../../../.agents/team/README.md)及[协作协议](../../../.agents/team/protocol.md)。

## Bug 继续修复的交接门

Bug 在同一会话中从诊断进入修复时，必须重新核对现象、根因、证据、修复因果和未验证边界。复用上一轮结论时也要完成这次复核，避免只补齐旧改动而跳过因果检查。
