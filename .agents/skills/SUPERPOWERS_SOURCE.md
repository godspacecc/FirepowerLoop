# Superpowers 技能来源

- 上游仓库：<https://github.com/obra/superpowers>
- 固定提交：`8ca22dba9a94f28898bbce59f2537ff4d87c747d`
- 接入历史：最初引入上游 `skills/` 下的 15 个技能目录。当前 FirepowerLoop 只保留经本项目适配的通用流程；不把上游内容视为不可修改的规则，也不安装 Codex App 全局插件或更改用户级配置。
- 本项目已退役 `diagnosing-superpowers`、`subagent-driven-development` 和 `finishing-a-development-branch`。原 `using-superpowers` 入口已改名为 `using-project-skills`。保留技能及其跨技能引用必须遵守 FirepowerLoop 的 `AGENTS.md`；平台适配只保留已验证的 Codex/Windows 用法，不要求默认委派、创建 worktree、运行完整测试或重复索要已获授权的确认。
- 许可证：MIT，全文见同目录 `SUPERPOWERS_LICENSE.txt`。

更新上游内容时先核对固定提交、许可证和本项目 `AGENTS.md` 的 Unity/MCP、测试、worktree 与授权边界。只引入明确需要的技能内容；先审查脚本用途和 Windows 兼容性，不直接运行上游脚本。
