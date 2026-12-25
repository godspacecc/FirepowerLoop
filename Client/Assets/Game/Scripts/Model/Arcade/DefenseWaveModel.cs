using QFramework;

namespace Game
{
    /// <summary>据点防守波次状态，独立于物资、设施和研究状态。</summary>
    public sealed class DefenseWaveModel : AbstractModel
    {
        public int WaveIndex { get; internal set; }
        public DefenseWavePhase Phase { get; internal set; }
        public float PhaseRemainingSeconds { get; internal set; }
        public int SpawnedCount { get; internal set; }
        public int DefeatedCount { get; internal set; }
        public int AliveEnemyCount { get; internal set; }
        public float SpawnClock { get; internal set; }

        internal void Clear()
        {
            WaveIndex = 0;
            Phase = DefenseWavePhase.None;
            PhaseRemainingSeconds = 0;
            SpawnedCount = 0;
            DefeatedCount = 0;
            AliveEnemyCount = 0;
            SpawnClock = 0;
        }

        protected override void OnInit() => Clear();
    }

    /// <summary>据点防守波次阶段。</summary>
    public enum DefenseWavePhase
    {
        None,
        Rest,
        Assault,
        Completed,
    }
}
