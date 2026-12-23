# FirepowerLoop Studio Mode

这是 FirepowerLoop 的长期 AI 协作和项目生产层。它管理阶段、长期设计、Epic、风险、质量和发布准备，不实现具体玩法，也不改变 `AGENTS.md` 规定的项目范围。

## 适用范围

Studio Mode 可以服务于任何 FirepowerLoop 工作，包括街机幸存者、联机通信、账号、设置、匹配、房间、聊天、工具链和发布准备。具体工作仍必须服从当前任务范围和项目技术基线。

## 信息优先级

```text
用户最新指令
  > AGENTS.md
    > Docs/04-AI协作 长期决策
      > Docs/02-生产计划/执行总清单.md 当前进度
        > Team 任务简报和 Agent 结果
```

发生冲突时以更高优先级为准，并记录需要修正的文档。

## 阶段

阶段模型见 [`stage-model.md`](stage-model.md)。阶段只是生产状态，不会自动授权实现、测试、构建或发布。

## 文档区域

- `Architecture/`：跨模块架构和接口决策
- `Design/`：跨任务玩法、系统和用户体验设计
- `Production/`：里程碑、Epic、Sprint 和风险
- `QA/`：质量标准、验证计划和验收记录
- `Release/`：发布准备和已知限制
- `Decisions/`：ADR 和长期决策记录
