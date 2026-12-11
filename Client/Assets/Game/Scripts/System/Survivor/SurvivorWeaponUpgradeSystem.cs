using System;
using FirepowerLoop.Arcade;
using QFramework;

namespace Game
{
    /// <summary>所有武器专属强化等级与适用资格的唯一 owner。</summary>
    public sealed class SurvivorWeaponUpgradeSystem : AbstractSystem
    {
        private SurvivorConfiguration config;
        private SurvivorWeaponUpgradeModel Model=>this.GetModel<SurvivorWeaponUpgradeModel>();
        private SurvivorWeaponSystem Weapons=>this.GetSystem<SurvivorWeaponSystem>();

        protected override void OnInit() { }
        protected override void OnDeinit()=>Stop();

        /// <summary>绑定本局武器效果配置。</summary>
        public void Configure(SurvivorConfiguration survivorConfiguration)
            =>config=survivorConfiguration??throw new ArgumentNullException(nameof(survivorConfiguration));
        /// <summary>新局清空所有武器强化等级。</summary>
        public void BeginRun()=>Model.Clear();
        /// <summary>离场清空武器强化等级。</summary>
        public void Stop()=>Model.Clear();
        /// <summary>结算保留等级供结果读取。</summary>
        public void Finish() { }
        /// <summary>读取武器强化卡本局等级。</summary>
        public int LevelOf(int cardId)=>Model.LevelOf(cardId);

        /// <summary>武器参数加成只汇总武器强化定义。</summary>
        public double Bonus(string kind)
        {
            if(config==null||string.IsNullOrEmpty(kind))return 0;
            double value=0;
            foreach(var upgrade in config.WeaponUpgrades)
                if(upgrade.Kind==kind)value+=upgrade.BonusAtLevel(Model.LevelOf(upgrade.CardId));
            return value;
        }

        /// <summary>按显式目标武器检查已装备、等级上限和同目标互斥效果。</summary>
        internal bool CanChoose(SurvivorUpgradeDefinition definition)
        {
            if(config==null||definition==null||!definition.IsWeaponUpgrade||definition.Weight<=0||
                Weapons.WeaponLevel(definition.TargetWeapon)<=0||
                (definition.MaxLevel>0&&Model.LevelOf(definition.CardId)>=definition.MaxLevel))return false;
            string rival=definition.ModifierKind=="Explosion"?"Split":definition.ModifierKind=="Split"?"Explosion":null;
            if(rival==null)return true;
            foreach(var other in config.WeaponUpgrades)
                if(other.TargetWeapon==definition.TargetWeapon&&other.ModifierKind==rival&&Model.LevelOf(other.CardId)>0)return false;
            return true;
        }

        /// <summary>抽卡确认后增加武器专属强化等级。</summary>
        internal bool TryChoose(SurvivorUpgradeDefinition definition)
        {
            if(!CanChoose(definition))return false;
            Model.Choose(definition.CardId);return true;
        }

        /// <summary>读卡器使用配置编号读取武器强化当前和下一级效果。</summary>
        public bool TryGetUpgradeDetails(int cardId,out int level,out double currentBonus,out double nextBonus,out bool percentage)
        {
            level=0;currentBonus=nextBonus=0;percentage=false;
            if(config==null||cardId<1||cardId>config.Upgrades.Count)return false;
            var definition=config.Upgrades[cardId-1];if(!definition.IsWeaponUpgrade)return false;
            level=Model.LevelOf(cardId);currentBonus=definition.BonusAtLevel(level);nextBonus=definition.BonusAtLevel(level+1);
            return true;
        }
    }
}
