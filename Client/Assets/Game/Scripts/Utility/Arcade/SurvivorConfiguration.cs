using System;
using System.Collections.Generic;
using System.Linq;
namespace FirepowerLoop.Arcade
{
    /// <summary>幸存者局只读配置，和闯关目录独立校验，读取失败拒绝开局。</summary>
    public sealed class SurvivorConfiguration
    {
        /// <summary>来自幸存者权威规则表的 Id。</summary>
        public string Id { get; private set; }
        /// <summary>本局跨升级共用的强化刷新预算，来自权威规则表。</summary>
        public int UpgradeRefreshes { get; private set; }
        /// <summary>幸存者金币最终封顶概率的独立倍率，不影响经验和闯关。</summary>
        public float GoldDropMultiplier { get; private set; }

        /// <summary>来自权威表的尸潮参数 HordeGridSize。</summary>
        public int HordeGridSize { get; private set; }
        /// <summary>来自权威表的尸潮参数 HordeSeedCount。</summary>
        public int HordeSeedCount { get; private set; }
        /// <summary>来自权威表的尸潮参数 HordeWaveCount。</summary>
        public int HordeWaveCount { get; private set; }
        /// <summary>来自权威表的尸潮参数 HordeWaveSeconds。</summary>
        public float HordeWaveSeconds { get; private set; }
        /// <summary>来自权威表的尸潮参数 HordeNearEvery。</summary>
        public int HordeNearEvery { get; private set; }
        /// <summary>来自权威表的尸潮参数 HordeActivationBudget。</summary>
        public int HordeActivationBudget { get; private set; }
        /// <summary>来自权威表的尸潮参数 HordeSpawnAttempts。</summary>
        public int HordeSpawnAttempts { get; private set; }
        /// <summary>来自幸存者权威规则表的 LayoutId。</summary>
        public string LayoutId { get; private set; }
        /// <summary>幸存者独立采用布局；不修改普通闯关的同号农场。</summary>
        public ArcadeRoundLayoutParameters Layout { get; private set; }
        /// <summary>采用版场地由现有地图准备事务异步加载。</summary>
        public string EnvironmentPrefabAddress { get; private set; }
        /// <summary>来自幸存者权威规则表的 EnemyId。</summary>
        public string EnemyId { get; private set; }
        /// <summary>来自幸存者权威规则表的 WeaponId。</summary>
        public string WeaponId { get; private set; }
        /// <summary>包含初始步枪的本局总武器槽数。</summary>
        public int WeaponSlots { get; private set; }
        /// <summary>步枪基础弹夹容量及自动换弹时长，数值来自权威规则表。</summary>
        public int RifleMagazineCapacity { get; private set; }
        public float RifleReloadSeconds { get; private set; }
        public float RifleMinimumReloadSeconds { get; private set; }
        /// <summary>独立武器逐级参数；不复用闯关限时效果的计时。</summary>
        public IReadOnlyList<SurvivorWeaponLevelDefinition> WeaponLevels { get; private set; }
        /// <summary>只允许读取表中真实存在的武器等级。</summary>
        public SurvivorWeaponLevelDefinition WeaponLevel(string kind,int level)=>WeaponLevels.Single(x=>x.Kind==kind&&x.Level==level);
        /// <summary>最大等级由连续配置行决定。</summary>
        public int MaximumWeaponLevel(string kind)=>WeaponLevels.Where(x=>x.Kind==kind).Max(x=>x.Level);
        /// <summary>来自幸存者权威规则表的 PlayerMaxHealth。</summary>
        public int PlayerMaxHealth { get; private set; }
        /// <summary>来自幸存者权威规则表的 PlayerMoveSpeed。</summary>
        public float PlayerMoveSpeed { get; private set; }
        /// <summary>来自幸存者权威规则表的 SpawnIntervalSeconds。</summary>
        public float SpawnIntervalSeconds { get; private set; }
        /// <summary>来自幸存者权威规则表的 MinimumSpawnIntervalSeconds。</summary>
        public float MinimumSpawnIntervalSeconds { get; private set; }
        /// <summary>来自幸存者权威规则表的 SpawnIntervalReductionPerMinute。</summary>
        public float SpawnIntervalReductionPerMinute { get; private set; }
        /// <summary>来自幸存者权威规则表的 EnemyHealthGrowthPerMinute。</summary>
        public float EnemyHealthGrowthPerMinute { get; private set; }
        /// <summary>来自幸存者权威规则表的 EnemyDamageGrowthPerMinute。</summary>
        public float EnemyDamageGrowthPerMinute { get; private set; }
        /// <summary>来自幸存者权威规则表的 EnemySpeedGrowthPerMinute。</summary>
        public float EnemySpeedGrowthPerMinute { get; private set; }
        /// <summary>来自幸存者权威规则表的 MaxProjectiles。</summary>
        public int MaxProjectiles { get; private set; }
        /// <summary>分裂弹与爆炸表现的独立预算，来自幸存者权威配置。</summary>
        public int MaxSplitProjectiles { get; private set; }
        public int MaxBlastEffects { get; private set; }
        /// <summary>来自幸存者权威规则表的 MaxDrops。</summary>
        public int MaxDrops { get; private set; }
        /// <summary>来自幸存者权威规则表的 InitialExperienceThreshold。</summary>
        public int InitialExperienceThreshold { get; private set; }
        /// <summary>来自幸存者权威规则表的 ExperienceThresholdGrowth。</summary>
        public int ExperienceThresholdGrowth { get; private set; }
        /// <summary>来自幸存者权威规则表的 ExperiencePerKill。</summary>
        public int ExperiencePerKill { get; private set; }
        /// <summary>经验掉率，0不掉落、1必掉。</summary>
        public float ExperienceDropChance { get; private set; }
        /// <summary>经验专用地面模型资源名，与金币表现独立。</summary>
        public string ExperienceVisualPrefabName { get; private set; }
        /// <summary>按场景物体资源约定解析后的经验模型逻辑地址。</summary>
        public string ExperienceVisualPrefabAddress { get; private set; }
        /// <summary>来自幸存者权威规则表的 PickupRadius。</summary>
        public float PickupRadius { get; private set; }
        /// <summary>来自幸存者权威规则表的 MinimumSpawnDistance。</summary>
        public float MinimumSpawnDistance { get; private set; }
        /// <summary>来自幸存者权威规则表的 AimRange。</summary>
        public float AimRange { get; private set; }
        /// <summary>深夜主角有效攻击及亮区半径。</summary>
        public float NightAimRange { get; private set; }
        /// <summary>强化快照；MaxLevel为零表示可无限选择，效果由MaximumBonus渐近封顶。</summary>
        public IReadOnlyList<SurvivorUpgradeDefinition> Upgrades { get; private set; }
        /// <summary>跨武器与敌人的共用效果操作定义。</summary>
        public IReadOnlyList<SurvivorStatusEffectDefinition> StatusEffects { get; private set; }
        /// <summary>把来源和触发条件映射到状态效果及展示文案。</summary>
        public IReadOnlyList<SurvivorEffectApplicationDefinition> EffectApplications { get; private set; }
        /// <summary>按来源与触发读取已校验的效果绑定，不创建临时集合。</summary>
        public SurvivorEffectApplicationDefinition FindEffectApplication(string sourceKind,string sourceId,string trigger)
            =>EffectApplications.FirstOrDefault(x=>x.SourceKind==sourceKind&&x.SourceId==sourceId&&x.Trigger==trigger);
        /// <summary>从生成表复制并完整校验基础数值与引用，不暴露可变生成行。</summary>
        public static SurvivorConfiguration FromTables(global::Tables tables)
        {
            if (tables == null || tables.TbSurvivorRule.DataList.Count != 1) throw new ArgumentException("幸存者规则必须恰好一行");
            var r = tables.TbSurvivorRule.DataList[0];
            if(float.IsNaN(r.NightAimRange)||float.IsInfinity(r.NightAimRange)||r.NightAimRange<=0||r.NightAimRange>r.AimRange)throw new ArgumentException("夜间攻击范围必须为不大于白天范围的有限正数");
            if(float.IsNaN(r.GoldDropMultiplier)||float.IsInfinity(r.GoldDropMultiplier)||r.GoldDropMultiplier<0||r.GoldDropMultiplier>1)throw new ArgumentException("金币倍率必须为0到1的有限值");
            if(r.HordeSeedCount!=1||r.HordeWaveCount!=1)throw new ArgumentException("分散模式每个出生记录必须为单个敌人");
            if (!(r.HordeGridSize>0)) throw new ArgumentException("尸潮 HordeGridSize 必须为有限正数");
            if (!(r.HordeSeedCount>0)) throw new ArgumentException("尸潮 HordeSeedCount 必须为有限正数");
            if (!(r.HordeWaveCount>0)) throw new ArgumentException("尸潮 HordeWaveCount 必须为有限正数");
            if (!(r.HordeWaveSeconds>0) || float.IsInfinity(r.HordeWaveSeconds)) throw new ArgumentException("尸潮 HordeWaveSeconds 必须为有限正数");
            if (!(r.HordeNearEvery>0)) throw new ArgumentException("尸潮 HordeNearEvery 必须为有限正数");
            if (!(r.HordeActivationBudget>0)) throw new ArgumentException("尸潮 HordeActivationBudget 必须为有限正数");
            if (!(r.HordeSpawnAttempts>0)) throw new ArgumentException("尸潮 HordeSpawnAttempts 必须为有限正数");
            if(r.RifleMagazineCapacity<=0 || new[]{r.RifleReloadSeconds,r.RifleMinimumReloadSeconds}.Any(x=>float.IsNaN(x)||float.IsInfinity(x)||x<=0) || r.RifleMinimumReloadSeconds>r.RifleReloadSeconds)
                throw new ArgumentException("步枪弹夹容量与换弹时长配置无效");
            if (float.IsNaN(r.PlayerMaxHealth) || float.IsInfinity(r.PlayerMaxHealth) || r.PlayerMaxHealth <= 0) throw new ArgumentException("幸存者 PlayerMaxHealth 必须为有限正数");
            if (float.IsNaN(r.PlayerMoveSpeed) || float.IsInfinity(r.PlayerMoveSpeed) || r.PlayerMoveSpeed <= 0) throw new ArgumentException("幸存者 PlayerMoveSpeed 必须为有限正数");
            if (float.IsNaN(r.SpawnIntervalSeconds) || float.IsInfinity(r.SpawnIntervalSeconds) || r.SpawnIntervalSeconds <= 0) throw new ArgumentException("幸存者 SpawnIntervalSeconds 必须为有限正数");
            if (float.IsNaN(r.MinimumSpawnIntervalSeconds) || float.IsInfinity(r.MinimumSpawnIntervalSeconds) || r.MinimumSpawnIntervalSeconds <= 0) throw new ArgumentException("幸存者 MinimumSpawnIntervalSeconds 必须为有限正数");
            if (float.IsNaN(r.SpawnIntervalReductionPerMinute) || float.IsInfinity(r.SpawnIntervalReductionPerMinute) || r.SpawnIntervalReductionPerMinute <= 0) throw new ArgumentException("幸存者 SpawnIntervalReductionPerMinute 必须为有限正数");
            if (float.IsNaN(r.EnemyHealthGrowthPerMinute) || float.IsInfinity(r.EnemyHealthGrowthPerMinute) || r.EnemyHealthGrowthPerMinute < 0) throw new ArgumentException("幸存者 EnemyHealthGrowthPerMinute 必须为有限非负数");
            if (float.IsNaN(r.EnemyDamageGrowthPerMinute) || float.IsInfinity(r.EnemyDamageGrowthPerMinute) || r.EnemyDamageGrowthPerMinute < 0) throw new ArgumentException("幸存者 EnemyDamageGrowthPerMinute 必须为有限非负数");
            if (float.IsNaN(r.EnemySpeedGrowthPerMinute) || float.IsInfinity(r.EnemySpeedGrowthPerMinute) || r.EnemySpeedGrowthPerMinute < 0) throw new ArgumentException("幸存者 EnemySpeedGrowthPerMinute 必须为有限非负数");
            if (float.IsNaN(r.MaxProjectiles) || float.IsInfinity(r.MaxProjectiles) || r.MaxProjectiles <= 0) throw new ArgumentException("幸存者 MaxProjectiles 必须为有限正数");
            if (float.IsNaN(r.MaxDrops) || float.IsInfinity(r.MaxDrops) || r.MaxDrops <= 0) throw new ArgumentException("幸存者 MaxDrops 必须为有限正数");
            if (float.IsNaN(r.InitialExperienceThreshold) || float.IsInfinity(r.InitialExperienceThreshold) || r.InitialExperienceThreshold <= 0) throw new ArgumentException("幸存者 InitialExperienceThreshold 必须为有限正数");
            if(r.UpgradeRefreshes<0)throw new ArgumentException("幸存者 UpgradeRefreshes 不可为负");
            if (float.IsNaN(r.ExperienceThresholdGrowth) || float.IsInfinity(r.ExperienceThresholdGrowth) || r.ExperienceThresholdGrowth <= 0) throw new ArgumentException("幸存者 ExperienceThresholdGrowth 必须为有限正数");
            if (float.IsNaN(r.ExperiencePerKill) || float.IsInfinity(r.ExperiencePerKill) || r.ExperiencePerKill <= 0) throw new ArgumentException("幸存者 ExperiencePerKill 必须为有限正数");
            if (float.IsNaN(r.PickupRadius) || float.IsInfinity(r.PickupRadius) || r.PickupRadius <= 0) throw new ArgumentException("幸存者 PickupRadius 必须为有限正数");
            if (float.IsNaN(r.MinimumSpawnDistance) || float.IsInfinity(r.MinimumSpawnDistance) || r.MinimumSpawnDistance <= 0) throw new ArgumentException("幸存者 MinimumSpawnDistance 必须为有限正数");
            if (float.IsNaN(r.AimRange) || float.IsInfinity(r.AimRange) || r.AimRange <= 0) throw new ArgumentException("幸存者 AimRange 必须为有限正数");
            if (r.MinimumSpawnIntervalSeconds > r.SpawnIntervalSeconds || tables.TbSurvivorMapLayout.GetOrDefault(r.LayoutId) == null || tables.TbEnemy.GetOrDefault(r.EnemyId) == null || tables.TbArcadeWeapon.GetOrDefault(r.WeaponId) == null) throw new ArgumentException("幸存者引用或出生间隔无效");
            var layout=ArcadeRoundLayoutParameters.FromConfig(tables.TbSurvivorMapLayout.Get(r.LayoutId));
            if(!global::Game.ResourceAddress.TryFromFileName(global::Game.ResourceAddressKind.SceneObjectPrefab,r.EnvironmentPrefabName,false,out var environmentAddress,out var environmentError))
                throw new ArgumentException("幸存者场地资源无效："+environmentError);
            if (float.IsNaN(r.ExperienceDropChance) || float.IsInfinity(r.ExperienceDropChance) || r.ExperienceDropChance < 0 || r.ExperienceDropChance > 1)
                throw new ArgumentException("幸存者经验掉率必须在0到1之间");
            if (!global::Game.ResourceAddress.TryFromFileName(global::Game.ResourceAddressKind.SceneObjectPrefab,r.ExperienceVisualPrefabName,false,out var experienceAddress,out var experienceError))
                throw new ArgumentException("幸存者经验模型无效："+experienceError);
            var upgrades = tables.TbSurvivorUpgrade.DataList.Select(x =>
            {
                if (!global::Game.ResourceAddress.TryFromFileName(global::Game.ResourceAddressKind.ItemIcon, x.IconName, false, out var iconAddress, out var iconError))
                    throw new ArgumentException($"幸存者强化 {x.Id} 图标配置无效：{iconError}");
                return new SurvivorUpgradeDefinition(x.Id, x.Kind, x.AmountPerLevel, x.MaximumBonus, x.MaxLevel,x.Weight,x.EffectCountBase,x.EffectCountStep,x.EffectRadiusBase,x.EffectRadiusStep,x.EffectDamageBase,x.EffectDamageStep,x.EffectAngleDegrees,x.ExclusiveGroup,x.ActivationDelaySeconds,x.AreaSlowBase,x.AreaSlowStep,iconAddress);
            }).ToArray();
            var statusEffects=tables.TbSurvivorStatusEffect.DataList.Select(x=>new SurvivorStatusEffectDefinition(x.Id,x.Operation,x.StackPolicy,x.MaxStacks,x.ValueCap,x.DurationPolicy)).ToArray();
            if(statusEffects.Length==0||statusEffects.Select(x=>x.Id).Distinct().Count()!=statusEffects.Length)throw new ArgumentException("状态效果定义不能为空且标识不能重复");
            var effectById=statusEffects.ToDictionary(x=>x.Id,StringComparer.Ordinal);
            var upgradeById=upgrades.ToDictionary(x=>x.Id,StringComparer.Ordinal);
            var enemyRows=tables.TbSurvivorEnemy.DataList.ToDictionary(x=>x.Id,StringComparer.Ordinal);
            var applications=tables.TbSurvivorEffectApplication.DataList.Select(x=>
            {
                if(x.EffectId_Ref==null||!effectById.TryGetValue(x.EffectId,out var effect))throw new ArgumentException($"状态效果应用 {x.Id} 引用了不存在的效果 {x.EffectId}");
                if(x.SourceKind=="Upgrade")
                {
                    if(!upgradeById.TryGetValue(x.SourceId,out var upgrade)||!upgrade.IsModifier||upgrade.TargetWeapon!="Rifle"||x.Trigger!="DirectHit")throw new ArgumentException($"状态效果应用 {x.Id} 的强化来源或触发条件无效");
                }
                else if(x.SourceKind=="EnemyAura")
                {
                    if(!enemyRows.TryGetValue(x.SourceId,out var enemy)||enemy.SpecialKind!="StatusAura"||x.Trigger!="AuraPulse")throw new ArgumentException($"状态效果应用 {x.Id} 的敌人光环来源或触发条件无效");
                }
                else throw new ArgumentException($"状态效果应用 {x.Id} 的来源类型不受支持");
                int maxLevel=x.SourceKind=="Upgrade"?upgradeById[x.SourceId].MaxLevel:1;
                return new SurvivorEffectApplicationDefinition(x.Id,x.SourceKind,x.SourceId,x.Trigger,effect,maxLevel,x.DurationSeconds,x.DurationStepSeconds,x.MagnitudeBase,x.MagnitudeStep,x.MagnitudeMode,x.DisplayKind,x.BadgeKind,x.AccentColor,x.TitleKey,x.DetailKey,x.CardStatKey,x.CardTriggerKey,x.CardNoteKey,x.CardRouteKey);
            }).ToArray();
            if(applications.Select(x=>x.Id).Distinct().Count()!=applications.Length)throw new ArgumentException("状态效果应用标识不能重复");
            if(applications.Select(x=>(x.SourceKind,x.SourceId,x.Trigger)).Distinct().Count()!=applications.Length)throw new ArgumentException("同一状态来源与触发条件只能绑定一个效果应用");
            if(applications.Any(x=>x.SourceKind=="Upgrade"&&(string.IsNullOrWhiteSpace(x.TitleKey)||string.IsNullOrWhiteSpace(x.DetailKey)||string.IsNullOrWhiteSpace(x.CardStatKey)||string.IsNullOrWhiteSpace(x.CardTriggerKey)||string.IsNullOrWhiteSpace(x.CardNoteKey))))
                throw new ArgumentException("武器状态效果应用缺少卡片展示键");
            foreach(var upgrade in upgrades.Where(x=>x.Kind=="RifleFire"||x.Kind=="RifleFrost"))
                if(applications.Count(x=>x.SourceKind=="Upgrade"&&x.SourceId==upgrade.Id&&x.Trigger=="DirectHit")!=1)throw new ArgumentException($"强化 {upgrade.Id} 必须恰好绑定一个直接命中效果");
            foreach(var enemy in enemyRows.Values.Where(x=>x.SpecialKind=="StatusAura"))
                if(applications.Count(x=>x.SourceKind=="EnemyAura"&&x.SourceId==enemy.Id&&x.Trigger=="AuraPulse")!=1)throw new ArgumentException($"敌人光环 {enemy.Id} 必须恰好绑定一个状态效果");
            // 有限项目选满后仍须有可选项；停用项不计入兜底候选。
            if (upgrades.Select(x => x.Kind).Distinct().Count() != upgrades.Length || !upgrades.Any(x => x.MaxLevel == 0 && x.Weight > 0)) throw new ArgumentException("幸存者需要至少一种启用的无限强化且类型不重复");
            if(r.MaxSplitProjectiles<0||r.MaxSplitProjectiles>=r.MaxProjectiles||r.MaxBlastEffects<1)
                throw new ArgumentException("强化弹丸与特效预算无效");
            if(upgrades.Count(x=>x.Kind=="RifleMultishot")!=1)throw new ArgumentException("缺少或重复步枪多重射击");
            if(upgrades.Any(u=>u.IsModifier&&u.TargetWeapon!="Rifle"&&u.Weight>0))throw new ArgumentException("弹丸强化只允许主武器启用");
            foreach(var owner in new[]{"Rifle"})
                foreach(var effect in new[]{"Pierce","Explosion","Split"})
                    if(upgrades.Count(u=>u.Kind==owner+effect)!=1)throw new ArgumentException("武器强化必须完整配置");
            if(r.WeaponSlots<1||r.WeaponSlots>3)throw new ArgumentException("幸存者武器槽必须为1至3");
            var weaponLevels=tables.TbSurvivorWeaponLevel.DataList.Select(x=>new SurvivorWeaponLevelDefinition(x.Kind,x.Level,x.Damage,x.FireIntervalSeconds,x.Range,x.ProjectileSpeed,x.ProjectileLifetimeSeconds,x.AreaRadius,x.AreaDurationSeconds)).ToArray();
            foreach(var kind in new[]{"Rifle","Drone","Molotov","SlimeBottle","RocketSupport"})
            {
                var levels=weaponLevels.Where(x=>x.Kind==kind).OrderBy(x=>x.Level).ToArray();
                if(levels.Length==0 || !levels.Select(x=>x.Level).SequenceEqual(Enumerable.Range(1,levels.Length)))throw new ArgumentException("武器等级必须从1连续配置且不重复");
                var upgrade=upgrades.SingleOrDefault(x=>x.Kind==kind);
                // 主武器可以只提供基础能力；辅助武器仍必须具备完整升级链。
                if((upgrade==null && kind!="Rifle") || (upgrade!=null && upgrade.MaxLevel!=(kind=="Rifle"?levels.Length-1:levels.Length)))throw new ArgumentException("武器升级上限与等级表不一致");
            }
            return new SurvivorConfiguration {
                Id = r.Id,

                HordeGridSize=r.HordeGridSize,
                HordeSeedCount=r.HordeSeedCount,
                HordeWaveCount=r.HordeWaveCount,
                HordeWaveSeconds=r.HordeWaveSeconds,
                HordeNearEvery=r.HordeNearEvery,
                HordeActivationBudget=r.HordeActivationBudget,
                HordeSpawnAttempts=r.HordeSpawnAttempts,
                WeaponSlots=r.WeaponSlots,
                RifleMagazineCapacity=r.RifleMagazineCapacity,
                RifleReloadSeconds=r.RifleReloadSeconds,
                RifleMinimumReloadSeconds=r.RifleMinimumReloadSeconds,
                WeaponLevels=Array.AsReadOnly(weaponLevels),
                LayoutId = r.LayoutId,
                Layout=layout,
                EnvironmentPrefabAddress=environmentAddress,
                EnemyId = r.EnemyId,
                WeaponId = r.WeaponId,
                PlayerMaxHealth = r.PlayerMaxHealth,
                PlayerMoveSpeed = r.PlayerMoveSpeed,
                SpawnIntervalSeconds = r.SpawnIntervalSeconds,
                MinimumSpawnIntervalSeconds = r.MinimumSpawnIntervalSeconds,
                SpawnIntervalReductionPerMinute = r.SpawnIntervalReductionPerMinute,
                EnemyHealthGrowthPerMinute = r.EnemyHealthGrowthPerMinute,
                EnemyDamageGrowthPerMinute = r.EnemyDamageGrowthPerMinute,
                EnemySpeedGrowthPerMinute = r.EnemySpeedGrowthPerMinute,
                MaxProjectiles = r.MaxProjectiles,
                MaxSplitProjectiles=r.MaxSplitProjectiles,MaxBlastEffects=r.MaxBlastEffects,
                MaxDrops = r.MaxDrops,
                GoldDropMultiplier = r.GoldDropMultiplier,
                InitialExperienceThreshold = r.InitialExperienceThreshold,
                ExperienceThresholdGrowth = r.ExperienceThresholdGrowth,
                UpgradeRefreshes = r.UpgradeRefreshes,
                ExperiencePerKill = r.ExperiencePerKill,
                ExperienceDropChance = r.ExperienceDropChance,
                ExperienceVisualPrefabName = r.ExperienceVisualPrefabName,
                ExperienceVisualPrefabAddress = experienceAddress,
                PickupRadius = r.PickupRadius,
                MinimumSpawnDistance = r.MinimumSpawnDistance,
                AimRange = r.AimRange,
                NightAimRange = r.NightAimRange,
                Upgrades = Array.AsReadOnly(upgrades),
                StatusEffects=Array.AsReadOnly(statusEffects),
                EffectApplications=Array.AsReadOnly(applications)
            };
        }
    }
    /// <summary>强化只读定义；有限项线性增加，无限项采用渐近上限避免数值无限增长。</summary>
    public sealed class SurvivorUpgradeDefinition
    {
        /// <summary>强化配置 Id。</summary>
        public string Id { get; }
        /// <summary>强化配置 Kind。</summary>
        public string Kind { get; }
        /// <summary>强化配置 AmountPerLevel。</summary>
        public float AmountPerLevel { get; }
        /// <summary>强化配置 MaximumBonus。</summary>
        public float MaximumBonus { get; }
        /// <summary>强化配置 MaxLevel。</summary>
        public int MaxLevel { get; }
        /// <summary>按 ItemIcon 类别前缀解析后的强化图标逻辑地址。</summary>
        public string IconAddress { get; }
        /// <summary>候选无放回抽取权重；零表示停用，保留配置顺序与旧文案编号。</summary>
        public int Weight { get; }
        /// <summary>武器候选使用独立装备等级，不把全局属性层数当武器等级。</summary>
        public bool IsWeapon => Kind=="Rifle"||Kind=="Drone"||Kind=="Molotov"||Kind=="SlimeBottle"||Kind=="RocketSupport";
        /// <summary>独立强化的武器归属与效果；基础武器升级不作为效果等级。</summary>
        public bool IsModifier => ModifierKind!=null;
        public string TargetWeapon => Kind.StartsWith("Rifle",StringComparison.Ordinal)?"Rifle":Kind.StartsWith("Drone",StringComparison.Ordinal)?"Drone":null;
        public string ModifierKind => Kind!="DroneFlame"&&TargetWeapon!=null&&Kind.Length>TargetWeapon.Length?Kind.Substring(TargetWeapon.Length):null;
        /// <summary>多重射击相邻弹道角度，来自权威配置。</summary>
        public float EffectAngleDegrees { get; }
        private readonly int effectCountBase,effectCountStep;
        private readonly float effectRadiusBase,effectRadiusStep,effectDamageBase,effectDamageStep;
        /// <summary>同组首次选择即锁定；空组不参与互斥。</summary>
        public string ExclusiveGroup { get; }
        /// <summary>恢复触发前需要连续满足条件的有效战斗秒。</summary>
        public float ActivationDelaySeconds { get; }
        /// <summary>粘液瓶区域专用减速，等级从1开始按线性曲线递增。</summary>
        private readonly float areaSlowBase,areaSlowStep;
        public float AreaSlowStrength(int level)=>level<=0?0:areaSlowBase+(Math.Min(level,MaxLevel)-1)*areaSlowStep;
        /// <summary>恢复比例按当前最大生命每秒计算。</summary>
        public bool IsRecovery=>Kind=="RecoveryStill"||Kind=="RecoverySafe"||Kind=="RecoveryAlways";
        /// <summary>等级零表示尚未取得，所有数值从权威配置线性求值。</summary>
        public int EffectCount(int level)=>level<=0?0:effectCountBase+(Math.Min(level,MaxLevel)-1)*effectCountStep;
        public float EffectRadius(int level)=>level<=0?0:effectRadiusBase+(Math.Min(level,MaxLevel)-1)*effectRadiusStep;
        public float EffectDamage(int level)=>level<=0?0:effectDamageBase+(Math.Min(level,MaxLevel)-1)*effectDamageStep;
        /// <summary>构造并拒绝未知类型及无效数值。</summary>
        public SurvivorUpgradeDefinition(string id, string kind, float amountPerLevel, float maximumBonus, int maxLevel)
            :this(id,kind,amountPerLevel,maximumBonus,maxLevel,10) { }
        /// <summary>正式配置显式传入权重；旧构造仅保留既有调用兼容。</summary>
        public SurvivorUpgradeDefinition(string id, string kind, float amountPerLevel, float maximumBonus, int maxLevel,int weight,int countBase=0,int countStep=0,float radiusBase=0,float radiusStep=0,float damageBase=0,float damageStep=0,float angleDegrees=0,string exclusiveGroup="",float activationDelaySeconds=0,float areaSlowBase=0,float areaSlowStep=0,string iconAddress="")
        {
            if (string.IsNullOrWhiteSpace(id) || !new[] { "Damage", "FireRate", "Health", "MoveSpeed", "Pickup","GlobalPickup","Rifle","Drone","Molotov","SlimeBottle","RocketSupport","DroneFlame","Magazine","Reload","RiflePierce","RifleExplosion","RifleSplit","DronePierce","DroneExplosion","DroneSplit","RifleMultishot","RecoveryStill","RecoverySafe","RecoveryAlways","RifleFire","RifleFrost" }.Contains(kind) || float.IsNaN(amountPerLevel) || float.IsInfinity(amountPerLevel) || amountPerLevel <= 0 || float.IsNaN(maximumBonus) || float.IsInfinity(maximumBonus) || maximumBonus <= 0 || maxLevel < 0 || weight<0) throw new ArgumentException("幸存者强化配置无效");
            if(float.IsNaN(activationDelaySeconds)||float.IsInfinity(activationDelaySeconds)||activationDelaySeconds<0)throw new ArgumentException("恢复等待时间必须是有限非负数");
            ExclusiveGroup=exclusiveGroup??string.Empty;ActivationDelaySeconds=activationDelaySeconds;
            this.areaSlowBase=areaSlowBase;this.areaSlowStep=areaSlowStep;
            if(new[]{areaSlowBase,areaSlowStep}.Any(v=>float.IsNaN(v)||float.IsInfinity(v)||v<0)||
                (kind=="SlimeBottle"&&(maxLevel!=5||areaSlowBase<=0||areaSlowBase+4*areaSlowStep>=1))||
                (kind!="SlimeBottle"&&(areaSlowBase!=0||areaSlowStep!=0)))throw new ArgumentException("粘液瓶区域减速参数无效");
            Id = id; Kind = kind; AmountPerLevel = amountPerLevel; MaximumBonus = maximumBonus; MaxLevel = maxLevel;Weight=weight;
            IconAddress = iconAddress ?? string.Empty;
            EffectAngleDegrees=angleDegrees;effectCountBase=countBase;effectCountStep=countStep;effectRadiusBase=radiusBase;effectRadiusStep=radiusStep;effectDamageBase=damageBase;effectDamageStep=damageStep;
            if(kind=="DroneFlame" && (maxLevel!=1 || !(radiusBase>0 && radiusBase<=32) || !(damageBase>0 && damageBase<=100)
                || !(angleDegrees>0 && angleDegrees<=180) || !(activationDelaySeconds>=.05f && activationDelaySeconds<=1)))
                throw new ArgumentException("无人机喷火改装参数无效");
            if(IsModifier&&(maxLevel!=(ModifierKind=="Multishot"?4:3)||countBase<0||countStep<0||
                new[]{radiusBase,radiusStep,damageBase,damageStep,angleDegrees}.Any(v=>float.IsNaN(v)||float.IsInfinity(v)||v<0)||
                (ModifierKind=="Multishot"&&(countBase!=1||countStep!=1||angleDegrees<=0||angleDegrees>30))||(ModifierKind=="Pierce"&&countBase<1)||(ModifierKind=="Split"&&(countBase<2||damageBase<=0))||
                (ModifierKind=="Explosion"&&(radiusBase<=0||damageBase<=0))||EffectCount(3)>16||EffectDamage(3)>1))
                throw new ArgumentException("武器强化参数无效");
        }
        /// <summary>返回累计加成；伤害/射速/移速为比例，生命/拾取为绝对值。</summary>
        public double BonusAtLevel(int level)
        {
            double count = Math.Max(0, level);
            // 弹夹按基础容量百分比逐层累加，不能套用无限属性的渐近算法。
            if(Kind=="Magazine")return Math.Min(MaximumBonus,count*AmountPerLevel);
            return MaxLevel == 0 ? MaximumBonus * count / (MaximumBonus / AmountPerLevel + count) : Math.Min(MaximumBonus, Math.Min(MaxLevel, count) * AmountPerLevel);
        }
    }

    /// <summary>配置驱动的状态效果操作、叠加上限与时限策略。</summary>
    public sealed class SurvivorStatusEffectDefinition
    {
        public string Id { get; }
        public string Operation { get; }
        public string StackPolicy { get; }
        public int MaxStacks { get; }
        public float ValueCap { get; }
        public string DurationPolicy { get; }
        public SurvivorStatusEffectDefinition(string id,string operation,string stackPolicy,int maxStacks,float valueCap,string durationPolicy)
        {
            if(string.IsNullOrWhiteSpace(id)||!new[]{"DamageOverTime","MovementSlow","MaxHealthPerStack","MoveSpeedPerStack","ShieldPool"}.Contains(operation)||
                !new[]{"RefreshStrongest","CappedStacks","CappedPool"}.Contains(stackPolicy)||!new[]{"Refresh","Permanent"}.Contains(durationPolicy)||
                maxStacks<=0||float.IsNaN(valueCap)||float.IsInfinity(valueCap)||valueCap<0||
                (operation=="DamageOverTime"&&stackPolicy!="RefreshStrongest")||
                (operation=="MovementSlow"&&(stackPolicy!="RefreshStrongest"||valueCap<=0||valueCap>1))||
                ((operation=="MaxHealthPerStack"||operation=="MoveSpeedPerStack")&&stackPolicy!="CappedStacks")||
                (operation=="ShieldPool"&&(stackPolicy!="CappedPool"||valueCap<=0))||
                ((operation=="DamageOverTime"||operation=="MovementSlow")!=(durationPolicy=="Refresh")))
                throw new ArgumentException("幸存者状态效果定义无效");
            Id=id;Operation=operation;StackPolicy=stackPolicy;MaxStacks=maxStacks;ValueCap=valueCap;DurationPolicy=durationPolicy;
        }
    }

    /// <summary>来源触发后的数值曲线与展示键；武器弹丸可冻结其计算结果。</summary>
    public sealed class SurvivorEffectApplicationDefinition
    {
        public string Id { get; }
        public string SourceKind { get; }
        public string SourceId { get; }
        public string Trigger { get; }
        public SurvivorStatusEffectDefinition Effect { get; }
        public int MaxLevel { get; }
        public float DurationSeconds { get; }
        public float DurationStepSeconds { get; }
        public float MagnitudeBase { get; }
        public float MagnitudeStep { get; }
        public string MagnitudeMode { get; }
        public string DisplayKind { get; }
        public string BadgeKind { get; }
        public string AccentColor { get; }
        public string TitleKey { get; }
        public string DetailKey { get; }
        public string CardStatKey { get; }
        public string CardTriggerKey { get; }
        public string CardNoteKey { get; }
        public string CardRouteKey { get; }
        public SurvivorEffectApplicationDefinition(string id,string sourceKind,string sourceId,string trigger,SurvivorStatusEffectDefinition effect,int maxLevel,float duration,float durationStep,float magnitude,float magnitudeStep,string magnitudeMode,string displayKind,string badgeKind,string accentColor,string titleKey,string detailKey,string cardStatKey,string cardTriggerKey,string cardNoteKey,string cardRouteKey)
        {
            if(string.IsNullOrWhiteSpace(id)||string.IsNullOrWhiteSpace(sourceId)||effect==null||
                (sourceKind!="Upgrade"&&sourceKind!="EnemyAura")||maxLevel<=0||
                (trigger!="DirectHit"&&trigger!="AuraPulse")||
                (sourceKind=="Upgrade"&&trigger!="DirectHit")||(sourceKind=="EnemyAura"&&trigger!="AuraPulse")||
                new[]{duration,durationStep,magnitude,magnitudeStep}.Any(x=>float.IsNaN(x)||float.IsInfinity(x)||x<0)||
                (magnitudeMode!="Flat"&&magnitudeMode!="DamageFraction")||
                (magnitudeMode=="DamageFraction"&&(effect.Operation!="DamageOverTime"||sourceKind!="Upgrade"))||
                ((effect.DurationPolicy=="Refresh")!=(duration>0))||
                (effect.DurationPolicy=="Permanent"&&durationStep!=0)||
                (sourceKind=="Upgrade"&&string.IsNullOrWhiteSpace(displayKind)))
                throw new ArgumentException("幸存者状态效果应用定义无效");
            Id=id;SourceKind=sourceKind;SourceId=sourceId;Trigger=trigger;Effect=effect;MaxLevel=maxLevel;DurationSeconds=duration;DurationStepSeconds=durationStep;
            MagnitudeBase=magnitude;MagnitudeStep=magnitudeStep;MagnitudeMode=magnitudeMode;DisplayKind=displayKind??string.Empty;BadgeKind=badgeKind??string.Empty;AccentColor=accentColor??string.Empty;
            TitleKey=titleKey??string.Empty;DetailKey=detailKey??string.Empty;CardStatKey=cardStatKey??string.Empty;CardTriggerKey=cardTriggerKey??string.Empty;CardNoteKey=cardNoteKey??string.Empty;CardRouteKey=cardRouteKey??string.Empty;
            if(sourceKind=="Upgrade"&&(magnitude<=0||string.IsNullOrWhiteSpace(TitleKey)||string.IsNullOrWhiteSpace(DetailKey)||string.IsNullOrWhiteSpace(CardStatKey)||string.IsNullOrWhiteSpace(CardTriggerKey)||string.IsNullOrWhiteSpace(CardNoteKey)))
                throw new ArgumentException("强化状态效果缺少有效数值或展示配置");
            if(sourceKind=="EnemyAura"&&magnitude<=0)throw new ArgumentException("敌人光环效果强度必须为正数");
            double maximumMagnitude=magnitude+(maxLevel-1)*(double)magnitudeStep;
            double maximumDuration=duration+(maxLevel-1)*(double)durationStep;
            if(double.IsNaN(maximumMagnitude)||double.IsInfinity(maximumMagnitude)||maximumMagnitude>float.MaxValue||double.IsNaN(maximumDuration)||double.IsInfinity(maximumDuration)||maximumDuration>float.MaxValue)throw new ArgumentException("状态效果等级曲线超出有限数值范围");
            if(magnitudeMode=="DamageFraction"&&maximumMagnitude>=1)throw new ArgumentException("燃烧伤害比例必须小于1");
            if(effect.Operation=="MovementSlow"&&maximumMagnitude>effect.ValueCap)throw new ArgumentException("状态效果减速强度超过定义上限");
        }
        public float MagnitudeAtLevel(int level)=>level<=0?0:MagnitudeBase+(Math.Min(level,MaxLevel)-1)*MagnitudeStep;
        public float DurationAtLevel(int level)=>level<=0?0:DurationSeconds+(Math.Min(level,MaxLevel)-1)*DurationStepSeconds;
    }

    /// <summary>幸存者武器一级完整参数快照；值只来自Luban权威表。</summary>
    public sealed class SurvivorWeaponLevelDefinition
    {
        /// <summary>武器类型及独立等级。</summary>
        public string Kind { get; }
        public int Level { get; }
        /// <summary>单发基础伤害与射击间隔。</summary>
        public int Damage { get; }
        public float FireIntervalSeconds { get; }
        /// <summary>瞄准距离、弹速及弹丸寿命。</summary>
        public float Range { get; }
        public float ProjectileSpeed { get; }
        public float ProjectileLifetimeSeconds { get; }
        /// <summary>火区半径与持续时间；燃烧弹Damage为每秒伤害，ProjectileLifetimeSeconds为飞行时长。</summary>
        public float AreaRadius { get; }
        public float AreaDurationSeconds { get; }
        public SurvivorWeaponLevelDefinition(string kind,int level,int damage,float interval,float range,float speed,float lifetime,float areaRadius=0,float areaDurationSeconds=0)
        {
            if((kind!="Rifle"&&kind!="Drone"&&kind!="Molotov"&&kind!="SlimeBottle"&&kind!="RocketSupport")||level<1||(kind=="SlimeBottle"?damage!=0:damage<1)||new[]{interval,range,speed,lifetime}.Any(x=>float.IsNaN(x)||float.IsInfinity(x)||x<=0))throw new ArgumentException("幸存者武器等级参数无效");
            if(new[]{areaRadius,areaDurationSeconds}.Any(x=>float.IsNaN(x)||float.IsInfinity(x)||x<0)||((kind=="Molotov"||kind=="SlimeBottle")&&(areaRadius<=0||areaDurationSeconds<=0)))throw new ArgumentException("火区参数无效");
            if(kind=="RocketSupport" && areaRadius<=0) throw new ArgumentException("支援武器范围无效");
            AreaRadius=areaRadius;AreaDurationSeconds=areaDurationSeconds;
            Kind=kind;Level=level;Damage=damage;FireIntervalSeconds=interval;Range=range;ProjectileSpeed=speed;ProjectileLifetimeSeconds=lifetime;
        }
    }
}
