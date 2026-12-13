namespace ET
{
    /// <summary>选择实体邮箱处理消息的方式。</summary>
    /// <summary>选择实体邮箱处理消息的方式。</summary>
    public enum MailBoxType
    {
        /// <summary>按接收顺序逐条处理消息。</summary>
        OrderedMessage = 1,
        /// <summary>允许不按接收顺序处理消息。</summary>
        UnOrderedMessage,
        /// <summary>处理网关 Session 收到的客户端消息。</summary>
        GateSession,
    }
}
