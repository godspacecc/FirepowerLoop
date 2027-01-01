using QFramework;

namespace Game
{
    /// <summary>本局工坊正在研究的武器、工坊实例及剩余时间。</summary>
    public sealed class DefenseWorkshopModel : AbstractModel
    {
        internal string WeaponId;
        internal string FacilityInstanceId;
        internal float RemainingSeconds;

        protected override void OnInit() { }

        internal void Clear()
        {
            WeaponId = null;
            FacilityInstanceId = null;
            RemainingSeconds = 0f;
        }
    }
}
