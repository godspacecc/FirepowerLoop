using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>据点防守物资状态，保存库存和地图物资点剩余数量。</summary>
    public sealed class DefenseSupplyModel : AbstractModel
    {
        internal readonly Dictionary<string, int> Inventory = new Dictionary<string, int>();
        internal readonly Dictionary<string, int> PickupRemaining = new Dictionary<string, int>();
        /// <summary>未拾取物资在地图平面上的位置。</summary>
        internal readonly Dictionary<string, Vector2> PickupPositions = new();

        internal void Clear()
        {
            Inventory.Clear();
            PickupRemaining.Clear();
            PickupPositions.Clear();
        }

        protected override void OnInit() => Clear();
    }
}
