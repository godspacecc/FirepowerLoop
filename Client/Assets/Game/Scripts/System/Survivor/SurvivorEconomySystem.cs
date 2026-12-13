using System;
using System.Linq;
using QFramework;

namespace Game
{
    /// <summary>幸存者金币与角色，负责读取余额、处理角色购买和选择以及记录本局金币。</summary>
    public sealed class SurvivorEconomySystem : AbstractSystem
    {
        /// <summary>账户文件的唯一运行时所有者。</summary>
        private SurvivorGoldFileStore goldStore;
        /// <summary>当前局幂等领取令牌；只存在于内存和既有账本字段中。</summary>
        private string goldRunToken;
        private long goldSequence;
        private SurvivorModel Model=>this.GetModel<SurvivorModel>();

        /// <summary>经济系统只响应命令，不注册独立逐帧更新。</summary>
        protected override void OnInit(){}

        /// <summary>读取权威余额；坏档只报错，不重置或覆盖原文件。</summary>
        public bool TryReadGold(out long balance,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            goldStore??=new SurvivorGoldFileStore(1);
            if(!goldStore.TryRead(out balance,out errorCode,out errorDetail))return false;
            Model.GoldBalance=balance;return true;
        }

        /// <summary>读取余额和商品所有权的一致快照，已拥有角色优先且组内顺序稳定。</summary>
        public bool TryReadCharacterShop(out SurvivorCharacterShopSnapshot snapshot,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            snapshot=null;
            if(!this.GetUtility<IRuntimeConfigProvider>().TryGetSurvivorCharacters(out var products,out errorCode,out errorDetail))return false;
            goldStore??=new SurvivorGoldFileStore(1);
            if(!goldStore.TryReadSnapshot(out var balance,out var owned,out errorCode,out errorDetail))return false;
            snapshot=new SurvivorCharacterShopSnapshot(balance,products.Select(p=>new SurvivorCharacterProduct(p.Id,p.AppearanceId,p.Price,p.NameKey,owned.Contains(p.Id))).OrderByDescending(p=>p.Owned).ToArray());
            Model.GoldBalance=balance;
            return true;
        }

        /// <summary>价格只取自权威配置；持久化成功后才发布余额变更。</summary>
        public bool TryPurchaseCharacter(string productId,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            if(!TryReadCharacterShop(out var shop,out errorCode,out errorDetail))return false;
            var product=shop.Products.FirstOrDefault(p=>p.Id==productId);
            if(product==null){errorCode=SurvivorErrorCode.CharacterUnknown;errorDetail="角色商品不存在";return false;}
            if(!goldStore.TryPurchase(product.Id,product.Price,out var balance,out errorCode,out errorDetail))return false;
            Model.GoldBalance=balance;this.SendEvent<SurvivorChangedEvent>();return true;
        }

        /// <summary>恢复仍在有效目录且已拥有的角色；失效偏好只回退默认，不改写账本。</summary>
        public bool TryRestoreSelectedCharacter(out SurvivorErrorCode errorCode,out string errorDetail)
        {
            if(Model.Active){errorCode=SurvivorErrorCode.CharacterRunActive;errorDetail="当前对局中不能更换角色";return false;}
            if(!TryReadCharacterShop(out var shop,out errorCode,out errorDetail))return false;
            if(!goldStore.TryReadSelectedCharacter(out var productId,out errorCode,out errorDetail))return false;
            var selected=shop.Products.FirstOrDefault(p=>p.Id==productId&&p.Owned);
            Model.SelectedCharacter=selected?.AppearanceId??0;return true;
        }

        /// <summary>验证当前角色归属并记住选择；写入失败时不改变模型选择。</summary>
        public bool TrySelectCharacter(int appearanceId,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            errorCode=SurvivorErrorCode.None;errorDetail=null;
            if(Model.Active){errorCode=SurvivorErrorCode.CharacterRunActive;errorDetail="当前对局中不能更换角色";return false;}
            string selectedProductId="";
            if(appearanceId!=0)
            {
                if(!TryReadCharacterShop(out var shop,out errorCode,out errorDetail))return false;
                var product=shop.Products.FirstOrDefault(p=>p.AppearanceId==appearanceId);
                if(product==null){errorCode=SurvivorErrorCode.CharacterUnknown;errorDetail="角色不存在";return false;}
                if(!product.Owned){errorCode=SurvivorErrorCode.CharacterNotOwned;errorDetail="角色尚未拥有";return false;}
                selectedProductId=product.Id;
            }
            goldStore??=new SurvivorGoldFileStore(1);
            if(!goldStore.TryRememberCharacter(selectedProductId,out errorCode,out errorDetail))return false;
            Model.SelectedCharacter=appearanceId;return true;
        }

        /// <summary>开启一局新的领取水位；余额保持，局内金币归零。</summary>
        public bool BeginRun(out SurvivorErrorCode errorCode,out string errorDetail)
        {
            goldRunToken=Guid.NewGuid().ToString("N");goldSequence=0;
            goldStore??=new SurvivorGoldFileStore(1);
            if(!goldStore.TryBeginRun(goldRunToken,out var balance,out errorCode,out errorDetail)){goldRunToken=null;return false;}
            Model.RunGold=0;Model.GoldBalance=balance;return true;
        }

        /// <summary>按递增幂等序号领取金币；只有文件事务成功才更新模型。</summary>
        public bool TryCollectRunGold(out long balance,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            balance=Model.GoldBalance;
            if(!Model.Active||string.IsNullOrEmpty(goldRunToken)){errorCode=SurvivorErrorCode.WalletRunInactive;errorDetail="当前没有可领取金币的对局";return false;}
            goldStore??=new SurvivorGoldFileStore(1);
            if(!goldStore.TryCollect(goldRunToken+":"+(goldSequence+1),out balance,out errorCode,out errorDetail))return false;
            goldSequence++;Model.RunGold++;Model.GoldBalance=balance;return true;
        }
    }
}
