using System.Collections.Generic;
using QFramework;

namespace Game
{
    /// <summary>据点防守研究状态，保存本局已经解锁的研究项目。</summary>
    public sealed class DefenseResearchModel : AbstractModel
    {
        internal readonly HashSet<string> UnlockedResearchIds = new HashSet<string>();

        internal void Clear() => UnlockedResearchIds.Clear();

        protected override void OnInit() => Clear();
    }
}
