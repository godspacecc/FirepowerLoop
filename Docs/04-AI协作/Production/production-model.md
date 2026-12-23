# Studio 生产模型

## 层级

```text
Milestone
└─ Epic
   └─ Story
      └─ Team Task
         └─ Agent Work Item
```

## Milestone

一组有共同交付目标的 Epic。记录目标、时间约束、验收条件和风险。

## Epic

一个能够拆成多个 Story 的系统目标，例如幸存者强化系统、启动流程、资源更新或 UI 体系。

## Story

一个玩家、开发者或运营方可理解的独立结果。Story 必须有验收条件和依赖。

## Team Task

一次 Team 可以完成和验证的工作包。使用 `.agents/team/templates/task-brief.md`。

## Agent Work Item

分配给单个 Agent 的独立子任务，必须有明确文件范围和交付物。

## 与项目总清单的关系

`Docs/02-生产计划/执行总清单.md` 仍然记录项目任务的权威状态。Studio 文档负责长期结构和生产决策，Team 文件负责当前协作细节。
