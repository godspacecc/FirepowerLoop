using System;
using System.Collections.Generic;
using QFramework;

namespace Game
{
    /// <summary>等待撤离确认的本局武器发现与研究进度。</summary>
    public sealed class DefenseWeaponCodexModel : AbstractModel
    {
        internal readonly HashSet<string> Discovered = new(StringComparer.Ordinal);
        internal readonly HashSet<string> Researched = new(StringComparer.Ordinal);

        protected override void OnInit() { }

        internal void Clear()
        {
            Discovered.Clear();
            Researched.Clear();
        }
    }
}
