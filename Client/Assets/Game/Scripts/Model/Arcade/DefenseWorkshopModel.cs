using QFramework;

namespace Game
{
    /// <summary>主据点工坊正在研究的武器及剩余时间。</summary>
    public sealed class DefenseWorkshopModel : AbstractModel
    {
        internal string WeaponId;
        internal float RemainingSeconds;

        protected override void OnInit() { }

        internal void Clear()
        {
            WeaponId = null;
            RemainingSeconds = 0f;
        }
    }
}
