using System.Collections.Generic;
using QFramework;

namespace Game
{
    /// <summary>据点防守制作补给状态。</summary>
    public sealed class DefenseCraftingModel : AbstractModel
    {
        internal readonly Dictionary<string, int> Items = new Dictionary<string, int>();
        internal void Clear() => Items.Clear();
        protected override void OnInit() => Clear();
    }
}
