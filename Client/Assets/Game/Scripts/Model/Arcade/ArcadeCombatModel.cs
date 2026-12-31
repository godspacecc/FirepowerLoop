using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>据点驻守敌人从警戒到追击、回撤和治疗的状态。</summary>
    internal enum DefenseGuardPhase { None, Waiting, Chasing, Returning, Recovering }

    /// <summary>Boss 当前执行到的技能阶段。</summary>
    public enum ArcadeBossPhase
    {
        /// <summary>当前没有执行 Boss 技能。</summary>
        None = 0,
        /// <summary>先显示预警，提醒玩家技能即将发动。</summary>
        Telegraph = 1,
        /// <summary>Boss 正在向目标冲撞。</summary>
        Charging = 2,
        /// <summary>射线攻击前显示预警。</summary>
        RayTelegraph = 3,
    }

    /// <summary>街机敌人运行数据，负责保存敌人的本局状态和表现信息。</summary>
    internal sealed class ArcadeEnemyRuntime
    {
        /// <summary>码头海路活动状态，回池清零。</summary>
        public FirepowerLoop.Arcade.ArcadeDockSeaEntryState DockSeaEntry;
        /// <summary>普通敌人的场外接近状态，回池清零，不改变受伤资格。</summary>
        public FirepowerLoop.Arcade.ArcadeOutsideEntryState OutsideEntry;
        /// <summary>敌人生命值大于零时可以成为攻击目标。</summary>
        public bool CanBeAttacked => Health > 0;
        /// <summary>当前地图特色敌人的现身及一次重生状态，不写入轮前存档。</summary>
        public FirepowerLoop.Arcade.ArcadeStageEnemyState StageEnemy;
        /// <summary>敌人被撞飞和落地后僵直的状态；回收敌人时清空。</summary>
        public FirepowerLoop.Arcade.ArcadeHerdImpactState HerdImpact;
        /// <summary>真实火焰命中后的短暂表现计时，不造成持续伤害。</summary>
        public float FlameHitRemainingSeconds;
        /// <summary>最后一次有效伤害是否来自喷火器，仅用于死亡表现。</summary>
        public bool LastDamageWasFlame;
        /// <summary>当前敌人在同来源残火内的接触时间；离开覆盖后重新计时。</summary>
        public float EvolutionBurnContactSeconds;
        /// <summary>敌人在本局中的编号。</summary>
        public int Id;
        /// <summary>敌人的配置编号，用于读取基础属性和表现资源。</summary>
        public string ConfigId;
        /// <summary>据点敌人出生时分配的可掉落武器，空手时为空。</summary>
        public string DefenseCarriedWeaponId;
        /// <summary>敌人出生时确定是否会掉落紫色骷髅；强化生命不会改变掉落类型。</summary>
        public bool BlocksPurpleSkullDrop;
        /// <summary>敌人的攻击方式。</summary>
        public global::EnemyAttackKind AttackKind;
        /// <summary>敌人在地图上的当前位置。</summary>
        public Vector2 Position;
        /// <summary>本帧据点普通敌人的攻击接触点，供模型和近战动作读取。</summary>
        public Vector2? DefenseAttackPoint;
        /// <summary>驻守状态及本局出生点，普通敌人的状态为 None。</summary>
        public DefenseGuardPhase GuardPhase;
        public Vector2 GuardHome;
        /// <summary>从抵达驻守点开始计算的回血时间和起始生命值。</summary>
        public float GuardRecoveryElapsed;
        public int GuardRecoveryStartHealth;
        /// <summary>敌人当前生命值。</summary>
        public int Health;
        /// <summary>敌人最大生命值。</summary>
        public int MaxHealth;
        /// <summary>当前轮独立护甲耐久，归还对象池时清零，不计入生命或存档。</summary>
        public int ArmorHealth;
        /// <summary>背桶独立耐久；零表示尚未命中，卸桶转交地面桶并在回池清零。</summary>
        public int CarriedBarrelHealth;
        /// <summary>敌人造成的伤害值。</summary>
        public int Damage;
        /// <summary>敌人的移动速度。</summary>
        public float Speed;
        /// <summary>敌人的攻击距离；持械据点敌人保存在出生时读取的武器距离。</summary>
        public float AttackRange;
        /// <summary>敌人两次攻击之间的间隔。</summary>
        public float AttackInterval;
        /// <summary>敌人当前还需等待的攻击冷却时间。</summary>
        public float AttackCooldown;
        /// <summary>普通近战的配置前摇及当前剩余秒数，仅进入攻击距离后推进。</summary>
        public float MeleeWindupSeconds, MeleeWindupRemaining;
        /// <summary>敌人攻击命中后的收招剩余时间。</summary>
        public float MeleeRecoveryRemaining;
        /// <summary>本次近战已经开始等待，离开范围、受控或回池立即取消。</summary>
        public bool MeleeWindupActive;
        /// <summary>标记当前波次中的 Boss，只供常驻血条等表现读取，不参与伤害或行为判断。</summary>
        public bool IsBossPresentation;
        /// <summary>每次规则层接受攻击时递增；仅用于让表现层去重播放攻击动画。</summary>
        public int AttackSequence;
        /// <summary>本轮特殊敌人与独立Boss身份，不进入本局文件。</summary>
        public int ContentSpecialKind, ContentBossKind;
        /// <summary>固定出生序已赋值，重复绑定Boss不重复缩放生命。</summary>
        public bool ContentAssigned, ContentWarning, ContentEvolved;
        /// <summary>敌人的出生时间、最近受击时间和眩晕结束时间。</summary>
        public double ContentBornAt, ContentLastHitAt = -1, ContentStunUntil;
        /// <summary>技能预警锁定的方向及人偶已破坏阶段。</summary>
        public Vector2 ContentLockedDirection, ContentLockedTarget;
        public int ContentMannequinHits, ContentSkillCycle = -1, ContentTelegraphCycle = -1;
        /// <summary>本活动帧附近祭司提供的移动和攻击增益。</summary>
        public float ContentAllyBuff = 1;
        public string BossId;
        public ArcadeBossDefinition BossDefinition;
        public ArcadeBossPhase BossPhase;
        public float BossPhaseRemaining;
        public float BossSkillCooldown;
        public Vector2 BossChargeDirection;
        public bool BossImpactConsumed;
        /// <summary>Boss 射线攻击的剩余冷却时间；开始预警时锁定攻击方向。</summary>
        public float BossRayCooldown;

        /// <summary>归还规则对象池前清除身份与战斗状态，避免下一个实体继承旧值。</summary>
        public void Reset()
        {
            DockSeaEntry = default;OutsideEntry=default;
            StageEnemy=default;
            GuardPhase = DefenseGuardPhase.None;
            GuardHome = default;
            GuardRecoveryElapsed = 0f;
            GuardRecoveryStartHealth = 0;
            EvolutionBurnContactSeconds=0;
            FlameHitRemainingSeconds=0;LastDamageWasFlame=false;
            Id = 0;
            ConfigId = null;
            DefenseCarriedWeaponId = null;
            BlocksPurpleSkullDrop = false;
            AttackKind = default;
            Position = default;
            Health = 0;
            MaxHealth = 0;
            ArmorHealth = 0;CarriedBarrelHealth=0;
            Damage = 0;
            Speed = 0f;
            AttackRange = 0f;
            AttackInterval = 0f;
            AttackCooldown = 0f;
            MeleeWindupSeconds = MeleeWindupRemaining = 0f;
            MeleeRecoveryRemaining = 0f;
            MeleeWindupActive = false;
            IsBossPresentation = false;
            AttackSequence = 0;
            ContentSpecialKind = ContentBossKind = ContentMannequinHits = 0;
            ContentAssigned = ContentWarning = ContentEvolved = false;
            ContentBornAt = ContentStunUntil = 0;
            HerdImpact=default;
            ContentLastHitAt = -1;
            ContentSkillCycle = ContentTelegraphCycle = -1;
            ContentLockedDirection = ContentLockedTarget = default;
            ContentAllyBuff = 1;
            BossId = null;
            BossDefinition = default;
            BossPhase = ArcadeBossPhase.None;
            BossPhaseRemaining = 0f;
            BossSkillCooldown = 0f;
            BossChargeDirection = default;
            BossImpactConsumed = false;
            BossRayCooldown = 0f;
        }
    }

    /// <summary>街机投射物运行数据，负责保存投射物的位置、状态和命中信息。</summary>
    internal sealed class ArcadeProjectileRuntime
    {
        /// <summary>弹丸在本局中的编号。</summary>
        public int Id;
        /// <summary>弹丸生成时的武器等级和追踪目标；换枪后仍保持不变。</summary>
        public int WeaponPowerLevel,TrackingEnemyId;
        /// <summary>这轮齐射的编号、额外宽度和子榴弹标记；回收弹丸时清空。</summary>
        public int EvolutionVolleyId;
        public HashSet<int> EvolutionPushedEnemyIds;
        public float EvolutionHitRadius;
        public bool EvolutionClusterChild;
        /// <summary>紫射线发射时固定的反射余量，回池清零。</summary>
        public int RemainingReflections;
        /// <summary>追踪弹转速和寄生弹剩余减速秒数，由本弹的生成方固定。</summary>
        public float ContentTurnRate, ContentSlowSeconds;
        /// <summary>弹丸是否会伤害玩家。</summary>
        public bool Hostile;
        /// <summary>弹丸当前位置。</summary>
        public Vector2 Position;
        /// <summary>弹丸的飞行方向和速度。</summary>
        public Vector2 Velocity;
        /// <summary>弹丸命中时造成的伤害。</summary>
        public int Damage;
        /// <summary>弹丸还能存在的秒数。</summary>
        public float RemainingSeconds;
        /// <summary>弹丸的飞行方式。</summary>
        public global::ArcadeWeaponBehavior Behavior;
        /// <summary>用于选择弹丸外观的资源名称，不影响伤害、命中或飞行时间。</summary>
        public string ProjectileVisualResourceName;
        /// <summary>标记玩家武器发出的弹丸，用于显示对应的枪口效果。</summary>
        public bool FromPlayerWeapon;
        /// <summary>发射弹丸的武器编号，用于选择命中音效；弹丸飞行中保持不变。</summary>
        public string SourceWeaponId;
        /// <summary>生成时固定的开枪位置，只用于死亡表现距离，回池清零。</summary>
        public Vector2 SourcePosition;
        /// <summary>购买支援的稳定来源，普通武器和普通掉落为空。</summary>
        public string SupportInstanceId;
        /// <summary>这枚弹丸还能命中不同敌人的次数。</summary>
        public int RemainingHits;
        /// <summary>命中敌人或障碍时的爆炸半径，单位为竞技场米。</summary>
        public float ExplosionRadius;
        public readonly HashSet<int> HitEnemyIds = new HashSet<int>();

        public void Reset()
        {
            Id = 0;
            EvolutionPushedEnemyIds=null;EvolutionVolleyId=0;EvolutionHitRadius=0;EvolutionClusterChild=false;
            WeaponPowerLevel=TrackingEnemyId=RemainingReflections=0;
            ContentTurnRate = ContentSlowSeconds = 0;
            Hostile = false;
            Position = default;
            Velocity = default;
            Damage = 0;
            RemainingSeconds = 0f;
            Behavior = global::ArcadeWeaponBehavior.Direct;
            ProjectileVisualResourceName = null;
            FromPlayerWeapon = false;
            SourceWeaponId = null;
            SourcePosition = default;
            SupportInstanceId = null;
            RemainingHits = 0;
            ExplosionRadius = 0f;
            HitEnemyIds.Clear();
        }
    }

    /// <summary>街机掉落物运行数据，负责保存掉落物状态和拾取结算信息。</summary>
    internal sealed class ArcadeDropRuntime
    {
        /// <summary>标记地图空投的枪；送达前不能拾取，也不计算地面存留时间。</summary>
        public bool WeaponAirdrop;
        public float DeliveryRemainingSeconds;
        /// <summary>掉落物在本局中的编号。</summary>
        public int Id;
        public ArcadeDropDefinition Definition;
        /// <summary>掉落物在地图上的位置。</summary>
        public Vector2 Position;
        /// <summary>掉落物还能在地面停留的秒数；暂停时不减少，归零后移除。</summary>
        public float RemainingSeconds = 30f;

        public void Reset()
        {
            Id = 0;
            Definition = default;
            Position = default;
            WeaponAirdrop=false;DeliveryRemainingSeconds=0;
            RemainingSeconds = 30f;
        }
    }
}
