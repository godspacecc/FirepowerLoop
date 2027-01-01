using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace Game
{
    /// <summary>每个玩家独立保存已撤离带出的武器发现及配方。</summary>
    internal sealed class DefenseWeaponCodexFileStore
    {
        private readonly string path;

        internal DefenseWeaponCodexFileStore(long playerId, string root = null)
        {
            path = Path.Combine(root ?? Application.persistentDataPath, "Saves", $"defense-weapon-codex-{playerId}.json");
        }

        internal bool TryRead(out DefenseWeaponCodexSaveData data, out string error)
        {
            data = null;
            error = null;
            try
            {
                data = File.Exists(path)
                    ? JsonConvert.DeserializeObject<DefenseWeaponCodexSaveData>(File.ReadAllText(path))
                    : new DefenseWeaponCodexSaveData();
                if (data?.Version != 1 || data.Discovered == null || data.Researched == null ||
                    data.Discovered.Contains(null) || data.Researched.Contains(null) ||
                    !data.Researched.IsSubsetOf(data.Discovered))
                {
                    data = null;
                    error = "武器图鉴存档内容无效";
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

        /// <summary>合并本局成果并一次替换原文件。重复结算不会增加重复条目。</summary>
        internal bool TryCommit(DefenseWeaponCodexModel progress, out string error)
        {
            if (progress.Discovered.Count == 0 && progress.Researched.Count == 0)
            {
                error = null;
                return true;
            }
            if (!TryRead(out var data, out error)) return false;
            data.Discovered.UnionWith(progress.Discovered);
            data.Discovered.UnionWith(progress.Researched);
            data.Researched.UnionWith(progress.Researched);
            string temporary = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(temporary, JsonConvert.SerializeObject(data));
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
            finally
            {
                try { if (File.Exists(temporary)) File.Delete(temporary); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    /// <summary>仅包含跨局保留的稳定武器标识。</summary>
    internal sealed class DefenseWeaponCodexSaveData
    {
        public int Version { get; set; } = 1;
        public HashSet<string> Discovered { get; set; } = new(StringComparer.Ordinal);
        public HashSet<string> Researched { get; set; } = new(StringComparer.Ordinal);
    }
}
