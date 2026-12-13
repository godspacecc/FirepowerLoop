using QFramework;

namespace Game
{
    /// <summary>幸存者弹匣模型，负责保存步枪弹匣状态。</summary>
    public sealed class SurvivorMagazineModel : AbstractModel
    {
        internal int Rounds, Capacity;
        internal float ReloadRemaining, ReloadDuration;

        /// <summary>停止或重开时清空弹药并取消换弹。</summary>
        internal void Clear()
        {
            Rounds=Capacity=0;
            ReloadRemaining=ReloadDuration=0;
        }

        protected override void OnInit() { }
    }
}
