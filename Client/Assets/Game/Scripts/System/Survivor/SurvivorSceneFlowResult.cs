using System;

namespace Game
{
    /// <summary>幸存者场景流程的结果，包含错误类型和详细说明。</summary>
    public readonly struct SurvivorSceneFlowResult
    {
        private SurvivorSceneFlowResult(bool success, SurvivorErrorCode errorCode, string errorDetail)
        {
            Success = success;
            ErrorCode = errorCode;
            ErrorDetail = errorDetail;
        }

        /// <summary>场景切换是否成功。</summary>
        public bool Success { get; }

        /// <summary>错误类型；操作成功时为 None。</summary>
        public SurvivorErrorCode ErrorCode { get; }

        /// <summary>供日志或失败提示使用的额外诊断信息。</summary>
        public string ErrorDetail { get; }

        /// <summary>创建成功结果。</summary>
        public static SurvivorSceneFlowResult Ok() => new SurvivorSceneFlowResult(true, SurvivorErrorCode.None, null);

        /// <summary>创建带明确错误类别的失败结果。</summary>
        public static SurvivorSceneFlowResult Fail(SurvivorErrorCode errorCode, string errorDetail = null)
        {
            if (errorCode == SurvivorErrorCode.None)
                throw new ArgumentOutOfRangeException(nameof(errorCode), "失败结果不能使用 None。");
            return new SurvivorSceneFlowResult(false, errorCode, errorDetail);
        }
    }
}
