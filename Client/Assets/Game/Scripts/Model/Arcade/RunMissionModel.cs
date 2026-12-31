using System.Collections.Generic;
using QFramework;

namespace Game
{
    /// <summary>本局任务及已经上报过的敌人身份。</summary>
    public sealed class RunMissionModel : AbstractModel
    {
        internal readonly List<RunMissionSnapshot> Missions = new();
        internal readonly HashSet<int> DefeatedEnemies = new();
        internal float ElapsedSeconds;

        protected override void OnInit() { }
    }

    /// <summary>局内任务的配置，只在对局创建时载入。</summary>
    internal readonly struct RunMissionDefinition
    {
        internal const string EnemyDefeated = "EnemyDefeated";
        internal readonly string Id, TitleKey, ObjectiveKey;
        internal readonly int PublishSeconds, TargetCount, RewardMaterials;

        internal RunMissionDefinition(string id, string titleKey, string objectiveKey, int publishSeconds,
            int targetCount, int rewardMaterials)
        {
            Id = id;
            TitleKey = titleKey;
            ObjectiveKey = objectiveKey;
            PublishSeconds = publishSeconds;
            TargetCount = targetCount;
            RewardMaterials = rewardMaterials;
        }
    }

    /// <summary>提供给 HUD 与详情界面的只读任务状态。</summary>
    internal readonly struct RunMissionSnapshot
    {
        internal readonly RunMissionDefinition Definition;
        internal readonly bool Published;
        internal readonly int Progress;
        internal bool Completed => Published && Progress == Definition.TargetCount;

        internal RunMissionSnapshot(RunMissionDefinition definition, bool published = false, int progress = 0)
        {
            Definition = definition;
            Published = published;
            Progress = progress;
        }
    }

    /// <summary>任务的显示内容发生变化时通知当前界面。</summary>
    internal readonly struct RunMissionsChangedEvent { }
}
