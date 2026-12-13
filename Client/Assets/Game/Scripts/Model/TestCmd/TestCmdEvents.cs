namespace Game
{
    /// <summary>测试角色外观发生变化的通知；接收者从模型读取当前外观编号。</summary>
    public readonly struct PlayerTestAppearanceChangedEvent { }
    public readonly struct UnitHealthBarVisibilityChangedEvent
    {
        public UnitHealthBarVisibilityChangedEvent(bool visible)
        {
            Visible = visible;
        }

        public bool Visible { get; }
    }
}
