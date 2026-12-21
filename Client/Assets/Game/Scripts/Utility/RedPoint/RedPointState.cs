namespace Game
{
    /// <summary>
    /// 表示红点节点的不可变显示状态，包含是否点亮和聚合计数。
    /// </summary>
    public readonly struct RedPointState
    {
        /// <summary>创建红点节点的显示状态。</summary>
        /// <param name="id">红点节点标识。</param>
        /// <param name="active">红点是否点亮。</param>
        /// <param name="count">红点汇总的数量。</param>
        public RedPointState(string id, bool active, int count)
        {
            Id = id ?? string.Empty;
            Active = active;
            Count = count < 0 ? 0 : count;
        }

        /// <summary>红点节点标识。</summary>
        public string Id { get; }
        /// <summary>红点是否点亮。</summary>
        public bool Active { get; }
        /// <summary>红点汇总的数量。</summary>
        public int Count { get; }
    }

    /// <summary>
    /// 红点状态变化通知，携带变更后的不可变节点状态。
    /// </summary>
    public readonly struct RedPointChangedEvent
    {
        /// <summary>创建红点状态变化通知。</summary>
        /// <param name="id">发生变化的红点节点标识。</param>
        /// <param name="active">红点当前是否点亮。</param>
        /// <param name="count">红点当前汇总的数量。</param>
        public RedPointChangedEvent(string id, bool active, int count)
        {
            Id = id ?? string.Empty;
            Active = active;
            Count = count < 0 ? 0 : count;
        }

        /// <summary>发生变化的红点节点标识。</summary>
        public string Id { get; }
        /// <summary>红点当前是否点亮。</summary>
        public bool Active { get; }
        /// <summary>红点当前汇总的数量。</summary>
        public int Count { get; }
    }
}
