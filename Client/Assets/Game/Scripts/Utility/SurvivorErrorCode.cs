using System;

namespace Game
{
    /// <summary>幸存者钱包、角色和场景流程共用的机器错误类型。</summary>
    public enum SurvivorErrorCode
    {
        /// <summary>操作成功，没有错误。</summary>
        None,
        /// <summary>读取幸存者钱包失败。</summary>
        WalletReadFailed,
        /// <summary>购买幸存者角色时余额不足。</summary>
        WalletInsufficient,
        /// <summary>幸存者角色商品配置无效。</summary>
        WalletInvalidProduct,
        /// <summary>当前没有可写入的幸存者对局。</summary>
        WalletRunInactive,
        /// <summary>幸存者钱包事务写入失败。</summary>
        WalletTransactionFailed,
        /// <summary>角色不存在或无法在目录中找到。</summary>
        CharacterUnknown,
        /// <summary>角色目录配置读取失败。</summary>
        CharacterConfigFailed,
        /// <summary>角色头像目录配置读取失败。</summary>
        CharacterIconConfigFailed,
        /// <summary>当前对局不允许更换角色。</summary>
        CharacterRunActive,
        /// <summary>玩家尚未拥有所选角色。</summary>
        CharacterNotOwned,
        /// <summary>准备角色外观失败。</summary>
        CharacterAppearanceFailed,
        /// <summary>幸存者场景正忙于切换。</summary>
        SceneBusy,
        /// <summary>已有一场幸存者对局正在进行。</summary>
        RunAlreadyActive,
        /// <summary>幸存者开局流程被取消。</summary>
        EntryCancelled,
        /// <summary>幸存者战场场景加载失败。</summary>
        SceneLoadFailed,
        /// <summary>幸存者对局资源准备失败。</summary>
        ResourcePreparationFailed,
        /// <summary>发生未分类的幸存者流程错误。</summary>
        Unexpected
    }

    /// <summary>跨越异常式接口边界时保留已知错误类别和独立诊断详情。</summary>
    public sealed class SurvivorErrorException : InvalidOperationException
    {
        /// <summary>创建带错误类别及可选诊断详情的异常。</summary>
        public SurvivorErrorException(SurvivorErrorCode errorCode, string detail = null)
            : base(string.IsNullOrEmpty(detail) ? "幸存者流程失败" : detail)
        {
            if (errorCode == SurvivorErrorCode.None)
                throw new ArgumentOutOfRangeException(nameof(errorCode), "失败异常不能使用 None。");

            ErrorCode = errorCode;
            Detail = detail;
        }

        /// <summary>机器可检查的错误类别。</summary>
        public SurvivorErrorCode ErrorCode { get; }

        /// <summary>供日志和失败提示使用的独立诊断详情。</summary>
        public string Detail { get; }
    }
}
