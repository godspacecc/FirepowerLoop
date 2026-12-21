using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace Game
{
    /// <summary>保存幸存者玩法的金币余额、购买记录和当前对局的拾取编号。</summary>
    public sealed class SurvivorGoldFileStore
    {
        /// <summary>让同一文件的读取和写入依次完成，避免同时修改。</summary>
        private static readonly object Gate=new object();
        /// <summary>保存当前玩家金币数据的文件路径。</summary>
        private readonly string path;
        private sealed class Document
        {
            [JsonProperty(Required=Required.Always)] public int Version=1;
            [JsonProperty(Required=Required.Always)] public long Balance;
            [JsonProperty(Required=Required.Always)] public string ActiveRun="";
            [JsonProperty(Required=Required.Always)] public long Sequence;
            /// <summary>累计购买花费和已拥有的商品编号。</summary>
            public long Spent;
            public List<string> OwnedProducts=new List<string>();
            /// <summary>最近一次有效的角色选择；空值表示免费默认角色。</summary>
            public string SelectedCharacterProductId="";
        }
        /// <summary>创建金币文件存储；未指定目录时使用应用默认目录。</summary>
        public SurvivorGoldFileStore(long playerId,string root=null)
        {
            if(playerId<=0)throw new ArgumentOutOfRangeException(nameof(playerId));
            path=Path.Combine(root??Application.persistentDataPath,"Saves","survivor-gold-"+playerId+".json");
        }
        /// <summary>读取余额；文件不存在时返回零，文件损坏时报告错误。</summary>
        public bool TryRead(out long balance,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            lock(Gate){balance=0;errorCode=SurvivorErrorCode.None;errorDetail=null;try{balance=Read().Balance;return true;}catch(Exception ex){errorCode=SurvivorErrorCode.WalletReadFailed;errorDetail=ex.Message;return false;}}
        }
        /// <summary>开始一场新对局并保留余额；旧对局的迟到操作不能再修改金币。</summary>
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
        /// <summary>为本次金币拾取生成编号；拾取成功后调用方再移除金币并确认编号。</summary>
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
        /// <summary>同时读取余额和商品所有权，避免界面显示来自不同时刻的数据。</summary>
        public bool TryReadSnapshot(out long balance,out string[] productIds,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            lock(Gate){balance=0;productIds=Array.Empty<string>();errorCode=SurvivorErrorCode.None;errorDetail=null;try{var d=Read();balance=d.Balance;productIds=d.OwnedProducts.ToArray();return true;}catch(Exception ex){errorCode=SurvivorErrorCode.WalletReadFailed;errorDetail=ex.Message;return false;}}
        }
        /// <summary>读取上次角色选择；文件损坏时不覆盖文件。</summary>
        public bool TryReadSelectedCharacter(out string productId,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            lock(Gate){productId="";errorCode=SurvivorErrorCode.None;errorDetail=null;try{productId=Read().SelectedCharacterProductId;return true;}catch(Exception ex){errorCode=SurvivorErrorCode.WalletReadFailed;errorDetail=ex.Message;return false;}}
        }
        /// <summary>检查角色是否已拥有并保存选择；写入成功后调用方再更新当前选择。</summary>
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
        /// <summary>读取已拥有的商品编号；文件损坏时报告错误。</summary>
        public bool TryReadOwned(out string[] productIds,out SurvivorErrorCode errorCode,out string errorDetail)
        {
            lock(Gate){productIds=Array.Empty<string>();errorCode=SurvivorErrorCode.None;errorDetail=null;try{productIds=Read().OwnedProducts.ToArray();return true;}catch(Exception ex){errorCode=SurvivorErrorCode.WalletReadFailed;errorDetail=ex.Message;return false;}}
        }
        /// <summary>购买商品并扣除金币；调用方须先检查商品和价格，保存失败时不会完成购买。</summary>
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
        /// <summary>先完整写入临时文件，再用它替换旧金币文件。</summary>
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
        /// <summary>检查文件格式、余额和拾取编号；文件损坏时不会另建空账本覆盖。</summary>
        private Document Read()
        {
            if(!File.Exists(path))return new Document();
            var json=JObject.Parse(File.ReadAllText(path));
            var d=json.ToObject<Document>();
            if(json.TryGetValue("SelectedCharacterProductId",out var selected)&&(selected.Type!=JTokenType.String||d.SelectedCharacterProductId==null||d.SelectedCharacterProductId.Length>96))
                throw new InvalidDataException("角色选择记录无效");
            // 新版文件必须包含购买记录；缺字段时不能当作没有购买过。
            if(d!=null&&d.Version==2&&(json["Spent"]?.Type!=JTokenType.Integer||
                json["OwnedProducts"]?.Type!=JTokenType.Array||json["OwnedProducts"].Any(x=>x.Type!=JTokenType.String)))
                throw new InvalidDataException("角色购买记录缺失或类型无效");
            if(d==null||(d.Version!=1&&d.Version!=2)||d.Balance<0||d.Sequence<0||d.ActiveRun==null||d.ActiveRun.Length>96||d.ActiveRun.Contains(":")||(d.ActiveRun.Length==0&&d.Sequence!=0))throw new InvalidDataException("幸存者金币文件无效");
            if(d.Spent<0||d.OwnedProducts==null||d.OwnedProducts.Any(x=>string.IsNullOrWhiteSpace(x)||x.Length>96)||d.OwnedProducts.Distinct(StringComparer.Ordinal).Count()!=d.OwnedProducts.Count)
                throw new InvalidDataException("角色所有权文件无效");
            // 旧文件不允许带新版消费数据；新版数据需能与余额和累计花费相互核对。
            if(d.Version==1&&(d.Sequence>d.Balance||d.Spent!=0||d.OwnedProducts.Count!=0)||
                d.Version==2&&(d.Sequence>d.Balance&&d.Sequence-d.Balance>d.Spent||d.Spent==0&&d.OwnedProducts.Count!=0||d.Spent>0&&d.OwnedProducts.Count==0))
                throw new InvalidDataException("金币消费记录无效");
            return d;
        }
    }
}
