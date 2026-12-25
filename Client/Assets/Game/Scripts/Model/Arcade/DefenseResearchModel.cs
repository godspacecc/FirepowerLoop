using System.Collections.Generic;
using QFramework;

namespace Game
{
    /// <summary>据点防守研究状态，保存本局已经解锁的研究项目。</summary>
    public sealed class DefenseResearchModel : AbstractModel
    {
        internal readonly HashSet<string> UnlockedResearchIds = new HashSet<string>();
        /// <summary>已扣费且尚未完成的本局研究标识。</summary>
        internal string PendingResearchId;
        /// <summary>研究剩余对局秒数。</summary>
        internal float RemainingSeconds;

        internal void Clear()
        {
            UnlockedResearchIds.Clear();
            PendingResearchId = null;
            RemainingSeconds = 0f;
        }

        protected override void OnInit() => Clear();
    }
}
