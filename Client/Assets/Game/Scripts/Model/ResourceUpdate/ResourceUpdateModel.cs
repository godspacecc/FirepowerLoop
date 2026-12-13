using QFramework;

namespace Game
{
    /// <summary>资源更新模型，负责保存资源检查结果供开始界面读取。</summary>
    public sealed class ResourceUpdateModel : AbstractModel
    {
        public BindableProperty<ResourceUpdateSnapshot> Snapshot { get; } =
            new BindableProperty<ResourceUpdateSnapshot>(ResourceUpdateSnapshot.NotChecked);

        /// <summary>最近一次成功检查发现的资源更新。</summary>
        public bool ResourceUpdateAvailable { get; internal set; }
        public bool ApkUpdateAvailable { get; internal set; }
        public bool WindowsUpdateAvailable { get; internal set; }
        /// <summary>检查还没完成或部分检查失败时，暂时保留之前的更新提示。</summary>
        public bool PendingKnownUpdate { get; internal set; }

        /// <summary>只要仍有可能更新，就显示开始界面的红点。</summary>
        public bool HasKnownUpdate => ResourceUpdateAvailable || ApkUpdateAvailable || WindowsUpdateAvailable || PendingKnownUpdate;

        protected override void OnInit()
        {
        }
    }
}
