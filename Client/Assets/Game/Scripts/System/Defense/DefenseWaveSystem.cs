using System;
using QFramework;
using UnityEngine;
using Random = System.Random;

namespace Game
{
    /// <summary>据点防守波次规则系统，负责阶段推进和生成配额。</summary>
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
            if (!TryGetWave(config, 1, out var firstWave)) return;
            Model.WaveIndex = 1;
            Model.Phase = DefenseWavePhase.Rest;
            Model.PhaseRemainingSeconds = firstWave.PreparationSeconds;
            Model.SpawnClock = 0;
        }

        public void Stop() => Model.Clear();

        /// <summary>读取指定波次的完整休整时长，用于重新开始该波。</summary>
        internal float PreparationSeconds(int waveIndex)
            => TryGetWave(config, waveIndex, out var wave) ? wave.PreparationSeconds : 0f;

        /// <summary>推进休整和进攻计时；刷怪提交由对局协调层在阶段变化后处理。</summary>
        public bool Tick(float seconds, int aliveEnemyCount)
        {
            if (seconds <= 0 || config == null || Model.Phase == DefenseWavePhase.None || Model.Phase == DefenseWavePhase.Completed) return false;
            Model.PhaseRemainingSeconds = Math.Max(0, Model.PhaseRemainingSeconds - seconds);
            if (!TryGetWave(config, Model.WaveIndex, out var wave)) return false;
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
            if (!config.Rule.EndlessWaves && Model.WaveIndex >= config.Rule.TotalWaves)
            {
                Model.Phase = DefenseWavePhase.Completed;
                return true;
            }
            // 存档和 HUD 仍用整数记录波次，达到表示上限时继续开波。
            if (Model.WaveIndex < int.MaxValue) Model.WaveIndex++;
            Model.SpawnedCount = 0;
            Model.DefeatedCount = 0;
            Model.SpawnClock = 0;
            Model.Phase = DefenseWavePhase.Rest;
            Model.PhaseRemainingSeconds = PreparationSeconds(Model.WaveIndex);
            return true;
        }

        public bool TryConsumeSpawn(float seconds, out string enemyId)
            => TryConsumeSpawn(seconds, out enemyId, out _);

        /// <summary>按本波已生成序号分配敌种及偏好的来敌方向。</summary>
        internal bool TryConsumeSpawn(float seconds, out string enemyId, out Vector2 preferredDirection)
        {
            enemyId = null;
            preferredDirection = default;
            if (config == null || Model.Phase != DefenseWavePhase.Assault || Model.WaveIndex <= 0) return false;
            if (!TryGetWave(config, Model.WaveIndex, out var wave) || Model.SpawnedCount >= wave.EnemyCount) return false;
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
                    preferredDirection = GetPreferredDirection(Model.WaveIndex, Model.SpawnedCount, wave.SecondarySpawnPercent);
                    return true;
                }
                roll -= weights[i];
            }
            return false;
        }

        /// <summary>敌人真正创建后才消耗本波配额。</summary>
        internal void ConfirmSpawn() => Model.SpawnedCount++;

        /// <summary>主攻方向逐波轮换，副攻从相邻方向均匀穿插，重试沿用同一序号。</summary>
        private static Vector2 GetPreferredDirection(int waveIndex, int spawnedCount, int secondaryPercent)
        {
            if (secondaryPercent == 0) return Vector2.zero;
            // 以比例区间的中间位置刷出副攻，避免副攻集中到波次尾部。
            long scaled = (long)spawnedCount * secondaryPercent + 50;
            bool secondary = (scaled + secondaryPercent) / 100 > scaled / 100;
            int directionIndex = ((waveIndex - 1) % 4 + (secondary ? 1 : 0)) % 4;
            return directionIndex switch
            {
                0 => Vector2.up,
                1 => Vector2.right,
                2 => Vector2.down,
                _ => Vector2.left
            };
        }

        /// <summary>按实际波次解析配置，末波之后沿用末波参数并增加敌人配额。</summary>
        internal static bool TryGetWave(DefenseConfigCatalogDefinition config, int index, out DefenseWaveDefinition result)
        {
            result = default;
            if (config == null || index < 1 || (!config.Rule.EndlessWaves && index > config.Rule.TotalWaves)) return false;
            var templateIndex = Math.Min(index, config.Rule.TotalWaves);
            foreach (var wave in config.Waves)
            {
                if (wave.RuleId != config.Rule.Id || wave.WaveIndex != templateIndex) continue;
                if (index == templateIndex)
                {
                    result = wave;
                    return true;
                }

                var extraEnemies = (long)(index - templateIndex) * config.Rule.EndlessEnemyCountIncrement;
                var enemyCount = (int)Math.Min(config.Rule.EndlessEnemyCountCap, wave.EnemyCount + extraEnemies);
                result = new DefenseWaveDefinition(wave.Id, wave.RuleId, index, wave.PreparationSeconds,
                    wave.DurationSeconds, enemyCount, wave.SpawnIntervalSeconds, wave.EnemyWeights, wave.SecondarySpawnPercent);
                return true;
            }
            return false;
        }
    }
}
