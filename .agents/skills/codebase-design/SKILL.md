---
name: codebase-design
description: 用于设计或评审 FirepowerLoop 模块边界、接口、seam 和可测试性。
---

# codebase-design

用于设计或评审 FirepowerLoop 模块边界、接口、seam 和可测试性。

## 流程

1. 先检查现有 QFramework Model/System/Controller/View 职责。
2. 优先设计小而清晰的接口，隐藏实现细节。
3. 保留现有技术基线，不引入 DOTS、UI Toolkit 或 Addressables。

## 项目边界

- 服从仓库根目录 AGENTS.md 和现有项目技能。
- 不修改生成输出代替配置源，不改变 Unity、UGUI、YooAsset、Luban 或 QFramework 基线。
- 不自行扩大任务范围，不授权提交、推送、构建或发布。
