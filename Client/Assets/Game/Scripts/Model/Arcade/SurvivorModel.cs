using System;
using QFramework;
using UnityEngine;
namespace Game
{
    /// <summary>幸存者对局状态发生变化时发出的通知。</summary>
    public readonly struct SurvivorChangedEvent { }
    /// <summary>供界面显示的幸存者对局数据。</summary>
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

    /// <summary>幸存者对局模型，负责保存本局对局数据。</summary>
    public sealed class SurvivorModel : AbstractModel
    {
        /// <summary>本局规则状态由幸存者系统维护。</summary>
        internal SurvivorRunState State;
        /// <summary>玩家在开始界面选择的角色编号。</summary>
        public int SelectedCharacter {get;internal set;}
        /// <summary>当前对局使用的角色编号；对局结束后保留，方便重新开始。</summary>
        public int RunCharacter {get;internal set;}
        /// <summary>供现有界面显示的弹匣状态；弹药数据由弹匣模型维护。</summary>
        public int RifleAmmo {get;internal set;}
        public int RifleMagazineSize {get;internal set;}
        public float RifleReloadTimeRemaining {get;internal set;}
        public float RifleReloadProgress {get;internal set;}
        /// <summary>供界面显示的空袭冷却时间；冷却状态由支援武器模型维护。</summary>
        internal float RocketCooldownRemaining,RocketCooldownDuration;
        public float SupportCooldownTimeRemaining(string kind) => kind=="RocketSupport" ? RocketCooldownRemaining : 0;
        public float SupportCooldownProgress(string kind) => kind=="RocketSupport" && RocketCooldownDuration>0
            ? UnityEngine.Mathf.Clamp01(1-RocketCooldownRemaining/RocketCooldownDuration) : 1;
        /// <summary>供界面显示的燃烧瓶冷却时间；界面不会自行减少冷却。</summary>
        internal float MolotovCooldownRemaining, MolotovCooldownDuration;
        public float MolotovCooldownTimeRemaining => MolotovCooldownRemaining;
        /// <summary>冷却结束后进度显示为完成，让玩家能看出技能已就绪。</summary>
        public float MolotovCooldownProgress => MolotovCooldownRemaining<=0?1f:
            MolotovCooldownDuration>0?UnityEngine.Mathf.Clamp01(1-MolotovCooldownRemaining/MolotovCooldownDuration):0f;
        /// <summary>供界面显示的粘液瓶冷却时间；冷却状态由投掷物模型维护。</summary>
        internal float SlimeBottleCooldownRemaining,SlimeBottleCooldownDuration;
        public float SlimeBottleCooldownTimeRemaining=>SlimeBottleCooldownRemaining;
        public float SlimeBottleCooldownProgress=>SlimeBottleCooldownRemaining<=0?1f:
            SlimeBottleCooldownDuration>0?UnityEngine.Mathf.Clamp01(1-SlimeBottleCooldownRemaining/SlimeBottleCooldownDuration):0f;
        /// <summary>当前对局是否开始或暂停，供界面显示。</summary>
        internal bool Active, Paused;
        internal int Kills;
        internal long Score;
        /// <summary>本局已落盘金币与累计余额，不从旧积分兑换。</summary>
        internal long RunGold, GoldBalance;
        public long CollectedGold => RunGold;
        public long TotalGold => GoldBalance;
        /// <summary>保存本局结束结果；外部读取时会得到副本。</summary>
        internal SurvivorResultData Result;
        /// <summary>本局敌人、武器和掉落物共用的编号序列。</summary>
        internal int EntitySequence { get; private set; }
        internal int CurrentEntityId=>EntitySequence;
        internal int NextEntityId()=>++EntitySequence;
        internal int NextEntityIdChecked()=>EntitySequence=checked(EntitySequence+1);
        internal void ResetEntityIds()=>EntitySequence=0;
        /// <summary>将后续对象编号推进到已恢复对象之后。</summary>
        internal void ReserveEntityId(int id) => EntitySequence = System.Math.Max(EntitySequence, id);
        public SurvivorResultData ResultSnapshot => Result==null?null:new SurvivorResultData { RunId=Result.RunId,Score=Result.Score,Gold=Result.Gold,SurvivalSeconds=Result.SurvivalSeconds,Kills=Result.Kills,Level=Result.Level,Outcome=Result.Outcome };
        protected override void OnInit() { }
    }
}
