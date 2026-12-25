using System;
using QFramework;

namespace Game
{
    /// <summary>据点防守波次规则系统，当前只维护独立波次状态。</summary>
    public sealed class DefenseWaveSystem : AbstractSystem
    {
        private DefenseWaveModel Model => this.GetModel<DefenseWaveModel>();
        private DefenseConfigCatalogDefinition config;

        protected override void OnInit() { }

        protected override void OnDeinit() => Stop();

        public void Configure(DefenseConfigCatalogDefinition catalog)
            => config = catalog ?? throw new ArgumentNullException(nameof(catalog));

        public void BeginRun()
        {
            Model.Clear();
            if (config == null || config.Waves.Count == 0) return;
            Model.WaveIndex = 1;
            Model.Phase = DefenseWavePhase.Rest;
            Model.PhaseRemainingSeconds = config.Waves[0].PreparationSeconds;
            Model.SpawnClock = 0;
        }

        public void Stop() => Model.Clear();

        /// <summary>读取指定波次的完整休整时长，用于重新开始该波。</summary>
        internal float PreparationSeconds(int waveIndex)
            => TryGetWave(waveIndex, out var wave) ? wave.PreparationSeconds : 0f;

        /// <summary>推进休整和进攻计时；刷怪提交由对局协调层在阶段变化后处理。</summary>
        public bool Tick(float seconds, int aliveEnemyCount)
        {
            if (seconds <= 0 || config == null || Model.Phase == DefenseWavePhase.None || Model.Phase == DefenseWavePhase.Completed) return false;
            Model.PhaseRemainingSeconds = Math.Max(0, Model.PhaseRemainingSeconds - seconds);
            if (!TryGetWave(Model.WaveIndex, out var wave)) return false;
            if (Model.Phase == DefenseWavePhase.Rest)
            {
                if (Model.PhaseRemainingSeconds > 0) return false;
                Model.Phase = DefenseWavePhase.Assault;
                Model.PhaseRemainingSeconds = wave.DurationSeconds;
                return true;
            }
            if (Model.SpawnedCount < wave.EnemyCount || aliveEnemyCount > 0)
            {
                return false;
            }
            if (Model.WaveIndex >= config.Rule.TotalWaves)
            {
                Model.Phase = DefenseWavePhase.Completed;
                return true;
            }
            Model.WaveIndex++;
            Model.SpawnedCount = 0;
            Model.DefeatedCount = 0;
            Model.SpawnClock = 0;
            Model.Phase = DefenseWavePhase.Rest;
            Model.PhaseRemainingSeconds = TryGetWave(Model.WaveIndex, out var nextWave) ? nextWave.PreparationSeconds : 0;
            return true;
        }

        public bool TryConsumeSpawn(float seconds, out string enemyId)
        {
            enemyId = null;
            if (config == null || Model.Phase != DefenseWavePhase.Assault || Model.WaveIndex <= 0) return false;
            var wave = default(DefenseWaveDefinition);
            if (!TryGetWave(Model.WaveIndex, out wave) || Model.SpawnedCount >= wave.EnemyCount) return false;
            Model.SpawnClock -= Math.Max(0, seconds);
            if (Model.SpawnClock > 0) return false;
            Model.SpawnClock = wave.SpawnIntervalSeconds;
            var entries = wave.EnemyWeights.Split(';');
            var weights = new int[entries.Length];
            var ids = new string[entries.Length];
            int total = 0;
            for (int i = 0; i < entries.Length; i++)
            {
                var entry = entries[i].Split(':');
                if (entry.Length != 2 || string.IsNullOrWhiteSpace(entry[0]) ||
                    !int.TryParse(entry[1], out int weight) || weight <= 0 || weight > int.MaxValue - total)
                    return false;
                weights[i] = weight;
                ids[i] = entry[0];
                total += weight;
            }
            // 同一波的同一生成序号稳定选出敌种，读档和重试不推进随机序列。
            int roll = new Random(unchecked(Model.WaveIndex * 397 ^ Model.SpawnedCount)).Next(total);
            for (int i = 0; i < weights.Length; i++)
            {
                if (roll < weights[i])
                {
                    enemyId = ids[i];
                    return true;
                }
                roll -= weights[i];
            }
            return false;
        }

        /// <summary>敌人真正创建后才消耗本波配额。</summary>
        internal void ConfirmSpawn() => Model.SpawnedCount++;

        private bool TryGetWave(int index, out DefenseWaveDefinition result)
        {
            foreach (var wave in config.Waves)
            {
                if (wave.RuleId == config.Rule.Id && wave.WaveIndex == index)
                {
                    result = wave;
                    return true;
                }
            }
            result = default;
            return false;
        }
    }
}
