using QFramework;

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
        Victory,
        Failed,
    }
}
