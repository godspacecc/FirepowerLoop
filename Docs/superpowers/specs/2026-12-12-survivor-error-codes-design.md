# Survivor 错误码枚举化设计

**设计日期：** 2026-12-12

**状态：** 用户已确认书面规格与实施计划；Native 执行中。

## 目标

让幸存者钱包、角色选择和开局流程中的机器错误类型使用枚举传递。错误产生处选择具名枚举成员，界面按枚举映射现有生成式 `Texts` 文案，避免各处重复写字符串错误码和拼接本地化键。可读诊断详情单独保存，不参与错误分类。

## 已核实现状

- `SurvivorSceneFlowResult.Error` 是 `string`。它既承载 `character.*`、`wallet.*` 错误码，也承载开始流程中的中文说明、地图失败详情和异常消息。
- `SurvivorGoldFileStore`、`SurvivorEconomySystem`、角色配置读取路径和玩家表现入口直接写入 `wallet.*`、`character.*` 字符串；`character.appearance_failed` 还会作为异常消息穿过开局流程。
- `StartUICtrl`、`SurvivorEntryUICtrl`、`MainMenuShopUICtrl` 各自重复比较字符串并拼出 `ui.character.*` 键。
- `Texts.CharacterError`、`Texts.CharacterInsufficient`、`Texts.CharacterNotOwned`、`Texts.CharacterReadFailed` 和 `Texts.SurvivorErrorOpen` 已存在，可供本次映射复用。
- `wallet.insufficient` 当前由钱包购买逻辑产生，幸存者开局本身不会触发购买；由于它与角色/钱包错误共用商店显示路径，统一类型时仍需覆盖。

## 推荐设计

新增共享的 `SurvivorErrorCode` 枚举，目标路径为 `Client/Assets/Game/Scripts/Utility/SurvivorErrorCode.cs`，作为 Utility、System 和 Controller 共同使用的领域错误类型。首批成员覆盖已核实的错误：

```csharp
public enum SurvivorErrorCode
{
    None,
    WalletReadFailed,
    WalletInsufficient,
    WalletInvalidProduct,
    WalletRunInactive,
    WalletTransactionFailed,
    CharacterNotOwned,
    CharacterUnknown,
    CharacterRunActive,
    CharacterConfigFailed,
    CharacterIconConfigFailed,
    CharacterAppearanceFailed,
    SceneBusy,
    RunAlreadyActive,
    EntryCancelled,
    SceneLoadFailed,
    ResourcePreparationFailed,
    Unexpected
}
```

错误产生接口返回 `SurvivorErrorCode`；需要保留文件、地图或异常上下文时，另带 `errorDetail`。`SurvivorSceneFlowResult` 改为保存 `ErrorCode` 与 `ErrorDetail`，`Fail` 接收枚举及可选详情。已知失败（包括玩家表现入口的 `CharacterAppearanceFailed`）以枚举传递；未知异常和底层地图错误映射到明确的场景错误类别，原始详情保留用于日志和现有失败提示。

`None` 只表示成功结果；失败工厂拒绝 `None`，避免失败结果携带空错误类别。

在 `Client/Assets/Game/Scripts/Controller/Base/SurvivorErrorText.cs` 增加统一的 `SurvivorErrorText` 映射入口，所有角色、商店、开始界面和离场结果界面共用它：

- `WalletInsufficient`、`WalletReadFailed`、`CharacterNotOwned` 分别返回现有的 `Texts.CharacterInsufficient`、`Texts.CharacterReadFailed`、`Texts.CharacterNotOwned`。
- 其他钱包或角色错误返回 `Texts.CharacterError`。
- 场景、取消和资源准备失败优先保留已有 `ErrorDetail` 展示；无详情时返回 `Texts.SurvivorErrorOpen`。
- `None` 映射为空字符串；成功结果不进入失败提示流程。
- 映射只接收枚举，不根据详情内容判断类型或拼接本地化键。

## 方案比较

1. **保留字符串，只把 `Loc.T` 改成 `Texts`**：变更小，但错误产生与分支判断仍可能拼错或漏映射，未满足用户指出的类型安全目标。
2. **错误码枚举化，诊断详情分开，界面统一映射 `Texts`（推荐）**：错误产生处和处理处共享编译期可检查的成员；保留异常和地图上下文；复用当前生成文本体系。
3. **整体迁移 Unity Localization 包**：可改变表格编辑、组件绑定和格式化流程，但超出本次错误类型问题，也不能单独替代业务错误枚举。

## 范围与行为

- 覆盖钱包文件存储、角色经济/选择、角色配置和玩家表现入口错误码、幸存者场景流结果，以及 `StartUICtrl`、`SurvivorEntryUICtrl`、`MainMenuShopUICtrl`、`PauseUICtrl`、`SurvivorResultUICtrl` 等现有消费者。
- 消除这些代码路径中作为机器身份使用的硬编码错误字符串和重复字符串映射。
- 保留现有本地化 JSON 键和文本；不新增视觉资源，不改变资源地址或玩法规则。
- 可读的地图错误和异常详情继续独立保留；本次不迁移项目内其他无关 `Loc.T` 调用，也不替换底层本地化框架。

## 验收与检查

- 所有已覆盖的错误产生处使用 `SurvivorErrorCode`，相关 API 和消费方签名一致。
- 产品代码不再用 `"wallet.*"`、`"character.*"` 字符串比较决定错误文案。
- 每个枚举值都有明确文案映射或明确的详情回退；现有错误提示及异常诊断信息按上述规则保留。
- 仅做静态引用核对和差异检查；不运行测试、Player Build 或资源打包。

## 审阅记录

- 用户 2026-12-12 针对开局错误提示方案回复“确认”，并明确指出错误身份应由枚举而非硬编码字符串表示。本规格将该要求扩展到共用的钱包/角色错误产生点和重复界面映射；是否需要调整范围可在审阅时修正。
- 用户随后回复“就这样改吧”，确认本书面规格及范围。
- 用户 2026-12-12 确认实施计划无误并选择 Native；Tasks 1–5 已实现并完成静态审查，按已确认计划未运行测试或构建。
