using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace Game
{
    /// <summary>独立金币账本；仅保留活动局及领取序号，磁盘大小不随历史拾取增长。</summary>
    public sealed class SurvivorGoldFileStore
    {
        /// <summary>进程内串行化同路径读改写。</summary>
        private static readonly object Gate=new object();
        /// <summary>当前玩家专用金币文件。</summary>
        private readonly string path;
        private sealed class Document
        {
            [JsonProperty(Required=Required.Always)] public int Version=1;
            [JsonProperty(Required=Required.Always)] public long Balance;
            [JsonProperty(Required=Required.Always)] public string ActiveRun="";
            [JsonProperty(Required=Required.Always)] public long Sequence;
            /// <summary>V2累计支出与永久所有权，和余额一并提交。</summary>
            public long Spent;
            public List<string> OwnedProducts=new List<string>();
            /// <summary>上次有效角色的稳定商品身份；空串表示免费默认角色，兼容旧文件缺字段。</summary>
            public string SelectedCharacterProductId="";
        }
        /// <summary>使用独立目录；测试可注入临时根目录。</summary>
        public SurvivorGoldFileStore(long playerId,string root=null)
        {
            if(playerId<=0)throw new ArgumentOutOfRangeException(nameof(playerId));
            path=Path.Combine(root??Application.persistentDataPath,"Saves","survivor-gold-"+playerId+".json");
        }
        /// <summary>缺文件返回零；坏文件拒绝覆盖。</summary>
        public bool TryRead(out long balance,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            lock(Gate){balance=0;errorCode=SurvivorErrorCode.None;errorDetail=null;try{balance=Read().Balance;return true;}catch(Exception ex){errorCode=SurvivorErrorCode.WalletReadFailed;errorDetail=ex.Message;return false;}}
        }
        /// <summary>新局显式切换活动令牌，保留余额并废弃旧局写权限；同令牌重试不重置序号。</summary>
        public bool TryBeginRun(string run,out long balance,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            lock(Gate){balance=0;errorCode=SurvivorErrorCode.None;errorDetail=null;
                if(string.IsNullOrWhiteSpace(run)||run.Length>96||run.Contains(":")){errorCode=SurvivorErrorCode.WalletTransactionFailed;errorDetail="金币局编号无效";return false;}
                Document d;
                try{d=Read();balance=d.Balance;}catch(Exception ex){errorCode=SurvivorErrorCode.WalletReadFailed;errorDetail=ex.Message;return false;}
                if(d.ActiveRun==run)return true;
                try{d.ActiveRun=run;d.Sequence=0;Write(d);return true;}
                catch(Exception ex){errorCode=SurvivorErrorCode.WalletTransactionFailed;errorDetail=ex.Message;return false;}}
        }
        /// <summary>领取编号为活动令牌:递增领取序号；成功后调用者才移除金币并推进序号。</summary>
        public bool TryCollect(string receipt,out long balance,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            lock(Gate){balance=0;errorCode=SurvivorErrorCode.None;errorDetail=null;
                var parts=(receipt??"").Split(':');
                if(parts.Length!=2||!long.TryParse(parts[1],out var seq)||seq<=0){errorCode=SurvivorErrorCode.WalletTransactionFailed;errorDetail="金币领取编号无效";return false;}
                Document d;
                try{d=Read();balance=d.Balance;}catch(Exception ex){errorCode=SurvivorErrorCode.WalletReadFailed;errorDetail=ex.Message;return false;}
                if(d.ActiveRun!=parts[0]||string.IsNullOrEmpty(d.ActiveRun)){errorCode=SurvivorErrorCode.WalletRunInactive;errorDetail="金币领取所属局已失效";return false;}
                if(seq<=d.Sequence)return true;
                if(d.Sequence==long.MaxValue||seq!=d.Sequence+1){errorCode=SurvivorErrorCode.WalletTransactionFailed;errorDetail="金币领取序号不连续";return false;}
                try{d.Balance=checked(d.Balance+1);d.Sequence=seq;Write(d);balance=d.Balance;return true;}
                catch(Exception ex){errorCode=SurvivorErrorCode.WalletTransactionFailed;errorDetail=ex.Message;return false;}}
        }
        /// <summary>同一次读取返回余额及所有权副本，避免展示跨事务状态。</summary>
        public bool TryReadSnapshot(out long balance,out string[] productIds,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            lock(Gate){balance=0;productIds=Array.Empty<string>();errorCode=SurvivorErrorCode.None;errorDetail=null;try{var d=Read();balance=d.Balance;productIds=d.OwnedProducts.ToArray();return true;}catch(Exception ex){errorCode=SurvivorErrorCode.WalletReadFailed;errorDetail=ex.Message;return false;}}
        }
        /// <summary>读取选择偏好，不覆盖坏档；具体目录和所有权仍由系统复核。</summary>
        public bool TryReadSelectedCharacter(out string productId,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            lock(Gate){productId="";errorCode=SurvivorErrorCode.None;errorDetail=null;try{productId=Read().SelectedCharacterProductId;return true;}catch(Exception ex){errorCode=SurvivorErrorCode.WalletReadFailed;errorDetail=ex.Message;return false;}}
        }
        /// <summary>选择与当前所有权在同一账本事务内验证，保存成功后才允许更新内存选择。</summary>
        public bool TryRememberCharacter(string productId,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            lock(Gate){errorCode=SurvivorErrorCode.None;errorDetail=null;
                if(productId==null||productId.Length>96){errorCode=SurvivorErrorCode.CharacterUnknown;errorDetail="角色商品编号无效";return false;}
                Document d;
                try{d=Read();}catch(Exception ex){errorCode=SurvivorErrorCode.WalletReadFailed;errorDetail=ex.Message;return false;}
                if(productId.Length>0&&!d.OwnedProducts.Contains(productId)){errorCode=SurvivorErrorCode.CharacterNotOwned;errorDetail="角色尚未拥有";return false;}
                if(d.SelectedCharacterProductId==productId)return true;
                try{d.SelectedCharacterProductId=productId;Write(d);return true;}
                catch(Exception ex){errorCode=SurvivorErrorCode.WalletTransactionFailed;errorDetail=ex.Message;return false;}}
        }
        /// <summary>返回所有权副本；坏档不伪造默认账本。</summary>
        public bool TryReadOwned(out string[] productIds,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            lock(Gate){productIds=Array.Empty<string>();errorCode=SurvivorErrorCode.None;errorDetail=null;try{productIds=Read().OwnedProducts.ToArray();return true;}catch(Exception ex){errorCode=SurvivorErrorCode.WalletReadFailed;errorDetail=ex.Message;return false;}}
        }
        /// <summary>调用方必须从权威配置验证商品与价格；购买和扣款同文件原子提交。</summary>
        public bool TryPurchase(string productId,long price,out long balance,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            lock(Gate){balance=0;errorCode=SurvivorErrorCode.None;errorDetail=null;
                if(string.IsNullOrWhiteSpace(productId)||productId.Length>96||price<=0){errorCode=SurvivorErrorCode.WalletInvalidProduct;errorDetail="角色商品或价格无效";return false;}
                Document d;
                try{d=Read();balance=d.Balance;}catch(Exception ex){errorCode=SurvivorErrorCode.WalletReadFailed;errorDetail=ex.Message;return false;}
                if(d.OwnedProducts.Contains(productId))return true;
                if(d.Balance<price){errorCode=SurvivorErrorCode.WalletInsufficient;errorDetail="幸存者金币不足";return false;}
                try{d.Spent=checked(d.Spent+price);d.Balance-=price;
                    d.OwnedProducts.Add(productId);d.Version=2;
                    Write(d);balance=d.Balance;return true;
                }catch(Exception ex){errorCode=SurvivorErrorCode.WalletTransactionFailed;errorDetail=ex.Message;return false;}}
        }
        /// <summary>先刷新临时文件到磁盘，再原子替换旧账本。</summary>
        private void Write(Document document)
        {
            string temporary=null;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(path));temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                var bytes=System.Text.Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(document));
                using(var stream=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){stream.Write(bytes,0,bytes.Length);stream.Flush(true);}
                if(File.Exists(path))File.Replace(temporary,path,null);else File.Move(temporary,path);
            }finally{try{if(temporary!=null&&File.Exists(temporary))File.Delete(temporary);}catch{}}
        }
        /// <summary>格式、余额、活动局和序号一起验证，不静默创建替代坏档。</summary>
        private Document Read()
        {
            if(!File.Exists(path))return new Document();
            var json=JObject.Parse(File.ReadAllText(path));
            var d=json.ToObject<Document>();
            if(json.TryGetValue("SelectedCharacterProductId",out var selected)&&(selected.Type!=JTokenType.String||d.SelectedCharacterProductId==null||d.SelectedCharacterProductId.Length>96))
                throw new InvalidDataException("角色选择记录无效");
            // V2必须明确携带购买记录，不能把缺字段或类型转换当作空所有权覆盖。
            if(d!=null&&d.Version==2&&(json["Spent"]?.Type!=JTokenType.Integer||
                json["OwnedProducts"]?.Type!=JTokenType.Array||json["OwnedProducts"].Any(x=>x.Type!=JTokenType.String)))
                throw new InvalidDataException("角色购买记录缺失或类型无效");
            if(d==null||(d.Version!=1&&d.Version!=2)||d.Balance<0||d.Sequence<0||d.ActiveRun==null||d.ActiveRun.Length>96||d.ActiveRun.Contains(":")||(d.ActiveRun.Length==0&&d.Sequence!=0))throw new InvalidDataException("幸存者金币文件无效");
            if(d.Spent<0||d.OwnedProducts==null||d.OwnedProducts.Any(x=>string.IsNullOrWhiteSpace(x)||x.Length>96)||d.OwnedProducts.Distinct(StringComparer.Ordinal).Count()!=d.OwnedProducts.Count)
                throw new InvalidDataException("角色所有权文件无效");
            // 旧格式禁止消费扩展；新格式以余额加累计消费校验领取水位，减法避免溢出。
            if(d.Version==1&&(d.Sequence>d.Balance||d.Spent!=0||d.OwnedProducts.Count!=0)||
                d.Version==2&&(d.Sequence>d.Balance&&d.Sequence-d.Balance>d.Spent||d.Spent==0&&d.OwnedProducts.Count!=0||d.Spent>0&&d.OwnedProducts.Count==0))
                throw new InvalidDataException("金币消费记录无效");
            return d;
        }
    }
}
