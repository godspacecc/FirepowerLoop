using System;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace Game
{
    /// <summary>据点防守进行中对局的本地文件存储，使用临时文件替换保证写入完整。</summary>
    public sealed class DefenseRunFileStore
    {
        private readonly string path;

        public DefenseRunFileStore(long playerId, string root = null)
        {
            if (playerId < 0) throw new ArgumentOutOfRangeException(nameof(playerId));
            path = Path.Combine(root ?? Application.persistentDataPath, "Saves", "defense-run-" + playerId + ".json");
        }

        public bool TryRead(out DefenseRunSaveData data, out string error)
        {
            data = null;
            error = null;
            try
            {
                if (!File.Exists(path)) return true;
                data = JsonConvert.DeserializeObject<DefenseRunSaveData>(File.ReadAllText(path));
                if (data == null || data.SaveVersion < 1 || data.SaveVersion > DefenseRunSaveData.CurrentVersion ||
                    string.IsNullOrEmpty(data.RunId))
                {
                    data = null;
                    error = "据点防守存档内容无效";
                    return false;
                }
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        public bool TrySave(DefenseRunSaveData data, out string error)
        {
            error = null;
            if (data == null || data.SaveVersion != DefenseRunSaveData.CurrentVersion ||
                data.Wave?.Phase != DefenseWavePhase.Rest || string.IsNullOrEmpty(data.RunId))
            {
                error = "据点防守存档内容无效";
                return false;
            }
            string temporary = path + ".tmp";
            try
            {
                var directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                File.WriteAllText(temporary, JsonConvert.SerializeObject(data, Formatting.None));
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                try { if (File.Exists(temporary)) File.Delete(temporary); } catch { }
                return false;
            }
        }

        public bool TryDelete(out string error)
        {
            error = null;
            try
            {
                if (File.Exists(path)) File.Delete(path);
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }
    }

    /// <summary>据点防守进行中对局的普通数据快照。</summary>
    public sealed class DefenseRunSaveData
    {
        /// <summary>第五版记录已扣费的建筑修复进度。</summary>
        public const int CurrentVersion = 5;
        public int SaveVersion { get; set; } = CurrentVersion;
        public string RunId { get; set; }
        public string RuleId { get; set; }
        public string MapId { get; set; }
        public int CharacterId { get; set; }
        public int BaseHealth { get; set; }
        public int BaseMaxHealth { get; set; }
        public DefensePickupLocation BasePosition { get; set; }
        public float BaseBuildRemainingSeconds { get; set; }
        /// <summary>主据点的修复剩余秒数和完工恢复量。</summary>
        public float BaseRepairRemainingSeconds { get; set; }
        public int BaseRepairHealth { get; set; }
        public DefensePlayerSaveData Player { get; set; }
        public System.Collections.Generic.Dictionary<string, int> CraftedItems { get; set; } = new();
        public DefenseWaveSaveData Wave { get; set; }
        public DefenseSupplySaveData Supply { get; set; }
        public DefenseFacilitySaveData Facility { get; set; }
        public DefenseResearchSaveData Research { get; set; }
    }

    /// <summary>角色位置、生命和步枪弹匣的续玩数据。</summary>
    public sealed class DefensePlayerSaveData
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float FacingX { get; set; }
        public float FacingY { get; set; }
        public float HurtClock { get; set; }
        public int Health { get; set; }
        public int Rounds { get; set; }
        public float ReloadRemaining { get; set; }
        public float ReloadDuration { get; set; }
    }

    public sealed class DefenseWaveSaveData
    {
        public int WaveIndex { get; set; }
        public DefenseWavePhase Phase { get; set; }
        public float PhaseRemainingSeconds { get; set; }
    }

    public sealed class DefenseSupplySaveData
    {
        public System.Collections.Generic.Dictionary<string, int> Inventory { get; set; } = new System.Collections.Generic.Dictionary<string, int>();
        public System.Collections.Generic.Dictionary<string, int> PickupRemaining { get; set; } = new System.Collections.Generic.Dictionary<string, int>();
        public System.Collections.Generic.Dictionary<string, DefensePickupLocation> PickupPositions { get; set; } = new();
    }

    /// <summary>未拾取物资的地图平面坐标。</summary>
    public sealed class DefensePickupLocation
    {
        public float X { get; set; }
        public float Y { get; set; }
    }

    public sealed class DefenseFacilitySaveData
    {
        public System.Collections.Generic.List<DefenseFacilitySaveEntry> Facilities { get; set; } = new System.Collections.Generic.List<DefenseFacilitySaveEntry>();
        /// <summary>旧检查点中尚未建成且使用固定点位的设施。</summary>
        public DefenseBuildSaveEntry[] PendingBuilds { get; set; } = new DefenseBuildSaveEntry[0];
    }

    /// <summary>已扣费且未完工的建筑及其剩余对局时间。</summary>
    public sealed class DefenseBuildSaveEntry
    {
        public string PointId { get; set; }
        public string FacilityId { get; set; }
        public float RemainingSeconds { get; set; }
    }

    public sealed class DefenseFacilitySaveEntry
    {
        public string InstanceId { get; set; }
        public string FacilityId { get; set; }
        public string PointId { get; set; }
        /// <summary>新检查点中的建筑坐标。旧检查点仍通过 PointId 找回坐标。</summary>
        public DefensePickupLocation Position { get; set; }
        /// <summary>预设设施的朝向与初建来源，旧记录使用默认值。</summary>
        public byte QuarterTurns { get; set; }
        public bool IsMapPreset { get; set; }
        public float BuildRemainingSeconds { get; set; }
        public int Level { get; set; }
        public int Health { get; set; }
        public int MaxHealth { get; set; }
        /// <summary>记录设施曾经掉血，以便满血续玩时也能恢复已经显示的血条。</summary>
        public bool HasTakenDamage { get; set; }
        /// <summary>已扣费的设施升级剩余时间。</summary>
        public float UpgradeRemainingSeconds { get; set; }
        /// <summary>设施的修复剩余秒数和完工恢复量。</summary>
        public float RepairRemainingSeconds { get; set; }
        public int RepairHealth { get; set; }
        public float AttackCooldown { get; set; }
    }

    public sealed class DefenseResearchSaveData
    {
        public System.Collections.Generic.List<string> UnlockedResearchIds { get; set; } = new System.Collections.Generic.List<string>();
        /// <summary>进行中的研究及其剩余对局时间。</summary>
        public string PendingResearchId { get; set; }
        public float RemainingSeconds { get; set; }
    }

}
