using System;
using System.Collections.Generic;
using System.Linq;
#if DOTNET
using RoomConfig = ET.ArcadeTreasureRoomConfig;
#else
using RoomConfig = global::ArcadeTreasureRoomConfig;
#endif

namespace FirepowerLoop.Arcade
{
    /// <summary>宝箱房间中可领取的奖励类别。</summary>
    public enum ArcadeTreasureRewardKind
    {
        /// <summary>增加分数的金条。</summary>
        GoldBar = 1,
        /// <summary>推进奖励进度的宝石。</summary>
        Gem = 2,
        /// <summary>对房间内敌人造成伤害的炸弹。</summary>
        Bomb = 3,
        /// <summary>提供一次冲刺效果。</summary>
        Dash = 4,
        /// <summary>生成一把临时武器。</summary>
        Weapon = 5
    }

    /// <summary>宝箱中一件奖励的配置，包括种类、房间内位置和奖励数值。</summary>
    public readonly struct ArcadeTreasureRewardParameters
    {
        public ArcadeTreasureRewardParameters(int id, ArcadeTreasureRewardKind kind, float x, float y,
            int points, int progress, int amount, string dropId = null)
        { Id = id; Kind = kind; X = x; Y = y; Points = points; Progress = progress; Amount = amount; DropId = dropId; }
        public int Id { get; }
        public ArcadeTreasureRewardKind Kind { get; }
        public float X { get; }
        public float Y { get; }
        public int Points { get; }
        public int Progress { get; }
        public int Amount { get; }
        /// <summary>武器奖励使用的临时武器掉落编号；其他奖励为空。</summary>
        public string DropId { get; }
    }

    /// <summary>宝箱房间的配置，记录入口、场地、计时、奖励和积分规则。</summary>
#if DOTNET
    [ET.EnableClass]
#endif
    public sealed class ArcadeTreasureRoomParameters
    {
        private ArcadeTreasureRoomParameters(RoomConfig row)
        {
            Id = row.Id; ArenaConfigNumber = row.ArenaConfigNumber; WaveNumber = row.WaveNumber; Enabled = row.Enabled;
            Duration = row.Duration; EntryX = row.EntryX; EntryY = row.EntryY; EntryRadius = row.EntryRadius;
            ReturnX = row.ReturnX; ReturnY = row.ReturnY; HalfWidth = row.HalfWidth; HalfHeight = row.HalfHeight;
            SpawnX = row.SpawnX; SpawnY = row.SpawnY; ExitX = row.ExitX; ExitY = row.ExitY;
            ExitRadius = row.ExitRadius; PickupRadius = row.PickupRadius;
            ProgressPerLevel = row.ProgressPerLevel; MaxMultiplier = row.MaxMultiplier;
            LifeThreshold = row.LifeThreshold; MaxLives = row.MaxLives;
            Rewards = Array.AsReadOnly(row.Rewards.Select(r => new ArcadeTreasureRewardParameters(r.Id,
                (ArcadeTreasureRewardKind)(int)r.Kind, r.X, r.Y, r.Points, r.Progress, r.Amount, r.DropId == "-" ? null : r.DropId)).ToArray());
        }
        /// <summary>房间是否包含武器奖励；包含时按军械库处理。</summary>
        public bool IsArmory => Rewards.Any(r => r.Kind == ArcadeTreasureRewardKind.Weapon);
        /// <summary>是否开放该房间及其入口；积分和加命规则仍可供普通财宝使用。</summary>
        public bool Enabled { get; }
        public string Id { get; }
        public int ArenaConfigNumber { get; }
        public int WaveNumber { get; }
        public float Duration { get; }
        public float EntryX { get; }
        public float EntryY { get; }
        public float EntryRadius { get; }
        public float ReturnX { get; }
        public float ReturnY { get; }
        public float HalfWidth { get; }
        public float HalfHeight { get; }
        public float SpawnX { get; }
        public float SpawnY { get; }
        public float ExitX { get; }
        public float ExitY { get; }
        public float ExitRadius { get; }
        public float PickupRadius { get; }
        public int ProgressPerLevel { get; }
        public int MaxMultiplier { get; }
        public long LifeThreshold { get; }
        public int MaxLives { get; }
        public IReadOnlyList<ArcadeTreasureRewardParameters> Rewards { get; }

        /// <summary>检查入口、返回点、出生点和出口是否都在各自场地范围内。</summary>
        public bool FitsArena(float halfWidth, float halfHeight, float playerRadius)
        {
            if (float.IsNaN(halfWidth) || float.IsInfinity(halfWidth) || float.IsNaN(halfHeight) || float.IsInfinity(halfHeight) ||
                float.IsNaN(playerRadius) || float.IsInfinity(playerRadius) || halfWidth <= 0 || halfHeight <= 0 || playerRadius <= 0) return false;
            return Math.Abs(EntryX) + EntryRadius <= halfWidth && Math.Abs(EntryY) + EntryRadius <= halfHeight &&
                Math.Abs(ReturnX) + playerRadius <= halfWidth && Math.Abs(ReturnY) + playerRadius <= halfHeight &&
                Math.Abs(SpawnX) + playerRadius <= HalfWidth && Math.Abs(SpawnY) + playerRadius <= HalfHeight &&
                Math.Abs(ExitX) + Math.Max(ExitRadius, playerRadius) <= HalfWidth && Math.Abs(ExitY) + Math.Max(ExitRadius, playerRadius) <= HalfHeight;
        }

        /// <summary>从配置表创建房间参数；配置缺失或数值、位置、奖励无效时抛出异常。</summary>
        public static ArcadeTreasureRoomParameters FromConfig(RoomConfig row)
        {
            if (row == null) throw new ArgumentNullException(nameof(row));
            var p = new ArcadeTreasureRoomParameters(row);
            var numbers = new[] { p.Duration, p.EntryX, p.EntryY, p.EntryRadius, p.ReturnX, p.ReturnY,
                p.HalfWidth, p.HalfHeight, p.SpawnX, p.SpawnY, p.ExitX, p.ExitY, p.ExitRadius, p.PickupRadius };
            if (numbers.Any(v => float.IsNaN(v) || float.IsInfinity(v)) || string.IsNullOrWhiteSpace(p.Id) ||
                p.ArenaConfigNumber <= 0 || p.WaveNumber <= 0 || p.Duration <= 0 || p.EntryRadius <= 0 ||
                p.HalfWidth <= 0 || p.HalfHeight <= 0 || p.ExitRadius <= 0 || p.PickupRadius <= 0 ||
                p.ProgressPerLevel <= 0 || p.MaxMultiplier < 1 || p.LifeThreshold <= 0 || p.MaxLives < 1 ||
                p.Rewards.Count == 0 || p.Rewards.Select(r => r.Id).Distinct().Count() != p.Rewards.Count ||
                Math.Abs(p.SpawnX) > p.HalfWidth || Math.Abs(p.SpawnY) > p.HalfHeight ||
                Math.Abs(p.ExitX) > p.HalfWidth || Math.Abs(p.ExitY) > p.HalfHeight ||
                p.Rewards.Any(r => r.Id <= 0 || !Enum.IsDefined(typeof(ArcadeTreasureRewardKind), r.Kind) ||
                    float.IsNaN(r.X) || float.IsInfinity(r.X) || float.IsNaN(r.Y) || float.IsInfinity(r.Y) ||
                    Math.Abs(r.X) + p.PickupRadius > p.HalfWidth || Math.Abs(r.Y) + p.PickupRadius > p.HalfHeight ||
                    r.Points < 0 || r.Progress < 0 || r.Amount <= 0 ||
                    (r.Kind == ArcadeTreasureRewardKind.Weapon && (string.IsNullOrWhiteSpace(r.DropId) || r.Points != 0 || r.Progress != 0 || r.Amount != 1)) ||
                    (r.Kind != ArcadeTreasureRewardKind.Weapon && !string.IsNullOrEmpty(r.DropId))))
                throw new ArgumentException("宝藏房参数、位置或共享奖励无效：" + p.Id);
            return p;
        }
    }

    /// <summary>记录一场宝箱房间的玩家、剩余时间和可领取奖励。</summary>
#if DOTNET
    [ET.EnableClass]
#endif
    public sealed class ArcadeTreasureRoomState
    {
        private readonly HashSet<long> members = new HashSet<long>();
        private readonly Dictionary<int, ArcadeTreasureRewardParameters> remaining;
        private bool applying;
        public ArcadeTreasureRoomState(string instanceId, ArcadeTreasureRoomParameters parameters)
        {
            if (string.IsNullOrWhiteSpace(instanceId)) throw new ArgumentException("区域身份为空");
            InstanceId = instanceId; Parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
            remaining = parameters.Rewards.ToDictionary(r => r.Id);
            RemainingSeconds = parameters.Duration;
        }
        public string InstanceId { get; }
        public ArcadeTreasureRoomParameters Parameters { get; }
        public bool Started { get; private set; }
        public bool Expired { get; private set; }
        /// <summary>房间剩余开放时间，单位为秒；玩家离开后计时仍会继续。</summary>
        public double RemainingSeconds { get; private set; }
        /// <summary>地面奖励的剩余时间，单位为秒；归零后清除奖励，房间出口仍保持开放。</summary>
        public double RewardRemainingSeconds { get; private set; } = 30;
        public long[] Members => members.OrderBy(id => id).ToArray();
        public ArcadeTreasureRewardParameters[] RemainingRewards => remaining.Values.OrderBy(r => r.Id).ToArray();
        public bool Contains(long playerId) => members.Contains(playerId);
        private bool Valid(string instanceId, long playerId) =>
            !applying && !Expired && InstanceId == instanceId && playerId > 0;

        public bool TryEnter(string instanceId, long playerId, bool discovered, bool cleared, out string error)
        {
            if (!Valid(instanceId, playerId) || !discovered || !cleared)
            { error = "宝藏入口身份、解锁或时限无效"; return false; }
            members.Add(playerId); Started = true; error = null; return true;
        }
        public bool TryLeave(string instanceId, long playerId, out string error)
        {
            if (!Valid(instanceId, playerId) || !members.Remove(playerId))
            { error = "玩家不在当前宝藏房内"; return false; }
            error = null; return true;
        }

        /// <summary>推进房间计时；房间到期时返回房内玩家编号，并将房间标记为关闭。</summary>
        public long[] Advance(float seconds)
        {
            if (applying || seconds < 0 || float.IsNaN(seconds) || float.IsInfinity(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (!Started || Expired) return Array.Empty<long>();
            RewardRemainingSeconds = Math.Max(0, RewardRemainingSeconds - seconds);
            if (RewardRemainingSeconds <= 0) remaining.Clear();
            RemainingSeconds = Math.Max(0, RemainingSeconds - seconds);
            if (RemainingSeconds > 0) return Array.Empty<long>();
            Expired = true;
            var result = Members; members.Clear(); return result;
        }

        /// <summary>尝试领取奖励；应用奖励成功后才从房间中移除，失败时保留原奖励。</summary>
        public bool TryCollect(string instanceId, long playerId, int rewardId,
            Func<ArcadeTreasureRewardParameters, bool> apply, out string error)
        {
            if (!Valid(instanceId, playerId) || !members.Contains(playerId) ||
                !remaining.TryGetValue(rewardId, out var reward) || apply == null)
            { error = "宝藏领取身份或物品已失效"; return false; }
            applying = true;
            try
            {
                if (!apply(reward)) { error = "宝藏奖励未能应用"; return false; }
                remaining.Remove(rewardId); error = null; return true;
            }
            finally { applying = false; }
        }
    }

    /// <summary>记录一名玩家在宝箱玩法中的累计分、倍率、进度和剩余命数。</summary>
    public readonly struct ArcadeTreasureScoreState
    {
        public ArcadeTreasureScoreState(long score, int multiplier, int progress, int lives, long lifeTier = -1)
        { Score = score; Multiplier = multiplier; Progress = progress; Lives = lives; LifeTier = lifeTier; }
        /// <summary>已处理过的最高加命分数档位；-1 表示尚未记录过档位。</summary>
        public long LifeTier { get; }
        public long Score { get; }
        public int Multiplier { get; }
        public int Progress { get; }
        public int Lives { get; }
        public ArcadeTreasureScoreState ResetAfterDeath() => new ArcadeTreasureScoreState(Score, 1, 0, Lives, LifeTier);
    }

    /// <summary>双端共用的纯积分候选计算，不修改账本、玩家记录、现金或存档。</summary>
    public static class ArcadeTreasureScoreRules
    {
        /// <summary>计算普通击杀得分及跨过分数档位后增加的命数。</summary>
        public static bool TryAwardKill(ArcadeTreasureScoreState current, ArcadeTreasureRoomParameters rules,
            out ArcadeTreasureScoreState next)
        {
            next = current;
            if (rules == null || current.Score < 0 || current.Multiplier < 1 || current.Multiplier > rules.MaxMultiplier ||
                current.Progress < 0 || current.Progress >= rules.ProgressPerLevel || current.Lives < 0) return false;
            try
            {
                long score = checked(current.Score + 100L * current.Multiplier);
                long lifeTier = Math.Max(current.LifeTier, current.Score / rules.LifeThreshold);
                long tiers = Math.Max(0, score / rules.LifeThreshold - lifeTier);
                int lives = current.Lives >= rules.MaxLives ? current.Lives :
                    current.Lives + (int)Math.Min(tiers, rules.MaxLives - current.Lives);
                next = new ArcadeTreasureScoreState(score, current.Multiplier, current.Progress, lives,
                    Math.Max(lifeTier, score / rules.LifeThreshold)); return true;
            }
            catch (OverflowException) { return false; }
        }

        /// <summary>计算领取奖励后的得分、倍率进度和命数；数值溢出或当前状态无效时返回失败。</summary>
        public static bool TryAward(ArcadeTreasureScoreState current, ArcadeTreasureRewardParameters reward,
            ArcadeTreasureRoomParameters rules, out ArcadeTreasureScoreState next)
        {
            next = current;
            if (rules == null || current.Score < 0 || current.Multiplier < 1 ||
                current.Multiplier > rules.MaxMultiplier || current.Progress < 0 ||
                current.Progress >= rules.ProgressPerLevel || current.Lives < 0 || reward.Points < 0 || reward.Progress < 0)
                return false;
            try
            {
                long score = checked(current.Score + checked((long)reward.Points * current.Multiplier));
                long lifeTier = Math.Max(current.LifeTier, current.Score / rules.LifeThreshold);
                long tiers = Math.Max(0, score / rules.LifeThreshold - lifeTier);
                int lives = current.Lives >= rules.MaxLives ? current.Lives :
                    current.Lives + (int)Math.Min(tiers, rules.MaxLives - current.Lives);
                long progress = (long)current.Progress + reward.Progress;
                int multiplier = (int)Math.Min(rules.MaxMultiplier, current.Multiplier + progress / rules.ProgressPerLevel);
                next = new ArcadeTreasureScoreState(score, multiplier,
                    multiplier == rules.MaxMultiplier ? 0 : (int)(progress % rules.ProgressPerLevel), lives,
                    Math.Max(lifeTier, score / rules.LifeThreshold));
                return true;
            }
            catch (OverflowException) { return false; }
        }
    }
}
