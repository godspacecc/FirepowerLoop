using System.Collections.Generic;
using QFramework;

namespace Game
{
    /// <summary>只保存武器强化卡等级，不保存武器槽位或抽卡状态。</summary>
    public sealed class SurvivorWeaponUpgradeModel : AbstractModel
    {
        private readonly Dictionary<int,int> levels=new Dictionary<int,int>();

        /// <summary>读取武器强化卡的本局等级。</summary>
        public int LevelOf(int cardId)=>levels.TryGetValue(cardId,out int level)?level:0;
        /// <summary>武器强化系统提交一次卡牌等级。</summary>
        internal void Choose(int cardId)=>levels[cardId]=checked(LevelOf(cardId)+1);
        /// <summary>新局或离场清理武器强化状态。</summary>
        internal void Clear()=>levels.Clear();

        protected override void OnInit() { }
    }
}
