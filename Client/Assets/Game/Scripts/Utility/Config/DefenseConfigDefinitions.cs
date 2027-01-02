using System.Collections.Generic;

namespace Game
{
    /// <summary>创造面板中的模型选项与摆放默认值。</summary>
    public readonly struct MapCreateItemDefinition
    {
        public MapCreateItemDefinition(string id, string prefabGuid, string prefabAddress, string thumbnailAddress,
            string displayKey, bool blocksMovement, bool isDestructible, int initialDurability)
        {
            Id = id;
            PrefabGuid = prefabGuid;
            PrefabAddress = prefabAddress;
            ThumbnailAddress = thumbnailAddress;
            DisplayKey = displayKey;
            BlocksMovement = blocksMovement;
            IsDestructible = isDestructible;
            InitialDurability = initialDurability;
        }

        /// <summary>创造目录的稳定标识。</summary>
        public string Id { get; }
        /// <summary>地图布局引用的正式预制体 GUID。</summary>
        public string PrefabGuid { get; }
        public string PrefabAddress { get; }
        public string ThumbnailAddress { get; }
        public string DisplayKey { get; }
        public bool BlocksMovement { get; }
        public bool IsDestructible { get; }
        /// <summary>启用可摧毁时的默认初始耐久。</summary>
        public int InitialDurability { get; }
    }

    /// <summary>由配置表登记的据点地图入口。</summary>
    public sealed class DefenseMapOption
    {
        public string MapId { get; internal set; }
        public string NameKey { get; internal set; }
        public string DescriptionKey { get; internal set; }
        public string PreviewAddress { get; internal set; }
        /// <summary>开局遮罩显示前读取的地图背景地址。</summary>
        public string LoadingBackgroundAddress { get; internal set; }
        public string GameplayDataAddress { get; internal set; }
    }

    /// <summary>据点防守配置目录，隔离 Luban 生成类型与运行时规则。</summary>
    public sealed class DefenseConfigCatalogDefinition
    {
        /// <summary>玩家选中的地图和该地图的玩法层。</summary>
        internal DefenseMapOption Map { get; set; }
        internal DefenseMapGameplayData Gameplay { get; set; }
        public DefenseRuleDefinition Rule { get; internal set; }
        /// <summary>主据点单次治疗消耗的建材与恢复的最大生命百分比。</summary>
        internal int BaseTreatmentCost { get; set; }
        internal int BaseTreatmentHealPercent { get; set; }
        /// <summary>匹配当前据点规则的局内任务配置。</summary>
        internal IReadOnlyList<RunMissionDefinition> Missions { get; set; } = System.Array.Empty<RunMissionDefinition>();
        /// <summary>当前据点地图的玩家投放矩形。</summary>
        public UnityEngine.Rect DeploymentZone { get; internal set; }
        public IReadOnlyList<DefenseWaveDefinition> Waves { get; internal set; }
        public IReadOnlyList<DefenseSupplyDefinition> Supplies { get; internal set; }
        public IReadOnlyList<DefenseSupplySourceDefinition> SupplySources { get; internal set; }
        /// <summary>本规则可用的地面武器，按当前地图筛选。</summary>
        internal IReadOnlyList<DefenseGroundWeaponDefinition> GroundWeapons { get; set; } = System.Array.Empty<DefenseGroundWeaponDefinition>();
        /// <summary>本局背包可存放的备用武器数量。</summary>
        internal int BackpackCapacity { get; set; }
        public IReadOnlyList<DefenseBuildPointDefinition> BuildPoints { get; internal set; }
        public IReadOnlyList<DefenseFacilityDefinition> Facilities { get; internal set; }
        public IReadOnlyList<DefenseFacilityLevelDefinition> FacilityLevels { get; internal set; }
        public IReadOnlyList<DefenseResearchDefinition> Researches { get; internal set; }
        public IReadOnlyList<DefenseRecipeDefinition> Recipes { get; internal set; }
    }

    /// <summary>据点地图内武器的表现、固定位置与敌人掉落规则。</summary>
    internal sealed class DefenseGroundWeaponDefinition
    {
        internal string MapId;
        internal string WeaponId;
        internal string PickupPrefabAddress;
        internal string DisplayKey;
        internal bool SpawnOnMap;
        internal UnityEngine.Vector2 Position;
        internal string EnemyId;
        internal float DropChance;
        /// <summary>两项都为零表示当前武器没有工坊配方。</summary>
        internal int WorkshopResearchSeconds;
        internal int WorkshopCraftMaterials;
    }

    public readonly struct DefenseRuleDefinition
    {
        public DefenseRuleDefinition(string id, string mapId, int totalWaves, int baseMaxHealth, int initialSupply,
            int baseBuildCost, int baseBuildSeconds, string baseDisplayKey = "", string baseDescriptionKey = "",
            bool endlessWaves = false, int endlessEnemyCountIncrement = 0, int endlessEnemyCountCap = 0,
            int rifleReserveCapacity = 0)
        {
            Id = id;
            MapId = mapId;
            TotalWaves = totalWaves;
            BaseMaxHealth = baseMaxHealth;
            InitialSupply = initialSupply;
            BaseBuildCost = baseBuildCost;
            BaseBuildSeconds = baseBuildSeconds;
            BaseDisplayKey = baseDisplayKey;
            BaseDescriptionKey = baseDescriptionKey;
            EndlessWaves = endlessWaves;
            EndlessEnemyCountIncrement = endlessEnemyCountIncrement;
            EndlessEnemyCountCap = endlessEnemyCountCap;
            RifleReserveCapacity = rifleReserveCapacity;
        }
        public string Id { get; }
        public string MapId { get; }
        /// <summary>配置表中的波数，也是有限模式的最后一波。</summary>
        public int TotalWaves { get; }
        /// <summary>配置波次结束后是否继续进攻。</summary>
        public bool EndlessWaves { get; }
        /// <summary>超过末个配置波次后每波增加的敌人数。</summary>
        public int EndlessEnemyCountIncrement { get; }
        /// <summary>无限阶段单波敌人数上限。</summary>
        public int EndlessEnemyCountCap { get; }
        public int BaseMaxHealth { get; }
        /// <summary>重建主据点扣除的建材数量，也是初始据点的返料基数。</summary>
        public int BaseBuildCost { get; }
        /// <summary>主据点重建工期，单位为秒。</summary>
        public int BaseBuildSeconds { get; }
        /// <summary>主据点名称的本地化键。</summary>
        public string BaseDisplayKey { get; }
        /// <summary>主据点图鉴用途的本地化键。</summary>
        public string BaseDescriptionKey { get; }
        public int InitialSupply { get; }
        /// <summary>本局步枪备用弹药上限，开局和主据点补给时补足。</summary>
        public int RifleReserveCapacity { get; }
    }

    public readonly struct DefenseWaveDefinition
    {
        public DefenseWaveDefinition(string id, string ruleId, int waveIndex, float preparationSeconds, float durationSeconds,
            int enemyCount, float spawnIntervalSeconds, string enemyWeights, int secondarySpawnPercent = 0)
        {
            Id = id;
            RuleId = ruleId;
            WaveIndex = waveIndex;
            PreparationSeconds = preparationSeconds;
            DurationSeconds = durationSeconds;
            EnemyCount = enemyCount;
            SpawnIntervalSeconds = spawnIntervalSeconds;
            EnemyWeights = enemyWeights;
            SecondarySpawnPercent = secondarySpawnPercent;
        }
        public string Id { get; }
        public string RuleId { get; }
        public int WaveIndex { get; }
        public float PreparationSeconds { get; }
        public float DurationSeconds { get; }
        public int EnemyCount { get; }
        public float SpawnIntervalSeconds { get; }
        public string EnemyWeights { get; }
        /// <summary>副攻分配比例，零表示使用无方向偏好的刷怪方式。</summary>
        public int SecondarySpawnPercent { get; }
    }

    public readonly struct DefenseSupplyDefinition
    {
        public DefenseSupplyDefinition(string id, string displayKey, string pickupPrefabAddress, int stackLimit)
        { Id = id; DisplayKey = displayKey; PickupPrefabAddress = pickupPrefabAddress; StackLimit = stackLimit; }
        public string Id { get; }
        public string DisplayKey { get; }
        public string PickupPrefabAddress { get; }
        public int StackLimit { get; }
    }

    public readonly struct DefenseSupplySourceDefinition
    {
        public DefenseSupplySourceDefinition(string id, string ruleId, string sourceType, string sourceId, int minCount, int maxCount, float chance, float positionX, float positionY)
        { Id = id; RuleId = ruleId; SourceType = sourceType; SourceId = sourceId; MinCount = minCount; MaxCount = maxCount; Chance = chance; PositionX = positionX; PositionY = positionY; }
        public string Id { get; }
        public string RuleId { get; }
        public string SourceType { get; }
        public string SourceId { get; }
        public int MinCount { get; }
        public int MaxCount { get; }
        public float Chance { get; }
        public float PositionX { get; }
        public float PositionY { get; }
    }

    public readonly struct DefenseBuildPointDefinition
    {
        public DefenseBuildPointDefinition(string id, string mapId, string position, string allowedFacilityIds)
        { Id = id; MapId = mapId; Position = position; AllowedFacilityIds = allowedFacilityIds; }
        public string Id { get; }
        public string MapId { get; }
        public string Position { get; }
        public string AllowedFacilityIds { get; }
    }

    public readonly struct DefenseFacilityDefinition
    {
        public DefenseFacilityDefinition(string id, string displayKey, string prefabAddress, string category,
            int maxLevel, string buildCost, bool canBuildDuringWave, int buildSeconds,
            int treatmentCost, int treatmentHealPercent, string descriptionKey = "")
        {
            Id = id;
            DisplayKey = displayKey;
            PrefabAddress = prefabAddress;
            Category = category;
            MaxLevel = maxLevel;
            BuildCost = buildCost;
            CanBuildDuringWave = canBuildDuringWave;
            BuildSeconds = buildSeconds;
            TreatmentCost = treatmentCost;
            TreatmentHealPercent = treatmentHealPercent;
            DescriptionKey = descriptionKey;
        }
        public string Id { get; }
        public string DisplayKey { get; }
        public string PrefabAddress { get; }
        public string Category { get; }
        public int MaxLevel { get; }
        public string BuildCost { get; }
        public bool CanBuildDuringWave { get; }
        /// <summary>建造所需对局秒数。</summary>
        public int BuildSeconds { get; }
        /// <summary>一次治疗消耗的建材数量。</summary>
        public int TreatmentCost { get; }
        /// <summary>一次治疗恢复的最大生命百分比，零表示设施不提供治疗。</summary>
        public int TreatmentHealPercent { get; }
        /// <summary>设施图鉴用途的本地化键。</summary>
        public string DescriptionKey { get; }
    }

    public readonly struct DefenseFacilityLevelDefinition
    {
        public DefenseFacilityLevelDefinition(string id, string facilityId, int level, string researchId, string upgradeCost, int maxHealth, int damage, float attackRange, float attackIntervalSeconds, int upgradeSeconds)
        { Id = id; FacilityId = facilityId; Level = level; ResearchId = researchId; UpgradeCost = upgradeCost; MaxHealth = maxHealth; Damage = damage; AttackRange = attackRange; AttackIntervalSeconds = attackIntervalSeconds; UpgradeSeconds = upgradeSeconds; }
        public string Id { get; }
        public string FacilityId { get; }
        public int Level { get; }
        /// <summary>升级到此等级所需的本局研究，允许留空。</summary>
        public string ResearchId { get; }
        public string UpgradeCost { get; }
        public int MaxHealth { get; }
        public int Damage { get; }
        public float AttackRange { get; }
        public float AttackIntervalSeconds { get; }
        /// <summary>从上一等级升到此等级所需对局秒数。</summary>
        public int UpgradeSeconds { get; }
    }

    public readonly struct DefenseResearchDefinition
    {
        public DefenseResearchDefinition(string id, string displayKey, string cost, int researchSeconds)
        { Id = id; DisplayKey = displayKey; Cost = cost; ResearchSeconds = researchSeconds; }
        public string Id { get; }
        public string DisplayKey { get; }
        public string Cost { get; }
        /// <summary>从开始到解锁技术所需对局秒数。</summary>
        public int ResearchSeconds { get; }
    }

    public readonly struct DefenseRecipeDefinition
    {
        public DefenseRecipeDefinition(string id, string displayKey, string cost, string resultType, int resultCount)
        { Id = id; DisplayKey = displayKey; Cost = cost; ResultType = resultType; ResultCount = resultCount; }
        public string Id { get; }
        public string DisplayKey { get; }
        public string Cost { get; }
        public string ResultType { get; }
        public int ResultCount { get; }
    }
}
