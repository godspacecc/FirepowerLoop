using System;
using FirepowerLoop.Arcade;
using QFramework;

namespace Game
{
    /// <summary>步枪开始换弹或实际装入弹药后发出的通知。</summary>
    internal readonly struct SurvivorRifleReloadEvent
    {
        internal SurvivorRifleReloadEvent(bool completed) => Completed = completed;

        /// <summary>为真表示弹药已入匣，为假表示刚开始换弹。</summary>
        internal bool Completed { get; }
    }

    /// <summary>弹匣管理，负责维护弹药容量、消耗弹药和处理装填。</summary>
    public sealed class SurvivorMagazineSystem : AbstractSystem
    {
        private SurvivorConfiguration config;
        private SurvivorMagazineModel Model=>this.GetModel<SurvivorMagazineModel>();
        private SurvivorWeaponUpgradeSystem Upgrades=>this.GetSystem<SurvivorWeaponUpgradeSystem>();

        /// <summary>读取当前弹药数量；实际开火时由武器系统扣除弹药。</summary>
        public int Rounds=>Model.Rounds;
        public int Capacity=>Model.Capacity;
        public float ReloadTimeRemaining=>Model.ReloadRemaining;
        public float ReloadDuration=>Model.ReloadDuration;
        public bool IsReloading=>Model.ReloadRemaining>0;
        public bool CanFire=>Model.ReloadRemaining<=0&&Model.Rounds>0;
        /// <summary>有限备弹耗尽时不能继续装填。</summary>
        private bool HasReloadAmmo => Model.ReserveCapacity == 0 || Model.ReserveRounds > 0;
        /// <summary>据点补给仅用于启用有限备弹且确实缺弹的对局。</summary>
        internal bool CanRefill => Model.ReserveCapacity > 0 && Model.Capacity > 0 &&
            (Model.Rounds < Model.Capacity || Model.ReserveRounds < Model.ReserveCapacity);
        /// <summary>本局弹匣有空位且当前可以开始换弹。</summary>
        internal bool CanStartReload => config != null && Model.Capacity > 0 &&
            Model.Rounds < Model.Capacity && !IsReloading && HasReloadAmmo;

        protected override void OnInit() { }
        protected override void OnDeinit()=>Stop();

        /// <summary>绑定已经完成校验的本局弹匣与强化配置。</summary>
        public void Configure(SurvivorConfiguration survivorConfiguration)
            =>config=survivorConfiguration??throw new ArgumentNullException(nameof(survivorConfiguration));

        /// <summary>新局装满基础弹匣，启用有限备弹时同时装满备弹。</summary>
        public void BeginRun(int reserveCapacity = 0)
        {
            if(config==null)throw new InvalidOperationException("弹匣配置尚未就绪");
            Model.Capacity=CurrentCapacity();
            Model.Rounds=Model.Capacity;
            Model.ReserveRounds=Model.ReserveCapacity=reserveCapacity;
            Model.ReloadRemaining=Model.ReloadDuration=0;
        }

        /// <summary>停止时清除唯一弹匣状态。</summary>
        public void Stop()=>Model.Clear();

        /// <summary>升级只刷新容量，不补弹、不改变正在进行的换弹计时。</summary>
        public void RefreshCapacity()
        {
            if(config==null)return;
            if(Model.Capacity<=0)BeginRun();
            Model.Capacity=CurrentCapacity();
        }

        /// <summary>武器实际发射后才扣弹；打出最后一发时自动开始换弹。</summary>
        public bool TryConsumeRound()
        {
            if(config==null||Model.ReloadRemaining>0||Model.Rounds<=0)return false;
            Model.Rounds--;
            if (Model.Rounds == 0 && HasReloadAmmo) BeginReload();
            return true;
        }

        /// <summary>主动开始整匣换弹；满匣或已有换弹时不重复启动计时。</summary>
        public bool TryStartReload()
        {
            if (!CanStartReload) return false;

            BeginReload();
            return true;
        }

        /// <summary>手动和自动换弹共用起点，每次装填只通知一次。</summary>
        private void BeginReload()
        {
            Model.ReloadRemaining = Model.ReloadDuration = CurrentReloadSeconds();
            this.SendEvent(new SurvivorRifleReloadEvent(completed: false));
        }

        /// <summary>只在对局进行时减少换弹时间；暂停时不会推进。</summary>
        public void AdvanceReload(float seconds)
        {
            if(config==null||seconds<=0||float.IsNaN(seconds)||float.IsInfinity(seconds)||Model.ReloadRemaining<=0)return;
            Model.ReloadRemaining=Math.Max(0,Model.ReloadRemaining-seconds);
            if(Model.ReloadRemaining<=0.000001f)
            {
                Model.ReloadRemaining=0;
                RefreshCapacity();
                int missing = Model.Capacity - Model.Rounds;
                int loaded = Model.ReserveCapacity > 0 ? Math.Min(missing, Model.ReserveRounds) : missing;
                Model.Rounds += loaded;
                if (Model.ReserveCapacity > 0) Model.ReserveRounds -= loaded;
                if (loaded > 0) this.SendEvent(new SurvivorRifleReloadEvent(completed: true));
            }
        }

        /// <summary>原地补满弹匣与备用弹药，同时结束进行中的装填。</summary>
        internal bool TryRefill()
        {
            if (!CanRefill) return false;
            Model.Rounds = Model.Capacity;
            Model.ReserveRounds = Model.ReserveCapacity;
            Model.ReloadRemaining = Model.ReloadDuration = 0;
            return true;
        }

        /// <summary>供界面读取当前弹匣数据，不暴露可修改的内部状态。</summary>
        public SurvivorMagazineSnapshot Snapshot=>new SurvivorMagazineSnapshot(
            Model.Rounds,Model.Capacity,Model.ReloadRemaining,Model.ReloadDuration,Model.ReserveRounds);

        /// <summary>强化卡展示实际容量和换弹时间，而不是无单位的强化百分比。</summary>
        public bool TryGetUpgradeDetails(int id,out bool magazine,out double current,out double next)
        {
            magazine=false;current=next=0;
            if(config==null||id<1||id>config.Upgrades.Count||
                !Upgrades.TryGetUpgradeDetails(id,out _,out double before,out double after,out _))return false;
            string kind=config.Upgrades[id-1].Kind;
            if(kind=="Magazine")
            {
                magazine=true;current=CurrentCapacity();
                next=Math.Min(int.MaxValue,Math.Floor(config.RifleMagazineCapacity*(1+Upgrades.Bonus("Magazine")+after-before)+0.000001));
                return true;
            }
            if(kind=="Reload")
            {
                current=CurrentReloadSeconds();
                next=Math.Max(config.RifleMinimumReloadSeconds,current-(after-before));
                return true;
            }
            return false;
        }

        /// <summary>容量按基础弹匣的累计百分比线性增长，向下取整并保护整数上限。</summary>
        private int CurrentCapacity()
            =>(int)Math.Min(int.MaxValue,Math.Floor(config.RifleMagazineCapacity*(1+Upgrades.Bonus("Magazine"))+0.000001));

        /// <summary>换弹强化缩短时间并始终遵守配置下限。</summary>
        private float CurrentReloadSeconds()
            =>(float)Math.Max(config.RifleMinimumReloadSeconds,config.RifleReloadSeconds-Upgrades.Bonus("Reload"));
    }

    /// <summary>供界面显示的弹匣数据。</summary>
    public readonly struct SurvivorMagazineSnapshot
    {
        public readonly int Rounds,Capacity;
        /// <summary>有限备弹模式可装入步枪的剩余弹量。</summary>
        public readonly int ReserveRounds;
        public readonly float ReloadRemaining,ReloadDuration;
        public SurvivorMagazineSnapshot(int rounds,int capacity,float reloadRemaining,float reloadDuration,int reserveRounds = 0)
        {Rounds=rounds;Capacity=capacity;ReloadRemaining=reloadRemaining;ReloadDuration=reloadDuration;ReserveRounds=reserveRounds;}
        public float ReloadProgress=>ReloadDuration>0?UnityEngine.Mathf.Clamp01(1-ReloadRemaining/ReloadDuration):0;
    }
}
