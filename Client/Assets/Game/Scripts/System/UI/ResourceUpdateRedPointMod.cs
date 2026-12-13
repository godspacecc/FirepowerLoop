using QFramework;

namespace Game
{
    /// <summary>
    /// 监听资源和安装包更新状态；发现有更新时点亮开始界面的红点。
    /// </summary>
    public sealed class ResourceUpdateRedPointMod : RedPointMod
    {
        /// <summary>当前资源和安装包更新状态。</summary>
        private ResourceUpdateModel model;

        /// <summary>创建开始界面资源更新红点模块。</summary>
        public ResourceUpdateRedPointMod() : base(RedPointIds.StartResourceUpdate)
        {
        }

        /// <summary>开始监听更新状态变化。</summary>
        protected override void OnAttach()
        {
            model = this.GetModel<ResourceUpdateModel>();
            Track(this.RegisterEvent<ResourceUpdateChangedEvent>(_ => NotifyChange()));
        }

        /// <summary>停止引用更新状态。</summary>
        protected override void OnDetach()
        {
            model = null;
        }

        /// <summary>有已知更新时点亮开始界面红点。</summary>
        protected override bool OnCheckActive()
        {
            return model != null && model.HasKnownUpdate;
        }

        /// <summary>有已知更新时返回一个红点计数。</summary>
        protected override int OnGetCount()
        {
            return OnCheckActive() ? 1 : 0;
        }
    }
}
