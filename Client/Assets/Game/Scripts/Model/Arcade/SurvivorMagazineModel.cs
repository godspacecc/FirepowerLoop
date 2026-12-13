using QFramework;

namespace Game
{
    /// <summary>幸存者弹匣模型，负责保存步枪弹匣状态。</summary>
    public sealed class SurvivorMagazineModel : AbstractModel
    {
        internal int Rounds, Capacity;
        internal float ReloadRemaining, ReloadDuration;

        /// <summary>停止或重开时清除弹量与换弹事务。</summary>
        internal void Clear()
        {
            Rounds=Capacity=0;
            ReloadRemaining=ReloadDuration=0;
        }

        protected override void OnInit() { }
    }
}
