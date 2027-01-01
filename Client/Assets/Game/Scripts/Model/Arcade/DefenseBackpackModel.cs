using System;
using QFramework;

namespace Game
{
    /// <summary>保存本局备用武器，每个格子保存一把武器及其耐久。</summary>
    public sealed class DefenseBackpackModel : AbstractModel
    {
        internal DefenseWeaponInstance[] Slots { get; private set; } = Array.Empty<DefenseWeaponInstance>();

        /// <summary>按本局容量配置创建空背包，零格用于对局外状态。</summary>
        internal void Reset(int capacity) =>
            Slots = capacity > 0 ? new DefenseWeaponInstance[capacity] : Array.Empty<DefenseWeaponInstance>();

        protected override void OnInit() => Reset(0);
    }
}
