namespace Game
{
    /// <summary>
    /// 单位加入当前对局时发送，包含单位的基本信息和位置。
    /// </summary>
    public readonly struct UnitAddedEvent
    {
        public UnitAddedEvent(UnitSnapshot snapshot) { Snapshot = snapshot; }
        public UnitSnapshot Snapshot { get; }
    }

    /// <summary>
    /// 单位的位置、朝向或启用状态变化时发送。
    /// </summary>
    public readonly struct UnitChangedEvent
    {
        public UnitChangedEvent(UnitSnapshot previous, UnitSnapshot current, UnitChangeMask changeMask)
        {
            Previous = previous;
            Current = current;
            ChangeMask = changeMask;
        }

        public UnitSnapshot Previous { get; }
        public UnitSnapshot Current { get; }
        public UnitChangeMask ChangeMask { get; }
    }

    /// <summary>
    /// 单位离开当前对局时发送。
    /// </summary>
    public readonly struct UnitRemovedEvent
    {
        public UnitRemovedEvent(UnitSnapshot snapshot, UnitRemovedReason reason)
        {
            Snapshot = snapshot;
            Reason = reason;
        }

        public UnitSnapshot Snapshot { get; }
        public UnitRemovedReason Reason { get; }
    }
}
