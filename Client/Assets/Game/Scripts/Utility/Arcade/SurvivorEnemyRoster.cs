using System;
using System.Collections.Generic;
using System.Linq;
using FirepowerLoop.Arcade;
using UnityEngine;

namespace Game
{
    /// <summary>根据本局存活时间和配置权重，选择新生成的敌人种类。</summary>
    public sealed class SurvivorEnemyRoster
    {
        /// <summary>可供本局生成的敌人配置，顺序与配置表一致。</summary>
        public IReadOnlyList<SurvivorEnemyDefinition> Entries { get; }
        private SurvivorEnemyRoster(SurvivorEnemyDefinition[] entries) => Entries=Array.AsReadOnly(entries);

        /// <summary>读取并检查幸存者敌人配置；引用或数值无效时抛出异常。</summary>
        public static SurvivorEnemyRoster FromTables(global::Tables tables)
        {
            if(tables==null)throw new ArgumentNullException(nameof(tables));
            var rows=tables.TbSurvivorEnemy.DataList;
            if(rows.Count==0)throw new ArgumentException("幸存者敌池不能为空");
            var rowIds=rows.Select(x=>x.Id).ToHashSet(StringComparer.Ordinal);
            var abilityRows=tables.TbSurvivorEnemyAbility.DataList.ToDictionary(x=>x.Id,StringComparer.Ordinal);
            if(abilityRows.Keys.Any(x=>!rowIds.Contains(x)))throw new ArgumentException("敌人能力引用了不存在的敌池条目");
            var abilities=abilityRows.ToDictionary(x=>x.Key,x=>new SurvivorEnemyAbilityDefinition(x.Value.Kind,x.Value.TriggerRange,x.Value.WindupSeconds,
                x.Value.BlastRadius,x.Value.Damage,x.Value.ProjectileSpeed,x.Value.ProjectileLifetime,x.Value.ShieldDurability,
                x.Value.TurnDegreesPerSecond,x.Value.PulseIntervalSeconds,x.Value.Radius),StringComparer.Ordinal);
            var entries=rows.Select(r=>new SurvivorEnemyDefinition(r.Id,r.EnemyId,r.UnlockSeconds,r.PhaseSeconds,r.PhaseWeights,
                r.HealthMultiplier,r.DamageMultiplier,r.SpeedMultiplier,new Vector3(r.ScaleX,r.ScaleY,r.ScaleZ),r.AttackCooldownSeconds,
                abilities.TryGetValue(r.Id,out var ability)?ability:null)).ToArray();
            if(entries.Select(e=>e.Id).Distinct().Count()!=entries.Length ||
                entries.Any(e=>tables.TbEnemy.GetOrDefault(e.EnemyId)==null) ||
                !entries.Any(e=>e.UnlockSeconds==0))
                throw new ArgumentException("幸存者敌池需要有效敌人引用、唯一身份和开局普通敌人");
            var first=entries[0];
            if(entries.Any(e=>e.PhaseSeconds!=first.PhaseSeconds||e.PhaseWeights.Count!=first.PhaseWeights.Count))
                throw new ArgumentException("幸存者敌池分档间隔及档数必须一致");
            for(int phase=0;phase<first.PhaseWeights.Count;phase++)
            {
                double age=(double)phase*first.PhaseSeconds;
                if(entries.Sum(e=>(long)e.PhaseWeights[phase])!=100||entries.Any(e=>e.UnlockSeconds>age&&e.PhaseWeights[phase]>0))
                    throw new ArgumentException("幸存者每档比例必须合计100，未解锁敌人比例必须为0");
            }
            return new SurvivorEnemyRoster(entries);
        }

        /// <summary>按当前存活时间和随机数选择一种新敌人，不影响场上已有敌人。</summary>
        public SurvivorEnemyDefinition Select(double elapsedSeconds,float random01)
        {
            if(double.IsNaN(elapsedSeconds)||double.IsInfinity(elapsedSeconds)||elapsedSeconds<0 ||
                float.IsNaN(random01)||random01<0||random01>=1)
                throw new ArgumentOutOfRangeException(nameof(elapsedSeconds),"敌池时间或随机数无效");
            var eligible=Entries.Where(e=>e.WeightAt(elapsedSeconds)>0).ToArray();
            double roll=random01*eligible.Sum(e=>(double)e.WeightAt(elapsedSeconds));
            foreach(var entry in eligible){int weight=entry.WeightAt(elapsedSeconds);if(roll<weight)return entry;roll-=weight;}
            return eligible[eligible.Length-1];
        }
    }

    /// <summary>记录幸存者模式中某种敌人的解锁时间、生成权重和属性倍率。</summary>
    public sealed class SurvivorEnemyDefinition
    {
        /// <summary>敌池配置编号和对应的通用敌人编号。</summary>
        public string Id { get; }
        public string EnemyId { get; }
        /// <summary>存活到该秒数后，这种敌人才可能生成。</summary>
        public float UnlockSeconds { get; }
        /// <summary>每个时间档的长度和敌人生成权重；创建后不允许外部修改。</summary>
        public float PhaseSeconds { get; }
        public IReadOnlyList<int> PhaseWeights { get; }
        /// <summary>生成敌人时使用的生命、伤害和速度倍率。</summary>
        public float HealthMultiplier { get; }
        public float DamageMultiplier { get; }
        public float SpeedMultiplier { get; }
        /// <summary>幸存者模式使用的敌人模型缩放；水平占地按 X、Z 中较大值计算。</summary>
        public Vector3 VisualScale { get; }
        public float BodyRadiusMultiplier => Mathf.Max(VisualScale.x,VisualScale.z);
        /// <summary>敌人攻击命中后再次攻击前需要等待的时间。</summary>
        public float AttackCooldownSeconds { get; }
        /// <summary>该敌人在幸存者模式中使用的特殊能力；没有特殊能力时为空。</summary>
        public SurvivorEnemyAbilityDefinition Ability { get; }
        public string SpecialKind => Ability?.Kind??string.Empty;
        public float TriggerRange => Ability?.TriggerRange??0;
        public float WindupSeconds => Ability?.WindupSeconds??0;
        public float BlastRadius => Ability?.BlastRadius??0;
        public int SpecialDamage => Ability?.Damage??0;
        public float ProjectileSpeed => Ability?.ProjectileSpeed??0;
        public float ProjectileLifetime => Ability?.ProjectileLifetime??0;
        /// <summary>敌人盾牌可承受的伤害总量。</summary>
        public int ShieldDurability => Ability?.ShieldDurability??0;
        public float TurnDegreesPerSecond => Ability?.TurnDegreesPerSecond??0;
        /// <summary>特殊效果光环的触发间隔和作用范围。</summary>
        public float EnchantIntervalSeconds => Ability?.PulseIntervalSeconds??0;
        public float EnchantRadius => Ability?.Radius??0;
        /// <summary>创建敌人配置；无效数值或缺少时间档权重时抛出异常。</summary>
        public SurvivorEnemyDefinition(string id,string enemyId,float unlock,float phaseSeconds,int[] phaseWeights,float health,float damage,float speed,Vector3 scale,float cooldown,string specialKind="",float triggerRange=0,float windup=0,float blastRadius=0,int specialDamage=0,float projectileSpeed=0,float projectileLifetime=0,int shieldDurability=0,float turnDegrees=0,float enchantInterval=0,float enchantRadius=0)
            :this(id,enemyId,unlock,phaseSeconds,phaseWeights,health,damage,speed,scale,cooldown,
                string.IsNullOrEmpty(specialKind)?null:new SurvivorEnemyAbilityDefinition(specialKind,triggerRange,windup,blastRadius,specialDamage,
                    projectileSpeed,projectileLifetime,shieldDurability,turnDegrees,enchantInterval,enchantRadius)) { }

        /// <summary>创建敌人配置，并单独传入它的特殊能力参数。</summary>
        public SurvivorEnemyDefinition(string id,string enemyId,float unlock,float phaseSeconds,int[] phaseWeights,float health,float damage,float speed,Vector3 scale,float cooldown,SurvivorEnemyAbilityDefinition ability)
        {
            if(string.IsNullOrWhiteSpace(id)||string.IsNullOrWhiteSpace(enemyId)||phaseWeights==null||phaseWeights.Length==0||phaseWeights.Any(w=>w<0||w>100)||
                new[]{unlock,phaseSeconds,health,damage,speed,scale.x,scale.y,scale.z,cooldown}.Any(x=>float.IsNaN(x)||float.IsInfinity(x)) ||
                unlock<0||phaseSeconds<=0||health<=0||damage<=0||speed<=0||scale.x<=0||scale.y<=0||scale.z<=0||cooldown<=0)
                throw new ArgumentException("幸存者敌池参数无效");
            Ability=ability;
            Id=id;EnemyId=enemyId;UnlockSeconds=unlock;PhaseSeconds=phaseSeconds;PhaseWeights=Array.AsReadOnly((int[])phaseWeights.Clone());HealthMultiplier=health;
            DamageMultiplier=damage;SpeedMultiplier=speed;VisualScale=scale;AttackCooldownSeconds=cooldown;
        }
        /// <summary>返回当前时间档的生成权重；未解锁或权重为零时不会生成。</summary>
        internal int WeightAt(double seconds)
            =>seconds<UnlockSeconds?0:PhaseWeights[(int)Math.Min(PhaseWeights.Count-1,seconds/PhaseSeconds)];
    }
}
