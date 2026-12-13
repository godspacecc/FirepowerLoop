using QFramework;

namespace Game
{
    /// <summary>幸存者恢复模型，负责保存恢复计时、分数余量和受伤状态。</summary>
    public sealed class SurvivorRecoveryModel : AbstractModel
    {
        /// <summary>当前恢复路线连续满足条件的时间。</summary>
        public double ConditionSeconds { get; private set; }
        /// <summary>尚未达到一点生命的累计治疗余量。</summary>
        public double Fraction { get; private set; }
        /// <summary>当前战斗帧是否发生了实际生命损失。</summary>
        public bool DamagedThisFrame { get; private set; }

        /// <summary>重置恢复进度，防止跨局或取得强化前累积。</summary>
        internal void ResetProgress()
        {
            ConditionSeconds = 0;
            Fraction = 0;
            DamagedThisFrame = false;
        }

        /// <summary>帧开始时清除上一帧的受伤标记。</summary>
        internal void BeginFrame() => DamagedThisFrame = false;

        /// <summary>只记录实际扣血产生的受伤事件。</summary>
        internal void MarkDamaged()
        {
            DamagedThisFrame = true;
        }

        /// <summary>保存连续条件时间与不足一点生命的累计余量。</summary>
        internal void SetProgress(double conditionSeconds, double fraction)
        {
            ConditionSeconds = conditionSeconds;
            Fraction = fraction;
        }

        protected override void OnInit() { }
    }
}
