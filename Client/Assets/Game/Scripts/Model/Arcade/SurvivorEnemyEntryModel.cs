using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者敌人爬出状态与命中采样缓存；状态按敌人稳定编号保存。</summary>
    public sealed class SurvivorEnemyEntryModel : AbstractModel
    {
        /// <summary>每名敌人的爬出时间轴，直到敌人离场才删除。</summary>
        internal readonly Dictionary<int, SurvivorGroundEntryState> Crawls = new();
        /// <summary>本帧仍在爬出的敌人 ID，供弹丸查询复用。</summary>
        internal readonly List<int> ActiveIds = new();
        /// <summary>按敌种缓存的正式动作身体采样序列。</summary>
        internal readonly Dictionary<string, ArcadeHitPoseSequence> HitPoses = new(System.StringComparer.Ordinal);
        /// <summary>爬出命中几何使用的敌种视觉缩放。</summary>
        internal readonly Dictionary<string, Vector3> VisualScales = new(System.StringComparer.Ordinal);
        /// <summary>爬出刷点的独立随机流，重开时延续既有随机行为。</summary>
        internal readonly System.Random Random = new();

        /// <summary>新局清除实体进度，但保留已校验的只读动作采样配置。</summary>
        public void BeginRun(){Crawls.Clear();ActiveIds.Clear();}

        protected override void OnInit() { }
    }
}
