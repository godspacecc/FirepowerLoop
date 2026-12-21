using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace Game
{
    /// <summary>保存一场已经结束的幸存者对局结果，不能用于恢复进行中的对局。</summary>
    public sealed class SurvivorResultData
    {
        /// <summary>本场对局的唯一编号；重复提交时必须使用同一编号。</summary>
        [JsonProperty(Required = Required.Always)] public long RunId;
        /// <summary>最终分数。</summary>
        [JsonProperty(Required = Required.Always)] public long Score;
        /// <summary>本场拾取的金币数；不计入分数。</summary>
        public long Gold;
        /// <summary>本场实际进行的秒数，不包括暂停时间。</summary>
        [JsonProperty(Required = Required.Always)] public double SurvivalSeconds;
        /// <summary>本局击杀数。</summary>
        [JsonProperty(Required = Required.Always)] public int Kills;
        /// <summary>结算等级。</summary>
        [JsonProperty(Required = Required.Always)] public int Level;
        /// <summary>结束原因：阵亡或主动退出。</summary>
        [JsonProperty(Required = Required.Always)] public string Outcome;
    }

    /// <summary>保存幸存者对局结果，并防止重复提交覆盖后续对局结果。</summary>
    public sealed class SurvivorResultFileStore
    {
        /// <summary>让同一文件的读取和写入依次完成，避免同时修改。</summary>
        private static readonly object Gate = new object();
        /// <summary>当前玩家的独立结果文件。</summary>
        private readonly string path;
        /// <summary>包含文件格式版本和已保存的对局结果；最后一条是最新结果。</summary>
        private sealed class Document
        {
            /// <summary>当前文件格式版本。</summary>
            [JsonProperty(Required = Required.Always)] public int Version = 1;
            /// <summary>已成功提交的结果，顺序等于首次提交顺序。</summary>
            [JsonProperty(Required = Required.Always)] public List<SurvivorResultData> Results = new List<SurvivorResultData>();
        }

        /// <summary>默认使用应用数据目录，也可指定其他存储目录。</summary>
        public SurvivorResultFileStore(long playerId, string root = null)
        {
            if (playerId <= 0) throw new ArgumentOutOfRangeException(nameof(playerId));
            path = Path.Combine(root ?? Application.persistentDataPath, "Saves", "survivor-result-" + playerId + ".json");
        }

        /// <summary>读取最新一场对局结果；文件不存在时返回空，文件损坏时返回错误。</summary>
        public bool TryRead(out SurvivorResultData result, out string error)
        {
            lock (Gate)
            {
                result = null; error = null;
                try
                {
                    var document = ReadDocument();
                    if (document.Results.Count > 0) result = document.Results[document.Results.Count - 1];
                    return true;
                }
                catch (Exception exception) { error = exception.Message; return false; }
            }
        }

        /// <summary>保存对局结果；重复提交相同内容可重试，冲突或写入失败会保留旧文件。</summary>
        public bool TrySave(SurvivorResultData result, out string error)
        {
            lock (Gate)
            {
                error = null;
                string temporary = null;
                try
                {
                    if (!IsValid(result)) throw new InvalidDataException("幸存者结果内容无效");
                    // 复制本次结果，避免调用方随后修改数据影响写入。
                    var snapshot = JsonConvert.DeserializeObject<SurvivorResultData>(JsonConvert.SerializeObject(result));
                    if (!IsValid(snapshot)) throw new InvalidDataException("幸存者结果内容无效");
                    var document = ReadDocument();
                    var previous = document.Results.FirstOrDefault(item => item.RunId == snapshot.RunId);
                    if (previous != null)
                    {
                        if (previous.Score != snapshot.Score || previous.Gold != snapshot.Gold || previous.SurvivalSeconds != snapshot.SurvivalSeconds ||
                            previous.Kills != snapshot.Kills || previous.Level != snapshot.Level || previous.Outcome != snapshot.Outcome)
                            throw new InvalidDataException("相同幸存者局的结果发生冲突");
                        return true;
                    }
                    document.Results.Add(snapshot);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    var bytes = System.Text.Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(document));
                    using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        stream.Write(bytes, 0, bytes.Length);
                        stream.Flush(true);
                    }
                    if (File.Exists(path)) File.Replace(temporary, path, null);
                    else File.Move(temporary, path);
                    return true;
                }
                catch (Exception exception) { error = exception.Message; return false; }
                finally
                {
                    // 删除临时文件失败时，保留原来的提交结果和错误信息。
                    try { if (temporary != null && File.Exists(temporary)) File.Delete(temporary); } catch { }
                }
            }
        }

        /// <summary>读取并检查文件版本、必填内容和对局编号是否重复。</summary>
        private Document ReadDocument()
        {
            if (!File.Exists(path)) return new Document();
            var document = JsonConvert.DeserializeObject<Document>(File.ReadAllText(path));
            if (document == null || document.Version != 1 || document.Results == null || document.Results.Count == 0 ||
                document.Results.Any(item => !IsValid(item)) ||
                document.Results.Select(item => item.RunId).Distinct().Count() != document.Results.Count)
                throw new InvalidDataException("幸存者结果文件无效");
            return document;
        }

        /// <summary>拒绝负数、无效时间、未结束状态和未知结束原因。</summary>
        private static bool IsValid(SurvivorResultData result) => result != null && result.RunId > 0 &&
            result.Score >= 0 && result.Gold >= 0 && result.Kills >= 0 && result.Level >= 1 && result.SurvivalSeconds >= 0 &&
            !double.IsNaN(result.SurvivalSeconds) && !double.IsInfinity(result.SurvivalSeconds) &&
            (result.Outcome == "failed" || result.Outcome == "abandoned" || result.Outcome == "completed");
    }
}
