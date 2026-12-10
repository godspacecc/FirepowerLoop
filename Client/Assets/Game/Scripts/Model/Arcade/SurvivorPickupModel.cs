using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者本局经验与金币掉落集合及其持久结算计时。</summary>
    public sealed class SurvivorPickupModel : AbstractModel
    {
        /// <summary>地面经验规则实体，表现对象由 SurvivorPickupSystem 投影。</summary>
        internal readonly Dictionary<int, (Vector2 Position, long Experience)> Drops = new();
        /// <summary>地面金币规则实体，表现对象由 SurvivorPickupSystem 投影。</summary>
        internal readonly Dictionary<int, Vector2> GoldDrops = new();
        /// <summary>遍历字典时复用的稳定 ID 缓冲区。</summary>
        internal readonly List<int> ExperienceDropIds = new();
        internal readonly List<int> GoldDropIds = new();
        /// <summary>全域拾取边界和金币存档失败重试时间。</summary>
        internal double GlobalPickupInterval, NextGlobalPickup;
        internal int GlobalGoldThroughId;
        internal float GoldRetryRemaining;

        protected override void OnInit() { }
    }
}
