using System;
using FirepowerLoop.Arcade;
using QFramework;

namespace Game
{
    /// <summary>局内属性强化，负责生成强化选项并应用玩家选择。</summary>
    public sealed class SurvivorUpgradeSystem : AbstractSystem
    {
        private SurvivorConfiguration config;
        private SurvivorModel Survivor=>this.GetModel<SurvivorModel>();
        private SurvivorUpgradeModel Model=>this.GetModel<SurvivorUpgradeModel>();

        protected override void OnInit() { }
        protected override void OnDeinit()=>Stop();

        /// <summary>绑定本局已校验配置。</summary>
        public void Configure(SurvivorConfiguration survivorConfiguration)
            =>config=survivorConfiguration??throw new ArgumentNullException(nameof(survivorConfiguration));

        /// <summary>新局清空玩家强化等级。</summary>
        public void BeginRun()=>Model.Clear();
        /// <summary>离场清空玩家强化等级。</summary>
        public void Stop()=>Model.Clear();
        /// <summary>结算后保留本局已获得的强化等级，供结果界面显示。</summary>
        public void Finish() { }

        /// <summary>读取玩家强化卡本局等级。</summary>
        public int LevelOf(int cardId)=>Model.LevelOf(cardId);

        /// <summary>玩家属性加成只汇总玩家强化表定义。</summary>
        public double Bonus(string kind)
        {
            if(config==null||Survivor.State==null||string.IsNullOrEmpty(kind))return 0;
            double value=0;
            foreach(var upgrade in config.PlayerUpgrades)
                if(upgrade.Kind==kind)value+=upgrade.BonusAtLevel(Model.LevelOf(upgrade.CardId));
            return value;
        }

        /// <summary>抽卡系统询问玩家强化是否仍可选择。</summary>
        internal bool CanChoose(SurvivorUpgradeDefinition definition)
            =>definition!=null&&definition.IsPlayerUpgrade&&definition.Weight>0&&
              (definition.MaxLevel==0||Model.LevelOf(definition.CardId)<definition.MaxLevel);

        /// <summary>抽卡确认后增加玩家强化等级。</summary>
        internal bool TryChoose(SurvivorUpgradeDefinition definition)
        {
            if(!CanChoose(definition))return false;
            Model.Choose(definition.CardId);return true;
        }

        /// <summary>玩家强化卡读取当前与下一等级累计数值。</summary>
        public bool TryGetUpgradeDetails(int cardId,out int level,out double currentBonus,out double nextBonus,out bool percentage)
        {
            level=0;currentBonus=nextBonus=0;percentage=false;
            if(!TryGetDefinition(cardId,out var definition))return false;
            level=Model.LevelOf(cardId);currentBonus=definition.BonusAtLevel(level);nextBonus=definition.BonusAtLevel(level+1);
            percentage=definition.Kind=="MoveSpeed";return true;
        }

        /// <summary>拾取卡展示与实际判定共用配置半径和玩家加成。</summary>
        public bool TryGetPickupUpgradeDetails(int cardId,out double currentRadius,out double nextRadius)
        {
            currentRadius=nextRadius=0;
            if(!TryGetUpgradeDetails(cardId,out _,out double current,out double next,out _)||
                !TryGetDefinition(cardId,out var definition)||definition.Kind!="Pickup")return false;
            currentRadius=config.PickupRadius+Bonus("Pickup");nextRadius=currentRadius+next-current;return true;
        }

        /// <summary>移速卡展示基础速度和累计加成。</summary>
        public bool TryGetMoveSpeedUpgradeDetails(int cardId,out double current,out double next)
        {
            current=next=0;
            if(!TryGetUpgradeDetails(cardId,out _,out double before,out double after,out _)||
                !TryGetDefinition(cardId,out var definition)||definition.Kind!="MoveSpeed")return false;
            current=config.PlayerMoveSpeed*(1+before);next=config.PlayerMoveSpeed*(1+after);return true;
        }

        private bool TryGetDefinition(int cardId,out SurvivorUpgradeDefinition definition)
        {
            definition=null;
            if(config==null||cardId<1||cardId>config.Upgrades.Count)return false;
            definition=config.Upgrades[cardId-1];return definition.IsPlayerUpgrade;
        }
    }
}
