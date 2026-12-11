using QFramework;

namespace Game
{
    /// <summary>步枪弹匣权威状态；只有 SurvivorMagazineSystem 可以修改。</summary>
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
