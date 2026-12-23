---
name: diagnosing-bugs
description: 用于棘手缺陷、偶发错误或性能回退的根因诊断。
---

# diagnosing-bugs

用于棘手缺陷、偶发错误或性能回退的根因诊断。

## 流程

1. 先读取完整错误和项目上下文，建立最小反馈回路。
2. 分开记录观察事实和假设。
3. 用能区分假设的最小观察验证边界。
4. 证据支持后再做最小修复。
5. 按 AGENTS.md 的 Unity MCP、资源和测试规则验证。

## 项目边界

- 服从仓库根目录 AGENTS.md 和现有项目技能。
- 不修改生成输出代替配置源，不改变 Unity、UGUI、YooAsset、Luban 或 QFramework 基线。
- 不自行扩大任务范围，不授权提交、推送、构建或发布。
