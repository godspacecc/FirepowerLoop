using System.Collections.Generic;
using QFramework;

namespace Game
{
    /// <summary>按本局时间发布任务，累计击败事件并在完成时发奖。</summary>
    public sealed class RunMissionSystem : AbstractSystem
    {
        private RunMissionModel Model => this.GetModel<RunMissionModel>();
        internal IReadOnlyList<RunMissionSnapshot> Missions => Model.Missions;

        protected override void OnInit() { }

        /// <summary>以当前对局配置重新建立任务状态。</summary>
        internal void Begin(IReadOnlyList<RunMissionDefinition> definitions)
        {
            Stop();
            foreach (var definition in definitions)
                Model.Missions.Add(new RunMissionSnapshot(definition));
        }

        /// <summary>由据点对局提供有效的活动时间。</summary>
        internal void Tick(float seconds)
        {
            if (Model.Missions.Count == 0) return;
            Model.ElapsedSeconds += seconds;
            bool changed = false;
            for (int index = 0; index < Model.Missions.Count; index++)
            {
                var mission = Model.Missions[index];
                if (mission.Published || mission.Definition.PublishSeconds > Model.ElapsedSeconds) continue;
                Model.Missions[index] = new RunMissionSnapshot(mission.Definition, published: true);
                changed = true;
            }
            if (changed) this.SendEvent<RunMissionsChangedEvent>();
        }

        /// <summary>每个敌人只累计一次。发布前的击败也记入去重集合。</summary>
        internal void RecordEnemyDefeated(int enemyId, System.Action<int> awardMaterials)
        {
            if (Model.Missions.Count == 0 || !Model.DefeatedEnemies.Add(enemyId)) return;
            bool changed = false;
            for (int index = 0; index < Model.Missions.Count; index++)
            {
                var mission = Model.Missions[index];
                if (!mission.Published || mission.Completed) continue;
                var updated = new RunMissionSnapshot(mission.Definition, published: true, progress: mission.Progress + 1);
                Model.Missions[index] = updated;
                if (updated.Completed) awardMaterials(updated.Definition.RewardMaterials);
                changed = true;
            }
            if (changed) this.SendEvent<RunMissionsChangedEvent>();
        }

        /// <summary>退场时收回所有任务和去重状态。</summary>
        internal void Stop()
        {
            bool hasMissions = Model.Missions.Count > 0;
            Model.Missions.Clear();
            Model.DefeatedEnemies.Clear();
            Model.ElapsedSeconds = 0f;
            if (hasMissions) this.SendEvent<RunMissionsChangedEvent>();
        }
    }
}
