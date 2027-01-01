using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>据点防守本局状态，保存对局身份、地图、角色和据点结果。</summary>
    public sealed class DefenseRunModel : AbstractModel
    {
        public bool Active { get; internal set; }
        public string RunId { get; internal set; }
        public string RuleId { get; internal set; }
        public string MapId { get; internal set; }
        public int CharacterId { get; internal set; }
        public int BaseHealth { get; internal set; }
        public int BaseMaxHealth { get; internal set; }
        /// <summary>主据点开局或重建后所在的战场平面坐标。</summary>
        internal Vector2 BasePosition { get; set; }
        /// <summary>主据点施工剩余秒数。生命和剩余时间都为零时可以选址重建。</summary>
        internal float BaseBuildRemainingSeconds { get; set; }
        /// <summary>主据点已扣费的修复剩余对局秒数。</summary>
        internal float BaseRepairRemainingSeconds { get; set; }
        /// <summary>主据点修复开工时买下的生命恢复量。</summary>
        internal int BaseRepairHealth { get; set; }
        public DefenseRunPhase Phase { get; internal set; }

        internal void Clear()
        {
            Active = false;
            RunId = null;
            RuleId = null;
            MapId = null;
            CharacterId = 0;
            BaseHealth = 0;
            BaseMaxHealth = 0;
            BasePosition = Vector2.zero;
            BaseBuildRemainingSeconds = 0f;
            BaseRepairRemainingSeconds = 0f;
            BaseRepairHealth = 0;
            Phase = DefenseRunPhase.None;
        }

        protected override void OnInit() => Clear();
    }

    /// <summary>据点防守本局阶段。</summary>
    public enum DefenseRunPhase
    {
        None,
        Preparing,
        Playing,
        Paused,
        Evacuated,
        Failed,
    }
}
