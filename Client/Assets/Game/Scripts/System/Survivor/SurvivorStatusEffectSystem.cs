using System;
using System.Collections.Generic;
using FirepowerLoop.Arcade;
using QFramework;

namespace Game
{
    /// <summary>向唯一战斗死亡事务提交周期状态伤害；接口不暴露敌人运行时对象。</summary>
    public interface ISurvivorStatusEffectDamageSink
    {
        void ApplyStatusEffectDamage(int targetId,int damage);
    }

    /// <summary>发射或光环触发时冻结的状态效果参数。</summary>
    public readonly struct SurvivorStatusEffectPayload
    {
        public readonly string EffectId;
        public readonly float DurationSeconds;
        public readonly float Magnitude;
        public readonly int StackCount;
        public SurvivorStatusEffectPayload(string effectId,float durationSeconds,float magnitude,int stackCount=1)
        {EffectId=effectId;DurationSeconds=durationSeconds;Magnitude=magnitude;StackCount=stackCount;}
    }

    /// <summary>效果系统投影给战斗与表现的只读值，不暴露内部状态对象。</summary>
    public readonly struct SurvivorStatusEffectSnapshot
    {
        public readonly int BaseMaxHealth,MaxHealth,HealthStacks,SpeedStacks,ShieldRemaining;
        public readonly float BaseSpeed,Speed,BurnRemaining,FrostRemaining,FrostSlowFraction;
        public readonly double BurnDamagePerSecond,BurnFraction;
        public SurvivorStatusEffectSnapshot(int baseHealth,int maxHealth,int healthStacks,int speedStacks,int shield,float baseSpeed,float speed,float burnRemaining,double burnDps,double burnFraction,float frostRemaining,float frostSlow)
        {BaseMaxHealth=baseHealth;MaxHealth=maxHealth;HealthStacks=healthStacks;SpeedStacks=speedStacks;ShieldRemaining=shield;BaseSpeed=baseSpeed;Speed=speed;BurnRemaining=burnRemaining;BurnDamagePerSecond=burnDps;BurnFraction=burnFraction;FrostRemaining=frostRemaining;FrostSlowFraction=frostSlow;}
    }

    /// <summary>独立持有幸存者状态和计时；由 SurvivorSystem 在既有帧阶段显式推进。</summary>
    public sealed class SurvivorStatusEffectSystem : AbstractSystem
    {
        private readonly Dictionary<string,SurvivorStatusEffectDefinition> definitions=new(StringComparer.Ordinal);
        private readonly Dictionary<int,TargetEffects> targets=new();
        private readonly List<int> targetIds=new();
        private readonly List<string> effectIds=new();
        private bool configured;
        internal bool IsConfigured=>configured;

        protected override void OnInit() { }
        protected override void OnDeinit()=>EndRun();

        /// <summary>只接受已经由配置入口完整校验的不可变定义。</summary>
        public void Configure(SurvivorConfiguration config)
        {
            if(config==null)throw new ArgumentNullException(nameof(config));
            EndRun();definitions.Clear();
            foreach(var definition in config.StatusEffects)definitions.Add(definition.Id,definition);
            configured=true;
        }

        /// <summary>开局重置实体状态与复用缓冲，定义表保留到下次配置。</summary>
        public void BeginRun()=>EndRun();

        /// <summary>停止或结束本局时释放状态，不保留可能复用的敌人编号。</summary>
        public void EndRun(){targets.Clear();targetIds.Clear();effectIds.Clear();}

        /// <summary>记录实体出生基础值，供后续加成投影与金币强度使用。</summary>
        public void TrackTarget(int targetId,int baseMaxHealth,float baseSpeed)
        {
            if(!configured||targetId<=0||baseMaxHealth<=0||float.IsNaN(baseSpeed)||float.IsInfinity(baseSpeed)||baseSpeed<0)return;
            if(!targets.ContainsKey(targetId))targets.Add(targetId,new TargetEffects(baseMaxHealth,baseSpeed));
        }

        /// <summary>按效果策略应用冻结载荷；状态拥有者不修改生命、速度或视图。</summary>
        public bool Apply(int targetId,SurvivorStatusEffectPayload payload,int baseMaxHealth,float baseSpeed)
        {
            if(!configured||targetId<=0||payload.StackCount<=0||float.IsNaN(payload.Magnitude)||float.IsInfinity(payload.Magnitude)||payload.Magnitude<=0||
                float.IsNaN(payload.DurationSeconds)||float.IsInfinity(payload.DurationSeconds)||payload.DurationSeconds<0||
                !definitions.TryGetValue(payload.EffectId??string.Empty,out var definition))return false;
            if((definition.DurationPolicy=="Refresh"&&payload.DurationSeconds<=0)||(definition.DurationPolicy=="Permanent"&&payload.DurationSeconds!=0))return false;
            TrackTarget(targetId,baseMaxHealth,baseSpeed);
            if(!targets.TryGetValue(targetId,out var target))return false;
            if(!target.Effects.TryGetValue(definition.Id,out var state))target.Effects.Add(definition.Id,state=new EffectState());
            switch(definition.StackPolicy)
            {
                case "RefreshStrongest":
                    if(state.Remaining<=0){state.Magnitude=0;state.Fraction=0;}
                    state.Remaining=payload.DurationSeconds;state.Magnitude=Math.Max(state.Magnitude,payload.Magnitude);
                    break;
                case "CappedStacks":
                    state.Stacks=(int)Math.Min(definition.MaxStacks,(long)state.Stacks+payload.StackCount);
                    state.Magnitude=Math.Max(state.Magnitude,payload.Magnitude);
                    break;
                case "CappedPool":
                    double value=state.Pool+(double)payload.Magnitude*payload.StackCount;
                    state.Pool=(int)Math.Min(definition.ValueCap,Math.Min(int.MaxValue,Math.Round(value,MidpointRounding.AwayFromZero)));
                    break;
                default:return false;
            }
            return true;
        }

        /// <summary>按敌人 ID 迭代，复用两份缓冲且不在逐帧状态扫描中分配数组。</summary>
        public void Tick(float deltaTime,ISurvivorStatusEffectDamageSink damageSink)
        {
            if(!configured||deltaTime<=0||float.IsNaN(deltaTime)||float.IsInfinity(deltaTime)||damageSink==null)return;
            targetIds.Clear();foreach(int id in targets.Keys)targetIds.Add(id);
            foreach(int targetId in targetIds)
            {
                if(!targets.TryGetValue(targetId,out var target))continue;
                effectIds.Clear();foreach(string effectId in target.Effects.Keys)effectIds.Add(effectId);
                foreach(string effectId in effectIds)
                {
                    if(!targets.TryGetValue(targetId,out var current)||!ReferenceEquals(current,target))break;
                    if(!target.Effects.TryGetValue(effectId,out var state)||!definitions.TryGetValue(effectId,out var definition))continue;
                    if(definition.Operation=="DamageOverTime"&&state.Remaining>0)
                    {
                        double elapsed=Math.Min(deltaTime,state.Remaining);state.Remaining=Math.Max(0,state.Remaining-elapsed);
                        state.Fraction+=elapsed*state.Magnitude;
                        int damage=(int)Math.Min(int.MaxValue,Math.Floor(state.Fraction+.000001));state.Fraction=Math.Max(0,state.Fraction-damage);
                        if(damage>0)damageSink.ApplyStatusEffectDamage(targetId,damage);
                        if(!targets.TryGetValue(targetId,out current)||!ReferenceEquals(current,target))break;
                    }
                    if(definition.Operation=="DamageOverTime"&&state.Remaining<=0)target.Effects.Remove(effectId);
                }
            }
        }

        /// <summary>按敌人实际移动阶段消耗减速时长并精确分段到期帧。</summary>
        public float MovementSeconds(int targetId,float deltaTime,float areaSlowFraction)
        {
            float areaSlow=Math.Max(0,Math.Min(1,areaSlowFraction));
            if(deltaTime<=0||!targets.TryGetValue(targetId,out var target))return deltaTime*(1-areaSlow);
            effectIds.Clear();foreach(string effectId in target.Effects.Keys)effectIds.Add(effectId);
            float remaining=deltaTime,movementSeconds=0;
            while(remaining>0)
            {
                float slice=remaining,strongestSlow=0;bool hasSlow=false;
                foreach(string effectId in effectIds)
                {
                    if(!target.Effects.TryGetValue(effectId,out var state)||!definitions.TryGetValue(effectId,out var definition)||definition.Operation!="MovementSlow"||state.Remaining<=0)continue;
                    hasSlow=true;strongestSlow=Math.Max(strongestSlow,state.Magnitude);slice=(float)Math.Min(slice,state.Remaining);
                }
                if(!hasSlow)return movementSeconds+remaining*(1-areaSlow);
                if(slice<=0)
                {
                    foreach(string effectId in effectIds)
                        if(target.Effects.TryGetValue(effectId,out var expired)&&definitions.TryGetValue(effectId,out var expiredDefinition)&&expiredDefinition.Operation=="MovementSlow"&&expired.Remaining<=0)target.Effects.Remove(effectId);
                    continue;
                }
                movementSeconds+=slice*(1-Math.Max(areaSlow,strongestSlow));remaining=Math.Max(0,remaining-slice);
                foreach(string effectId in effectIds)
                {
                    if(!target.Effects.TryGetValue(effectId,out var state)||!definitions.TryGetValue(effectId,out var definition)||definition.Operation!="MovementSlow"||state.Remaining<=0)continue;
                    state.Remaining=Math.Max(0,state.Remaining-slice);
                    if(state.Remaining<=0)target.Effects.Remove(effectId);
                }
            }
            return movementSeconds;
        }

        /// <summary>累计状态光环间隔，返回已到期的脉冲数；无效时间不会推进。</summary>
        public int AdvanceAuraPulse(int sourceId,float deltaTime,float intervalSeconds)
        {
            if(deltaTime<=0||intervalSeconds<=0||float.IsNaN(deltaTime)||float.IsInfinity(deltaTime)||float.IsNaN(intervalSeconds)||float.IsInfinity(intervalSeconds)||
                !targets.TryGetValue(sourceId,out var source))return 0;
            source.AuraElapsed+=deltaTime;
            if(source.AuraElapsed<intervalSeconds)return 0;
            double pulses=Math.Floor(source.AuraElapsed/intervalSeconds);source.AuraElapsed%=intervalSeconds;
            return (int)Math.Min(int.MaxValue,pulses);
        }

        /// <summary>复制语义化战斗快照；效果系统保留通用的定义 ID 与实例状态。</summary>
        public bool TryGetSnapshot(int targetId,out SurvivorStatusEffectSnapshot snapshot)
        {
            snapshot=default;
            if(!targets.TryGetValue(targetId,out var target))return false;
            int healthStacks=0,speedStacks=0,shield=0;float burnRemaining=0,frostRemaining=0,frostSlow=0;
            double burnDps=0,burnFraction=0,healthBonus=0,speedBonus=0;
            foreach(var pair in target.Effects)
            {
                if(!definitions.TryGetValue(pair.Key,out var definition))continue;
                var state=pair.Value;
                switch(definition.Operation)
                {
                    case "DamageOverTime":if(state.Remaining>0){burnRemaining=Math.Max(burnRemaining,(float)state.Remaining);burnDps+=state.Magnitude;burnFraction+=state.Fraction;}break;
                    case "MovementSlow":if(state.Remaining>0){frostRemaining=Math.Max(frostRemaining,(float)state.Remaining);frostSlow=Math.Max(frostSlow,state.Magnitude);}break;
                    case "MaxHealthPerStack":healthStacks=(int)Math.Min(int.MaxValue,(long)healthStacks+state.Stacks);healthBonus+=state.Stacks*(double)state.Magnitude;break;
                    case "MoveSpeedPerStack":speedStacks=(int)Math.Min(int.MaxValue,(long)speedStacks+state.Stacks);speedBonus+=state.Stacks*(double)state.Magnitude;break;
                    case "ShieldPool":shield=(int)Math.Min(int.MaxValue,(long)shield+state.Pool);break;
                }
            }
            int maxHealth=(int)Math.Min(int.MaxValue,Math.Round(target.BaseMaxHealth*(1d+healthBonus),MidpointRounding.AwayFromZero));
            float speed=(float)Math.Min(float.MaxValue,target.BaseSpeed*(1d+speedBonus));
            snapshot=new SurvivorStatusEffectSnapshot(target.BaseMaxHealth,maxHealth,healthStacks,speedStacks,shield,target.BaseSpeed,speed,burnRemaining,burnDps,burnFraction,frostRemaining,frostSlow);
            return true;
        }

        /// <summary>状态护盾先于敌人原生盾消费；破盾当次仍完整吸收。</summary>
        public bool TryAbsorbShield(int targetId,int damage,out SurvivorStatusEffectSnapshot snapshot)
        {
            snapshot=default;
            if(damage<=0||!TryGetSnapshot(targetId,out snapshot)||snapshot.ShieldRemaining<=0)return false;
            var target=targets[targetId];int remaining=damage;
            foreach(var pair in target.Effects)
            {
                if(!definitions.TryGetValue(pair.Key,out var definition)||definition.Operation!="ShieldPool"||pair.Value.Pool<=0)continue;
                int absorbed=Math.Min(pair.Value.Pool,remaining);pair.Value.Pool-=absorbed;remaining-=absorbed;if(remaining<=0)break;
            }
            return TryGetSnapshot(targetId,out snapshot);
        }

        /// <summary>读取强化后的永久增益所需的出生生命基值。</summary>
        public int BirthHealth(int targetId,int fallback)=>targets.TryGetValue(targetId,out var target)?target.BaseMaxHealth:fallback;

        /// <summary>目标正常死亡与特殊自毁均移除整个状态包。</summary>
        public void RemoveTarget(int targetId)=>targets.Remove(targetId);

        private sealed class TargetEffects
        {
            public readonly int BaseMaxHealth;
            public readonly float BaseSpeed;
            public readonly Dictionary<string,EffectState> Effects=new(StringComparer.Ordinal);
            public double AuraElapsed;
            public TargetEffects(int baseMaxHealth,float baseSpeed){BaseMaxHealth=baseMaxHealth;BaseSpeed=baseSpeed;}
        }

        private sealed class EffectState
        {
            public double Remaining,Fraction;
            public float Magnitude;
            public int Stacks,Pool;
        }
    }
}
