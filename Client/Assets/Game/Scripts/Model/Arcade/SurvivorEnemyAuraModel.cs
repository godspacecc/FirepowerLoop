using System.Collections.Generic;
using QFramework;

namespace Game
{
    /// <summary>幸存者敌人光环模型，负责保存光环周期和目标遍历数据。</summary>
    public sealed class SurvivorEnemyAuraModel : AbstractModel
    {
        /// <summary>每个光环来源自上次脉冲后的剩余活动秒数。</summary>
        internal readonly Dictionary<int, double> ElapsedBySource = new();
        /// <summary>敌人系统返回的全体稳定编号复用缓冲。</summary>
        internal readonly List<int> EnemyIds = new();
        /// <summary>当前光环范围目标复用缓冲。</summary>
        internal readonly List<int> TargetIds = new();

        /// <summary>新局清空上局来源计时和查询缓冲。</summary>
        public void BeginRun()
        {
            ElapsedBySource.Clear();
            EnemyIds.Clear();
            TargetIds.Clear();
        }

        protected override void OnInit() { }
    }
}
