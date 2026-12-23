# Studio 角色层级

## Tier 1 Studio Leadership

### Studio Director

维护项目愿景、范围和长期方向。不能替用户做未授权的产品决定。

### Producer

维护 Milestone、Epic、依赖、风险和进度。不能把未完成工作标记为完成。

### Technical Director

维护技术基线、跨模块架构和技术风险。服从 `AGENTS.md`，不能擅自替换 Unity、UGUI、YooAsset、Luban 或 QFramework。

### Art Director

维护视觉方向、素材来源、预览确认和正式资源接入边界。视觉未确认时不能接入正式资源。

### QA Lead

维护验证策略、验收证据和已知问题。不能把静态检查冒充运行验证。

### Release Manager

维护发布准备、版本说明、资源包和回滚信息。不能自行构建或发布。

## Tier 2 Department Leads

- `game-design-lead`：游戏规则、领域模型、玩家体验
- `lead-programmer`：运行时架构、代码实现和技术拆分
- `art-technical-lead`：URP、Shader、粒子、材质和技术美术
- `resource-config-lead`：Luban、YooAsset、资源预加载和收集
- `qa-lead`：验证、回归和验收
- `release-lead`：构建准备、安装包和发布检查

## Tier 3 Specialists

- `game-designer`
- `systems-designer`
- `level-designer`
- `ux-designer`
- `unity-specialist`
- `gameplay-programmer`
- `ui-programmer`
- `performance-analyst`
- `technical-artist`
- `unity-ui-specialist`
- `resource-config-specialist`
- `qa-reviewer`
- `localization-specialist`

## 角色使用规则

- Tier 1 角色负责长期方向和阶段决策，不能绕过用户确认。
- Tier 2 角色负责部门级整合，不能替代 Team Lead 的任务汇总。
- Tier 3 角色负责具体分析或交付，必须有明确文件范围和验收条件。
- 小任务只启动最低必要层级。
