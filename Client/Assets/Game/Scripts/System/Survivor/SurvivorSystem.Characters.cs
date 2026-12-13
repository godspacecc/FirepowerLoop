using System;
namespace Game
{
    /// <summary>开局时通知玩家外观系统应用所选角色。</summary>
    public readonly struct SurvivorCharacterApplyEvent {}
    /// <summary>角色列表和拥有状态的副本；价格读取当前角色配置。</summary>
    public sealed class SurvivorCharacterProduct
    {
        /// <summary>角色商品编号，购买时使用此编号。</summary>
        public string Id {get;}
        /// <summary>现有整身造型编号，不改变角色属性。</summary>
        public int AppearanceId {get;}
        /// <summary>角色配置中的金币价格。</summary>
        public long Price {get;}
        /// <summary>角色显示名称的本地化键。</summary>
        public string NameKey {get;}
        /// <summary>玩家是否已永久拥有这个角色。</summary>
        public bool Owned {get;}
        /// <summary>创建一项角色商品信息。</summary>
        public SurvivorCharacterProduct(string id,int appearanceId,long price,string nameKey,bool owned)
        {Id=id;AppearanceId=appearanceId;Price=price;NameKey=nameKey;Owned=owned;}
    }
    /// <summary>同一次账本读取的余额及商品所有权。</summary>
    public sealed class SurvivorCharacterShopSnapshot
    {
        /// <summary>与商品拥有状态同次读取的金币余额。</summary>
        public long Balance {get;}
        /// <summary>当前显示的角色商品列表。</summary>
        public SurvivorCharacterProduct[] Products {get;}
        /// <summary>创建商店界面使用的余额和角色列表。</summary>
        public SurvivorCharacterShopSnapshot(long balance,SurvivorCharacterProduct[] products){Balance=balance;Products=products;}
    }
}
