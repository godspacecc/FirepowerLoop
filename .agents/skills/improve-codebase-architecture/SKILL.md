---
name: improve-codebase-architecture
description: 用于发现与当前任务直接相关的架构改进候选项。
---

# improve-codebase-architecture

用于发现与当前任务直接相关的架构改进候选项。

## 流程

1. 只扫描任务涉及的模块。
2. 以现有调用关系、生命周期和数据所有权为证据。
3. 只提出可验证且服务当前目标的改进，不顺手重构无关代码。

## 项目边界

- 服从仓库根目录 AGENTS.md 和现有项目技能。
- 不修改生成输出代替配置源，不改变 Unity、UGUI、YooAsset、Luban 或 QFramework 基线。
- 不自行扩大任务范围，不授权提交、推送、构建或发布。
