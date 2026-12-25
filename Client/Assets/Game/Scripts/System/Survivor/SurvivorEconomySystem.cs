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
        /// <summary>记录本局已处理的金币编号，避免同一笔金币重复发放。</summary>
        private string goldRunToken;
        private long goldSequence;
        /// <summary>持续读取故障只记录一次，读成功后允许记录下一次故障。</summary>
        private bool characterConfigReadFailed;
        private bool walletReadFailed;
        /// <summary>持续拾取写入失败时合并连续重试，避免逐帧记录同一故障。</summary>
        private bool collectionWriteFailed;
        private SurvivorModel Model=>this.GetModel<SurvivorModel>();

        /// <summary>经济系统只响应命令，不注册独立逐帧更新。</summary>
        protected override void OnInit(){}

        /// <summary>读取保存的金币余额；存档损坏时报告错误，不覆盖原文件。</summary>
        public bool TryReadGold(out long balance,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            goldStore??=new SurvivorGoldFileStore(1);
            if (!goldStore.TryRead(out balance, out errorCode, out errorDetail))
            {
                ReportWalletReadFailure(errorDetail);
                return false;
            }
            walletReadFailed = false;
            Model.GoldBalance=balance;return true;
        }

        /// <summary>读取金币余额和角色拥有状态；已拥有角色排在前面并保持固定顺序。</summary>
        public bool TryReadCharacterShop(out SurvivorCharacterShopSnapshot snapshot,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            snapshot=null;
            if (!this.GetUtility<IRuntimeConfigProvider>().TryGetSurvivorCharacters(out var products, out errorCode, out errorDetail))
            {
                if (!characterConfigReadFailed)
                    Log.Error($"[SurvivorEconomySystem] ReadCharacterConfig/{errorCode}: {errorDetail}");
                characterConfigReadFailed = true;
                return false;
            }
            characterConfigReadFailed = false;
            goldStore??=new SurvivorGoldFileStore(1);
            if (!goldStore.TryReadSnapshot(out var balance, out var owned, out errorCode, out errorDetail))
            {
                ReportWalletReadFailure(errorDetail);
                return false;
            }
            walletReadFailed = false;
            snapshot=new SurvivorCharacterShopSnapshot(balance,products.Select(p=>new SurvivorCharacterProduct(p.Id,p.AppearanceId,p.Price,p.NameKey,owned.Contains(p.Id))).OrderByDescending(p=>p.Owned).ToArray());
            Model.GoldBalance=balance;
            return true;
        }

        /// <summary>价格以角色配置为准；余额保存成功后才通知界面更新。</summary>
        public bool TryPurchaseCharacter(string productId,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            if(!TryReadCharacterShop(out var shop,out errorCode,out errorDetail))return false;
            var product=shop.Products.FirstOrDefault(p=>p.Id==productId);
            if(product==null){errorCode=SurvivorErrorCode.CharacterUnknown;errorDetail="角色商品不存在";return false;}
            if (!goldStore.TryPurchase(product.Id, product.Price, out var balance, out errorCode, out errorDetail))
            {
                ReportWalletOperationFailure("PurchaseCharacter", errorCode, errorDetail);
                return false;
            }
            Model.GoldBalance=balance;this.SendEvent<SurvivorChangedEvent>();return true;
        }

        /// <summary>重新选择仍有效且已拥有的角色；原选择失效时改用默认角色。</summary>
        public bool TryRestoreSelectedCharacter(out SurvivorErrorCode errorCode,out string errorDetail)
        {
            if(Model.Active){errorCode=SurvivorErrorCode.CharacterRunActive;errorDetail="当前对局中不能更换角色";return false;}
            if(!TryReadCharacterShop(out var shop,out errorCode,out errorDetail))return false;
            if (!goldStore.TryReadSelectedCharacter(out var productId, out errorCode, out errorDetail))
            {
                ReportWalletReadFailure(errorDetail);
                return false;
            }
            var selected=shop.Products.FirstOrDefault(p=>p.Id==productId&&p.Owned);
            Model.SelectedCharacter=selected?.AppearanceId??0;return true;
        }

        /// <summary>确认角色已拥有后保存选择；保存失败时保留当前选择。</summary>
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
            if (!goldStore.TryRememberCharacter(selectedProductId, out errorCode, out errorDetail))
            {
                ReportWalletOperationFailure("SelectCharacter", errorCode, errorDetail);
                return false;
            }
            walletReadFailed = false;
            Model.SelectedCharacter=appearanceId;return true;
        }

        /// <summary>开始新局时清零本局金币记录，累计余额保持不变。</summary>
        public bool BeginRun(out SurvivorErrorCode errorCode,out string errorDetail)
        {
            goldRunToken=Guid.NewGuid().ToString("N");goldSequence=0;
            goldStore??=new SurvivorGoldFileStore(1);
            if (!goldStore.TryBeginRun(goldRunToken, out var balance, out errorCode, out errorDetail))
            {
                goldRunToken = null;
                ReportWalletOperationFailure("BeginRun", errorCode, errorDetail);
                return false;
            }
            walletReadFailed = false;
            collectionWriteFailed = false;
            Model.RunGold=0;Model.GoldBalance=balance;return true;
        }

        /// <summary>记录并发放本局金币；只有成功保存后才更新余额。</summary>
        public bool TryCollectRunGold(out long balance,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            balance=Model.GoldBalance;
            if(!Model.Active||string.IsNullOrEmpty(goldRunToken)){errorCode=SurvivorErrorCode.WalletRunInactive;errorDetail="当前没有可领取金币的对局";return false;}
            goldStore??=new SurvivorGoldFileStore(1);
            if (!goldStore.TryCollect(goldRunToken + ":" + (goldSequence + 1), out balance, out errorCode, out errorDetail))
            {
                if (!collectionWriteFailed || errorCode == SurvivorErrorCode.WalletReadFailed)
                    ReportWalletOperationFailure("CollectRunGold", errorCode, errorDetail);
                collectionWriteFailed = errorCode == SurvivorErrorCode.WalletTransactionFailed;
                return false;
            }
            walletReadFailed = false;
            collectionWriteFailed = false;
            goldSequence++;Model.RunGold++;Model.GoldBalance=balance;return true;
        }

        /// <summary>选角、商店和开局共用同一个钱包读故障记录。</summary>
        private void ReportWalletReadFailure(string errorDetail)
        {
            if (walletReadFailed) return;
            walletReadFailed = true;
            Log.Error($"[SurvivorEconomySystem] ReadWallet/{SurvivorErrorCode.WalletReadFailed}: {errorDetail}");
        }

        /// <summary>记录钱包持久化故障，购买资格等业务拒绝由调用方提示。</summary>
        private void ReportWalletOperationFailure(string operation, SurvivorErrorCode errorCode, string errorDetail)
        {
            if (errorCode == SurvivorErrorCode.WalletReadFailed)
                ReportWalletReadFailure(errorDetail);
            else if (errorCode == SurvivorErrorCode.WalletTransactionFailed || errorCode == SurvivorErrorCode.WalletInvalidProduct)
                Log.Error($"[SurvivorEconomySystem] {operation}/{errorCode}: {errorDetail}");
        }
    }
}
