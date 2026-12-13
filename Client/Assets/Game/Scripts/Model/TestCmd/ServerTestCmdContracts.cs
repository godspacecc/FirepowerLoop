using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Game
{
    /// <summary>获取服务器测试指令目录后的状态。</summary>
    public enum ServerTestCmdCatalogStatus
    {
        /// <summary>已成功获取并校验目录。</summary>
        Available,
        /// <summary>请求目录时客户端未连接服务器。</summary>
        NotConnected,
        /// <summary>目录获取失败或返回内容无效。</summary>
        Unavailable,
        /// <summary>目录请求已取消。</summary>
        Canceled,
    }

    /// <summary>服务端测试指令分类快照，负责保存一个分类的信息。</summary>
    public sealed class ServerTestCmdCategorySnapshot
    {
        public ServerTestCmdCategorySnapshot(string id, int order, string labelText)
        { Id = id ?? string.Empty; Order = order; LabelText = labelText ?? string.Empty; }
        public string Id { get; }
        public int Order { get; }
        public string LabelText { get; }
    }

    /// <summary>服务端测试指令条目快照，负责保存一条指令的信息。</summary>
    public sealed class ServerTestCmdEntrySnapshot
    {
        public ServerTestCmdEntrySnapshot(string id, string categoryId, int order, string labelText, string commandTemplate,
            string descriptionText, string usageText, string exampleText)
        {
            Id = id ?? string.Empty; CategoryId = categoryId ?? string.Empty; Order = order; LabelText = labelText ?? string.Empty;
            CommandTemplate = commandTemplate ?? string.Empty; DescriptionText = descriptionText ?? string.Empty;
            UsageText = usageText ?? string.Empty; ExampleText = exampleText ?? string.Empty;
        }
        public string Id { get; }
        public string CategoryId { get; }
        public int Order { get; }
        public string LabelText { get; }
        public string CommandTemplate { get; }
        public string DescriptionText { get; }
        public string UsageText { get; }
        public string ExampleText { get; }
    }

    /// <summary>服务端测试指令目录快照，负责保存分类和指令列表。</summary>
    public sealed class ServerTestCmdCatalogSnapshot
    {
        public ServerTestCmdCatalogSnapshot(ServerTestCmdCatalogStatus status, string statusText,
            IEnumerable<ServerTestCmdCategorySnapshot> categories = null, IEnumerable<ServerTestCmdEntrySnapshot> entries = null)
        {
            Status = status; StatusText = statusText ?? string.Empty;
            Categories = new ReadOnlyCollection<ServerTestCmdCategorySnapshot>(new List<ServerTestCmdCategorySnapshot>(categories ?? Array.Empty<ServerTestCmdCategorySnapshot>()));
            Entries = new ReadOnlyCollection<ServerTestCmdEntrySnapshot>(new List<ServerTestCmdEntrySnapshot>(entries ?? Array.Empty<ServerTestCmdEntrySnapshot>()));
        }
        public ServerTestCmdCatalogStatus Status { get; }
        public string StatusText { get; }
        public IReadOnlyList<ServerTestCmdCategorySnapshot> Categories { get; }
        public IReadOnlyList<ServerTestCmdEntrySnapshot> Entries { get; }
    }
}
