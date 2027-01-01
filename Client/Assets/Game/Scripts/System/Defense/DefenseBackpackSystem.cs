using QFramework;

namespace Game
{
    /// <summary>管理据点防守本局内的备用武器格。</summary>
    public sealed class DefenseBackpackSystem : AbstractSystem
    {
        private DefenseBackpackModel Model => this.GetModel<DefenseBackpackModel>();
        internal int Capacity => Model.Slots.Length;
        internal bool HasRoom => System.Array.IndexOf(Model.Slots, null) >= 0;

        protected override void OnInit() { }
        protected override void OnDeinit() => Stop();

        internal void Begin(int capacity) => Model.Reset(capacity);
        internal void Stop() => Model.Reset(0);

        internal string WeaponInSlot(int slot) => InstanceInSlot(slot)?.Id;
        internal DefenseWeaponInstance InstanceInSlot(int slot) => IsValidSlot(slot) ? Model.Slots[slot] : null;

        /// <summary>将武器放入第一个空格，背包满时拒绝入包。</summary>
        internal bool TryAdd(DefenseWeaponInstance weapon)
        {
            if (weapon == null) return false;
            int slot = System.Array.IndexOf(Model.Slots, null);
            if (slot < 0) return false;
            Model.Slots[slot] = weapon;
            return true;
        }

        /// <summary>移动或交换背包中的两格，空源格不提交操作。</summary>
        internal bool TryMove(int source, int destination)
        {
            if (source == destination || WeaponInSlot(source) == null || !IsValidSlot(destination))
                return false;

            (Model.Slots[source], Model.Slots[destination]) = (Model.Slots[destination], Model.Slots[source]);
            return true;
        }

        /// <summary>将指定格交换成交付后的武器，传空表示该格腾出。</summary>
        internal void ReplaceWeapon(int slot, DefenseWeaponInstance weapon) => Model.Slots[slot] = weapon;

        private bool IsValidSlot(int slot) => slot >= 0 && slot < Capacity;
    }
}
