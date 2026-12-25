using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections;
using NUnit.Framework;
using QFramework;
using Luban;
using UnityEngine;
using UnityEditor;
using UnityEngine.TestTools;
namespace Game.Tests
{
    /// <summary>角色购买业务、真实人物绑定和真实收集器的限定检查。</summary>
    public sealed class SurvivorCharacterTests
    {
        /// <summary>钱包与角色账户由独立经济系统持有，交易通过唯一账本提交。</summary>
        [Test] public void EconomySystemOwnsPersistentCharacterOperations()
        {
            var economyType=typeof(SurvivorSystem).Assembly.GetType("Game.SurvivorEconomySystem");
            Assert.That(economyType,Is.Not.Null,"钱包和角色商店需要独立的命令式经济 System");
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            Assert.That(typeof(SurvivorSystem).GetField("goldStore",flags),Is.Null,"战斗 System 不再持有持久账本");
            var root=Path.Combine(Path.GetTempPath(),"SurvivorEconomy-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root,"Saves"));
            var path=Path.Combine(root,"Saves","survivor-gold-1.json");
            try
            {
                File.WriteAllText(path,"{\"Version\":1,\"Balance\":100,\"ActiveRun\":\"run\",\"Sequence\":0}");
                var architecture=new Game();var model=new SurvivorModel();architecture.RegisterModel(model);
                architecture.RegisterUtility<IRuntimeConfigProvider>(new LubanRuntimeConfigProvider(()=>new Tables(n=>new ByteBuf(File.ReadAllBytes(Path.Combine(Application.dataPath,"Game/Config",n+".bytes"))))));
                var economy=Activator.CreateInstance(economyType);
                ((ICanSetArchitecture)economy).SetArchitecture(architecture);
                economyType.GetField("goldStore",flags).SetValue(economy,new SurvivorGoldFileStore(1,root));

                var readArgs=new object[]{null,SurvivorErrorCode.None,null};
                Assert.That((bool)economyType.GetMethod("TryReadCharacterShop").Invoke(economy,readArgs),Is.True,readArgs[2]?.ToString());
                var shop=(SurvivorCharacterShopSnapshot)readArgs[0];
                var product=shop.Products.Single(p=>p.AppearanceId==1);
                var purchaseArgs=new object[]{product.Id,SurvivorErrorCode.None,null};
                Assert.That((bool)economyType.GetMethod("TryPurchaseCharacter").Invoke(economy,purchaseArgs),Is.True,purchaseArgs[2]?.ToString());
                var selectArgs=new object[]{1,SurvivorErrorCode.None,null};
                Assert.That((bool)economyType.GetMethod("TrySelectCharacter").Invoke(economy,selectArgs),Is.True,selectArgs[2]?.ToString());
                Assert.That(model.GoldBalance,Is.EqualTo(50));Assert.That(model.SelectedCharacter,Is.EqualTo(1));
            }
            finally{if(Directory.Exists(root))Directory.Delete(root,true);}
        }
        /// <summary>角色选择跨系统实例恢复，保存失败不改变选中项，失效商品回到免费默认角色。</summary>
        [Test] public void RememberedCharacterRestoresAcrossSessionsAndRejectsFailedWrites()
        {
            var root=Path.Combine(Path.GetTempPath(),"RememberCharacter-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root,"Saves"));var path=Path.Combine(root,"Saves","survivor-gold-1.json");
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            try{
                File.WriteAllText(path,"{\"Version\":1,\"Balance\":1000,\"ActiveRun\":\"run\",\"Sequence\":0}");
                var arch=new Game();var model=new SurvivorModel();arch.RegisterModel(model);
                arch.RegisterUtility<IRuntimeConfigProvider>(new LubanRuntimeConfigProvider(()=>new Tables(n=>new ByteBuf(File.ReadAllBytes(Path.Combine(Application.dataPath,"Game/Config",n+".bytes"))))));
                arch.RegisterSystem(new SurvivorStatusEffectSystem());
                var system=new SurvivorSystem();((ICanSetArchitecture)system).SetArchitecture(arch);
                var economy=new SurvivorEconomySystem();((ICanSetArchitecture)economy).SetArchitecture(arch);typeof(SurvivorEconomySystem).GetField("goldStore",flags).SetValue(economy,new SurvivorGoldFileStore(1,root));
                Assert.That(economy.TryReadCharacterShop(out var shop,out var errorCode,out var errorDetail),Is.True,errorDetail);var chosen=shop.Products.First(p=>p.AppearanceId==1);
                Assert.That(economy.TryRestoreSelectedCharacter(out errorCode,out errorDetail),Is.True,errorDetail);Assert.That(model.SelectedCharacter,Is.Zero,"旧账本缺少偏好时默认角色");
                Assert.That(economy.TryPurchaseCharacter(chosen.Id,out errorCode,out errorDetail),Is.True,errorDetail);Assert.That(economy.TrySelectCharacter(1,out errorCode,out errorDetail),Is.True,errorDetail);
                var restore=typeof(SurvivorEconomySystem).GetMethod("TryRestoreSelectedCharacter");Assert.That(restore,Is.Not.Null,"尚未提供跨会话恢复");
                var next=new SurvivorEconomySystem();((ICanSetArchitecture)next).SetArchitecture(arch);typeof(SurvivorEconomySystem).GetField("goldStore",flags).SetValue(next,new SurvivorGoldFileStore(1,root));model.SelectedCharacter=0;
                Assert.That(restore.Invoke(next,new object[]{SurvivorErrorCode.None,null}),Is.True);Assert.That(model.SelectedCharacter,Is.EqualTo(1));
                var saved=File.ReadAllText(path);Assert.That(next.TrySelectCharacter(9,out errorCode,out errorDetail),Is.False);Assert.That(File.ReadAllText(path),Is.EqualTo(saved));
                try
                {
                    File.SetAttributes(path, FileAttributes.ReadOnly);
                    LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"\[SurvivorEconomySystem\] SelectCharacter/WalletTransactionFailed:"));
                    Assert.That(next.TrySelectCharacter(0, out errorCode, out errorDetail), Is.False);
                    Assert.That(model.SelectedCharacter, Is.EqualTo(1));
                    Assert.That(File.ReadAllText(path), Is.EqualTo(saved));
                }
                finally{File.SetAttributes(path,FileAttributes.Normal);}
                var document=Newtonsoft.Json.Linq.JObject.Parse(saved);document["SelectedCharacterProductId"]=shop.Products.First(p=>p.AppearanceId==9).Id;File.WriteAllText(path,document.ToString());
                Assert.That(restore.Invoke(next,new object[]{SurvivorErrorCode.None,null}),Is.True);Assert.That(model.SelectedCharacter,Is.Zero,"未拥有商品不能恢复为选中项");
                document["SelectedCharacterProductId"]="removed.product";File.WriteAllText(path,document.ToString());
                Assert.That(restore.Invoke(next,new object[]{SurvivorErrorCode.None,null}),Is.True);Assert.That(model.SelectedCharacter,Is.Zero);
                Assert.That(next.TrySelectCharacter(0,out errorCode,out errorDetail),Is.True,errorDetail);model.SelectedCharacter=1;
                Assert.That(restore.Invoke(next,new object[]{SurvivorErrorCode.None,null}),Is.True);Assert.That(model.SelectedCharacter,Is.Zero,"默认角色也要记住");
            }finally{if(File.Exists(path))File.SetAttributes(path,FileAttributes.Normal);if(Directory.Exists(root))Directory.Delete(root,true);}
        }
        [Test] public void PurchaseSelectionAndStopUseAuthoritativeCatalog()
        {
            var root=Path.Combine(Path.GetTempPath(),"CharacterBusiness-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root,"Saves"));
            try {
                File.WriteAllText(Path.Combine(root,"Saves","survivor-gold-1.json"),"{\"Version\":1,\"Balance\":100,\"ActiveRun\":\"run\",\"Sequence\":0}");
                var arch=new Game();var model=new SurvivorModel();arch.RegisterModel(model);
                arch.RegisterUtility<IRuntimeConfigProvider>(new LubanRuntimeConfigProvider(()=>new Tables(n=>new ByteBuf(File.ReadAllBytes(Path.Combine(Application.dataPath,"Game/Config",n+".bytes"))))));
                arch.RegisterSystem(new SurvivorStatusEffectSystem());
                var system=new SurvivorSystem();((ICanSetArchitecture)system).SetArchitecture(arch);
                var economy=new SurvivorEconomySystem();((ICanSetArchitecture)economy).SetArchitecture(arch);
                typeof(SurvivorEconomySystem).GetField("goldStore",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(economy,new SurvivorGoldFileStore(1,root));
                Assert.That(economy.TryReadCharacterShop(out var shop,out var errorCode,out var errorDetail),Is.True,errorDetail);
                Assert.That(shop.Products.Select(p=>p.AppearanceId),Is.EqualTo(new[]{1,7,3,4,9}));
                Assert.That(shop.Products.Select(p=>p.Price),Is.EqualTo(new long[]{50,100,150,200,300}));
                Assert.That(economy.TrySelectCharacter(0,out errorCode,out errorDetail),Is.True,errorDetail);
                Assert.That(economy.TrySelectCharacter(9,out errorCode,out errorDetail),Is.False);Assert.That(errorCode,Is.EqualTo(SurvivorErrorCode.CharacterNotOwned));
                Assert.That(economy.TryPurchaseCharacter("invalid",out errorCode,out errorDetail),Is.False);Assert.That(errorCode,Is.EqualTo(SurvivorErrorCode.CharacterUnknown));
                Assert.That(economy.TryPurchaseCharacter("survivor.character.9",out errorCode,out errorDetail),Is.False);Assert.That(errorCode,Is.EqualTo(SurvivorErrorCode.WalletInsufficient));
                Assert.That(economy.TryPurchaseCharacter("survivor.character.1",out errorCode,out errorDetail),Is.True,errorDetail);
                Assert.That(economy.TryPurchaseCharacter("survivor.character.1",out errorCode,out errorDetail),Is.True,errorDetail);
                Assert.That(economy.TrySelectCharacter(1,out errorCode,out errorDetail),Is.True,errorDetail);
                system.Stop();Assert.That(model.SelectedCharacter,Is.EqualTo(1));
                Assert.That(economy.TrySelectCharacter(model.SelectedCharacter,out errorCode,out errorDetail),Is.True,errorDetail);
                Assert.That(economy.TryReadCharacterShop(out shop,out errorCode,out errorDetail),Is.True,errorDetail);Assert.That(shop.Balance,Is.EqualTo(50));
            } finally {Directory.Delete(root,true);}
        }
        /// <summary>购买末尾角色后立即前置，多次购买仍保持组内配置顺序；重读保持一致。</summary>
        [Test] public void OwnedCharactersComeFirstWithoutChangingOrderWithinGroups()
        {
            var root=Path.Combine(Path.GetTempPath(),"CharacterOrder-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root,"Saves"));
            try{
                File.WriteAllText(Path.Combine(root,"Saves","survivor-gold-1.json"),"{\"Version\":1,\"Balance\":1000,\"ActiveRun\":\"run\",\"Sequence\":0}");
                var arch=new Game();arch.RegisterModel(new SurvivorModel());
                arch.RegisterUtility<IRuntimeConfigProvider>(new LubanRuntimeConfigProvider(()=>new Tables(n=>new ByteBuf(File.ReadAllBytes(Path.Combine(Application.dataPath,"Game/Config",n+".bytes"))))));
                arch.RegisterSystem(new SurvivorStatusEffectSystem());
                var system=new SurvivorSystem();((ICanSetArchitecture)system).SetArchitecture(arch);
                var economy=new SurvivorEconomySystem();((ICanSetArchitecture)economy).SetArchitecture(arch);
                typeof(SurvivorEconomySystem).GetField("goldStore",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(economy,new SurvivorGoldFileStore(1,root));
                Assert.That(economy.TryReadCharacterShop(out var snapshot,out var errorCode,out var errorDetail),Is.True,errorDetail);
                Assert.That(snapshot.Products.Select(p=>p.AppearanceId),Is.EqualTo(new[]{1,7,3,4,9}));
                Assert.That(economy.TryPurchaseCharacter("survivor.character.9",out errorCode,out errorDetail),Is.True,errorDetail);
                Assert.That(economy.TryReadCharacterShop(out snapshot,out errorCode,out errorDetail),Is.True,errorDetail);
                Assert.That(snapshot.Products.Select(p=>p.AppearanceId),Is.EqualTo(new[]{9,1,7,3,4}));
                Assert.That(economy.TryPurchaseCharacter("survivor.character.7",out errorCode,out errorDetail),Is.True,errorDetail);
                Assert.That(economy.TryReadCharacterShop(out snapshot,out errorCode,out errorDetail),Is.True,errorDetail);
                Assert.That(snapshot.Products.Select(p=>p.AppearanceId),Is.EqualTo(new[]{7,9,1,3,4}));
                Assert.That(snapshot.Products.Select(p=>p.Owned),Is.EqualTo(new[]{true,true,false,false,false}));
                Assert.That(economy.TryReadCharacterShop(out var again,out errorCode,out errorDetail),Is.True,errorDetail);
                Assert.That(again.Products.Select(p=>p.Id),Is.EqualTo(snapshot.Products.Select(p=>p.Id)));
                Assert.That(again.Balance,Is.EqualTo(600));
            }finally{Directory.Delete(root,true);}
        }
        [Test] public void RealPlayerWholeBodiesApplyWithoutChangingScale()
        {
            string path=AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("GrayboxPlayer t:Prefab").First());
            var instance=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            try {
                var appearance=instance.GetComponentInChildren<ClothingAppearanceView>(true);Assert.That(appearance,Is.Not.Null);
                var scale=instance.transform.localScale;
                foreach(int id in new[]{1,7,3,4,9,0})Assert.That(appearance.ApplyWholeBody(id),Is.True,id.ToString());
                Assert.That(instance.transform.localScale,Is.EqualTo(scale));
            } finally {UnityEngine.Object.DestroyImmediate(instance);}
        }
        [Test] public void CharacterTableIsReallyCollectedForStartup()
        {
            var setting=AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/AssetBundleCollectorSetting.asset");
            var result=setting.GetType().GetMethod("BeginCollect").Invoke(setting,new object[]{"DefaultPackage",true,false});
            var assets=(IEnumerable)result.GetType().GetProperty("CollectAssets").GetValue(result);
            int matches=0;
            foreach(var asset in assets) {
                var type=asset.GetType();var address=(string)type.GetProperty("Address").GetValue(asset);
                if(address!="tbsurvivorcharacter.bytes")continue;
                matches++;Assert.That((IEnumerable)type.GetProperty("AssetTags").GetValue(asset),Does.Contain("startup"));
            }
            Assert.That(matches,Is.EqualTo(1));
        }
    }
}

