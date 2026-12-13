using System.Collections.Generic;
using QFramework;

namespace Game
{
    /// <summary>幸存者属性强化模型，负责保存玩家属性强化等级。</summary>
    public sealed class SurvivorUpgradeModel : AbstractModel
    {
        private readonly Dictionary<int,int> levels=new Dictionary<int,int>();

        /// <summary>读取玩家强化卡的本局等级。</summary>
        public int LevelOf(int cardId)=>levels.TryGetValue(cardId,out int level)?level:0;
        /// <summary>玩家强化系统提交一次卡牌等级。</summary>
        internal void Choose(int cardId)=>levels[cardId]=checked(LevelOf(cardId)+1);
        /// <summary>新局或离场清理玩家强化状态。</summary>
        internal void Clear()=>levels.Clear();

        protected override void OnInit() { }
    }
}
