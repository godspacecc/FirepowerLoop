using System;
using QFramework;

namespace Game
{
    /// <summary>客户端测试指令解析与执行后返回的结果类别。</summary>
    public enum TestCmdResultCode
    {
        /// <summary>输入内容为空。</summary>
        EmptyInput,
        /// <summary>没有匹配到已注册的指令。</summary>
        UnknownCommand,
        /// <summary>指令参数不符合要求的用法。</summary>
        UsageError,
        /// <summary>数量参数无效。</summary>
        InvalidAmount,
        /// <summary>指定的物品不存在。</summary>
        ItemNotFound,
        /// <summary>当前游戏状态不允许执行该指令。</summary>
        StateRejected,
        /// <summary>背包没有足够的空位。</summary>
        BagFull,
        /// <summary>物品复制已全部完成。</summary>
        CloneComplete,
        /// <summary>物品复制仅部分完成。</summary>
        ClonePartial,
        /// <summary>清空背包已完成。</summary>
        ClearBagComplete,
        /// <summary>游戏时间参数无效。</summary>
        InvalidGameMinutes,
        /// <summary>推进游戏时间已完成。</summary>
        AdvanceTimeComplete,
        /// <summary>指定的角色属性不存在。</summary>
        UnknownAttribute,
        /// <summary>属性值无法解析或不符合格式。</summary>
        InvalidAttributeValue,
        /// <summary>属性值超出允许范围。</summary>
        AttributeOutOfRange,
        /// <summary>角色属性已设置完成。</summary>
        AttributeSetComplete,
        /// <summary>网络诊断日志开关已更新。</summary>
        NetworkDiagnosticsChanged,
        /// <summary>普通地图敌人血条显示开关已更新。</summary>
        UnitHealthBarsChanged,
        /// <summary>玩家视角模式已更新。</summary>
        CameraModeChanged,
        /// <summary>移动端输入模式已更新。</summary>
        MobileInputModeChanged,
        /// <summary>指令执行过程中发生错误。</summary>
        ExecutionFailed,
        /// <summary>输入的指令缺少客户端或服务器前缀。</summary>
        PrefixRequired,
        /// <summary>执行服务器指令时，客户端未连接服务器。</summary>
        ServerNotConnected,
        /// <summary>服务器指令请求超时。</summary>
        ServerTimeout,
        /// <summary>服务器指令执行期间连接已断开。</summary>
        ServerDisconnected,
        /// <summary>当前指令请求已取消。</summary>
        Canceled,
        /// <summary>服务器未识别该指令。</summary>
        ServerUnknownCommand,
        /// <summary>服务器指令执行失败。</summary>
        ServerExecutionFailed,
        /// <summary>无法获取服务器指令目录。</summary>
        ServerCatalogUnavailable,
        /// <summary>服务器指令执行完成。</summary>
        ServerCommandComplete,
        /// <summary>街机模式相关指令执行完成。</summary>
        ArcadeCommandComplete,
        /// <summary>外观展示页已打开。</summary>
        AppearanceGalleryOpened,
        /// <summary>运行日志页面已请求打开。</summary>
        RuntimeLogOpenRequested,
        /// <summary>地形诊断信息已生成。</summary>
        TerrainDiagnosticsComplete,
        /// <summary>玩家外观已更新。</summary>
        PlayerAppearanceChanged,
        /// <summary>天气设置已更新。</summary>
        WeatherChanged,
        /// <summary>幸存者生成设置已更新。</summary>
        SurvivorSpawnChanged,
        /// <summary>幸存者昼夜时间已更新。</summary>
        SurvivorDayNightTimeChanged,
        /// <summary>已请求进入联机大厅。</summary>
        OnlineEntryRequested,
        /// <summary>固定建筑制作设置已更新。</summary>
        MapBuildChanged
    }

    public readonly struct TestCmdExecutionResult
    {
        public TestCmdExecutionResult(
            bool recognized,
            bool success,
            TestCmdResultCode code,
            string message,
            int affectedAmount = 0,
            int rejectedAmount = 0,
            string attributeId = null,
            double beforeValue = 0d,
            double afterValue = 0d,
            long serverTime = 0,
            int affectedItemId = 0)
        {
            Recognized = recognized;
            Success = success;
            Code = code;
            Message = message ?? string.Empty;
            AffectedAmount = affectedAmount;
            RejectedAmount = rejectedAmount;
            AttributeId = attributeId ?? string.Empty;
            BeforeValue = beforeValue;
            AfterValue = afterValue;
            ServerTime = serverTime;
            AffectedItemId = affectedItemId;
        }

        public bool Recognized { get; }
        public bool Success { get; }
        public TestCmdResultCode Code { get; }
        public string Message { get; }
        public int AffectedAmount { get; }
        public int RejectedAmount { get; }
        public string AttributeId { get; }
        public double BeforeValue { get; }
        public double AfterValue { get; }
        public long ServerTime { get; }
        public int AffectedItemId { get; }
    }

    /// <summary>测试工具模型，负责保存最近结果和当前测试选项。</summary>
    public sealed class TestCmdModel : AbstractModel
    {
        public const string RecentCategoryId = "recent";
        public TestCmdExecutionResult LastResult { get; private set; }
        public bool HasLastResult { get; private set; }
        /// <summary>是否显示普通地图敌人的头顶血条；默认关闭，退出程序后重置。</summary>
        public bool UnitHealthBarsVisible { get; private set; }
        /// <summary>当前测试角色的整套外观编号；0 表示使用默认外观，退出程序后重置。</summary>
        public int PlayerAppearanceIndex { get; private set; }
        public static System.Collections.Generic.IReadOnlyList<string> PlayerAppearanceNames { get; } = Array.AsReadOnly(new[]
        {
            "男·衬衫", "男·西装", "女·商务装", "女·长外套", "女·夹克", "女·警服", "男·连帽衫", "男·夹克", "男·警服"
        });
        /// <summary>设置角色外观编号；编号无效或与当前相同时不会修改。</summary>
        public bool SetPlayerAppearanceIndex(int index)
        {
            if (index < 0 || index > PlayerAppearanceNames.Count || index == PlayerAppearanceIndex) return false;
            PlayerAppearanceIndex = index;
            return true;
        }

        protected override void OnInit()
        {
        }

        public void SetLastResult(TestCmdExecutionResult result)
        {
            LastResult = result;
            HasLastResult = true;
        }

        public bool SetUnitHealthBarsVisible(bool visible)
        {
            if (UnitHealthBarsVisible == visible)
            {
                return false;
            }

            UnitHealthBarsVisible = visible;
            return true;
        }
    }
}
