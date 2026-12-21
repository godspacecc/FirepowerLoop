using System;
#if DOTNET
using ArenaConfig = ET.ArcadeArenaConfig;
#else
using ArenaConfig = global::ArcadeArenaConfig;
#endif

namespace FirepowerLoop.Arcade
{
    /// <summary>保存海岸地图的开局参数；客户端和服务端共用，不保存玩家、伤害计时或 Unity 对象。</summary>
    public readonly struct ArcadeOpeningParameters
    {
        private ArcadeOpeningParameters(ArenaConfig row)
        {
            WaterMinY = row.WaterMinY; WaterSpeedRatio = row.WaterSpeedRatio;
            CampfireX = row.CampfireX; CampfireY = row.CampfireY; CampfireRadius = row.CampfireRadius;
            CampfireDamage = row.CampfireDamage; CampfireIntervalSeconds = row.CampfireIntervalSeconds;
            RoundRestSeconds = row.RoundRestSeconds; ExitRestSeconds = row.ExitRestSeconds;
            EnemySeaApproachDistance = row.EnemySeaApproachDistance;
        }
        public bool Enabled => WaterSpeedRatio > 0;
        /// <summary>休整可独立于水岸启用；单位秒，零表示沿用旧短切轮。</summary>
        public bool HasRest => RoundRestSeconds > 0 && ExitRestSeconds > 0;
        /// <summary>旧海岛浅水阈值，供历史配置反序列化。</summary>
        public float WaterMinY { get; }
        public float WaterSpeedRatio { get; }
        public float CampfireX { get; }
        public float CampfireY { get; }
        public float CampfireRadius { get; }
        public int CampfireDamage { get; }
        public float CampfireIntervalSeconds { get; }
        public float RoundRestSeconds { get; }
        public float ExitRestSeconds { get; }
        /// <summary>敌人出生点从原浅水入口向深海延伸的米数；不扩大玩家活动范围。</summary>
        public float EnemySeaApproachDistance { get; }

        public static ArcadeOpeningParameters FromConfig(ArenaConfig row)
        {
            if (row == null) throw new ArgumentNullException(nameof(row));
            var p = new ArcadeOpeningParameters(row);
            var values = new[] { p.WaterMinY, p.WaterSpeedRatio, p.CampfireX, p.CampfireY,
                p.CampfireRadius, p.CampfireIntervalSeconds, p.RoundRestSeconds, p.ExitRestSeconds, p.EnemySeaApproachDistance };
            foreach (var v in values)
                if (float.IsNaN(v) || float.IsInfinity(v)) throw new ArgumentException("岛岸参数非有限值");
            if (p.Enabled && (row.ArenaNumber != 1 || p.WaterSpeedRatio > 1 || p.CampfireRadius <= 0 ||
                p.CampfireDamage <= 0 || p.CampfireIntervalSeconds <= 0 || p.RoundRestSeconds <= 0 || p.ExitRestSeconds <= 0))
                throw new ArgumentException("岛岸水火或休整参数无效");
            if (p.WaterSpeedRatio < 0) throw new ArgumentException("水域减速比例无效");
            if (p.EnemySeaApproachDistance < 0 || (!p.Enabled && p.EnemySeaApproachDistance != 0))
                throw new ArgumentException("深海来敌距离只能为海岛配置非负值");
            if (p.RoundRestSeconds < 0 || p.ExitRestSeconds < 0 ||
                (p.RoundRestSeconds > 0) != (p.ExitRestSeconds > 0))
                throw new ArgumentException("休整时限必须成对配置");
            return p;
        }

        public bool TouchesCampfire(float x, float y, float playerRadius)
        {
            var dx = x - CampfireX; var dy = y - CampfireY;
            var radius = CampfireRadius + playerRadius;
            return Enabled && dx * dx + dy * dy <= radius * radius;
        }
    }

    /// <summary>计算普通关卡的敌人总量和应急物资；不决定敌人种类、同屏上限、Boss 或存档。</summary>
    public static class ArcadeOpeningRules
    {
        /// <summary>判断场地事件是否进行中；画面和伤害共用此结果，清场、离场或等待复活时关闭。</summary>
        public static bool CampfireActive(ArcadeOpeningParameters p, int waveIndex, bool specialBattle,
            bool cleared, bool awaitingExit, bool inRoom, bool respawnWaiting) =>
            p.Enabled && waveIndex == 3 && !specialBattle && !cleared && !awaitingExit && !inRoom && !respawnWaiting;

        /// <summary>休闲模式前三关只结算玩家实际拾取的奖励；旧地图和新增地图遵循相同规则。</summary>
        public static bool UsesEarlyRounds(bool casual, int mapNumber) => casual && (mapNumber >= 1 && mapNumber <= 3 || mapNumber==21 || mapNumber==22);

        /// <summary>按配置权重分配敌人总数，并确保各类数量相加等于总数；不决定敌人种类。</summary>
        public static int AllocateMember(int total, int previousWeight, int weight, int totalWeight)
        {
            if (total < 0 || previousWeight < 0 || weight <= 0 || totalWeight <= 0 ||
                (long)previousWeight + weight > totalWeight) throw new ArgumentOutOfRangeException();
            return (int)(((long)previousWeight + weight) * total / totalWeight -
                (long)previousWeight * total / totalWeight);
        }

        /// <summary>先计算单人敌人总数并限制在 400 只以内，再按参战人数倍增。</summary>
        public static int OrdinaryRoundTotal(int roundNumber, int playerCount)
        {
            if (roundNumber <= 0 || playerCount < 1 || playerCount > 4) throw new ArgumentOutOfRangeException();
            return (int)Math.Min(100L + 10L * roundNumber, 400L) * playerCount;
        }
        /// <summary>只有没有应急物资时才补充一份；普通关卡开始时调用一次。</summary>
        public static int ReplenishEmpty(int held) => held == 0 ? 1 : held;
    }
}
