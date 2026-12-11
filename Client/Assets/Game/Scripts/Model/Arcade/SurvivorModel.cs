using System;
using QFramework;
using UnityEngine;
namespace Game
{
    /// <summary>独立幸存者状态通知；界面从模型读取当前快照。</summary>
    public readonly struct SurvivorChangedEvent { }
    /// <summary>实际生命损失后的瞬时HUD提示，首次同步、治疗和无敌均不发送。</summary>
    public readonly struct SurvivorPlayerHurtEvent { }

    /// <summary>幸存者展示快照，不向界面暴露可变规则状态。</summary>
    public readonly struct SurvivorHudSnapshot
    {
        public readonly bool Active, Paused, Finished;
        public readonly int Health, MaximumHealth, Level, Kills;
        public readonly long Experience, RequiredExperience, Score;
        public readonly double SurvivalSeconds;
        public SurvivorHudSnapshot(bool active, bool paused, SurvivorRunState state, int health, int maximumHealth, int kills, long score)
        {
            Active=active; Paused=paused; Finished=state?.Finished??false;
            Health=health; MaximumHealth=maximumHealth; Kills=kills; Score=score;
            Level=state?.Level??1;
            Experience=state?.Experience??0; RequiredExperience=state?.RequiredExperience??0;
            SurvivalSeconds=state?.ElapsedSeconds??0;
        }
    }

    /// <summary>幸存者局权威数据，与闯关保存模型完全隔离。</summary>
    public sealed class SurvivorModel : AbstractModel
    {
        /// <summary>规则状态仅由幸存者系统写入。</summary>
        internal SurvivorRunState State;
        /// <summary>菜单已验证选择和本局外观；Stop保留以支持重开。</summary>
        public int SelectedCharacter {get;internal set;}
        public int RunCharacter {get;internal set;}
        /// <summary>给既有 HUD 暴露的弹匣只读投影；权威值归 SurvivorMagazineModel。</summary>
        public int RifleAmmo {get;internal set;}
        public int RifleMagazineSize {get;internal set;}
        public float RifleReloadTimeRemaining {get;internal set;}
        public float RifleReloadProgress {get;internal set;}
        /// <summary>支援空袭的 HUD 冷却投影；权威状态由支援武器 Model 持有。</summary>
        internal float RocketCooldownRemaining,RocketCooldownDuration;
        public float SupportCooldownTimeRemaining(string kind) => kind=="RocketSupport" ? RocketCooldownRemaining : 0;
        public float SupportCooldownProgress(string kind) => kind=="RocketSupport" && RocketCooldownDuration>0
            ? UnityEngine.Mathf.Clamp01(1-RocketCooldownRemaining/RocketCooldownDuration) : 1;
        /// <summary>系统提交的燃烧弹冷却显示快照；HUD不自行推进时间。</summary>
        internal float MolotovCooldownRemaining, MolotovCooldownDuration;
        public float MolotovCooldownTimeRemaining => MolotovCooldownRemaining;
        /// <summary>冷却结束保持满圈，无目标等待时也可明确看到已就绪。</summary>
        public float MolotovCooldownProgress => MolotovCooldownRemaining<=0?1f:
            MolotovCooldownDuration>0?UnityEngine.Mathf.Clamp01(1-MolotovCooldownRemaining/MolotovCooldownDuration):0f;
        /// <summary>粘液瓶 HUD 投影；冷却权威状态由 SurvivorThrowableModel 持有。</summary>
        internal float SlimeBottleCooldownRemaining,SlimeBottleCooldownDuration;
        public float SlimeBottleCooldownTimeRemaining=>SlimeBottleCooldownRemaining;
        public float SlimeBottleCooldownProgress=>SlimeBottleCooldownRemaining<=0?1f:
            SlimeBottleCooldownDuration>0?UnityEngine.Mathf.Clamp01(1-SlimeBottleCooldownRemaining/SlimeBottleCooldownDuration):0f;
        /// <summary>界面展示值由系统事务提交。</summary>
        internal bool Active, Paused;
        internal int Health, MaximumHealth, Kills;
        /// <summary>供敌人和武器规则读取的权威玩家位置、朝向与受击保护计时。</summary>
        internal Vector2 PlayerPosition, PlayerFacing=Vector2.up;
        internal float HurtClock;
        internal long Score;
        /// <summary>本局已落盘金币与累计余额，不从旧积分兑换。</summary>
        internal long RunGold, GoldBalance;
        public long CollectedGold => RunGold;
        public long TotalGold => GoldBalance;
        /// <summary>结束结果内部保留，外部读取副本。</summary>
        internal SurvivorResultData Result;
        /// <summary>跨敌人、武器和掉落实体共用的本局编号序列。</summary>
        internal int EntitySequence { get; private set; }
        internal int CurrentEntityId=>EntitySequence;
        internal int NextEntityId()=>++EntitySequence;
        internal int NextEntityIdChecked()=>EntitySequence=checked(EntitySequence+1);
        internal void ResetEntityIds()=>EntitySequence=0;
        public SurvivorHudSnapshot Snapshot => new SurvivorHudSnapshot(Active,Paused,State,Health,MaximumHealth,Kills,Score);
        public SurvivorResultData ResultSnapshot => Result==null?null:new SurvivorResultData { RunId=Result.RunId,Score=Result.Score,Gold=Result.Gold,SurvivalSeconds=Result.SurvivalSeconds,Kills=Result.Kills,Level=Result.Level,Outcome=Result.Outcome };
        protected override void OnInit() { }
    }
}
