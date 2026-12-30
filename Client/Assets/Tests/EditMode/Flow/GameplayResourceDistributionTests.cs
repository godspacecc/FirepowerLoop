using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Luban;
using NUnit.Framework;
using UnityEditor;

namespace Game.Tests
{
    /// <summary>只读正式收集设置，验证下载范围和混装边界，不构建 Bundle 或 Player。</summary>
    public sealed class GameplayResourceDistributionTests
    {
        [Test]
        public void BootIncludesSurvivorAndExcludesCampaign()
        {
            var field = typeof(Boot.ResourceBoot).GetField("StartupResourceTags", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(field.GetValue(null), Is.EqualTo(new[] { "startup", "arcade", "game-player", "survivor" }));
        }

        /// <summary>从正式收集器验证幸存者下载标签及归档玩法内容不再寻址。</summary>
        [Test]
        public void ModeSpecificDownloadsExcludeOtherModes()
        {
            var assets = CollectAssets().Cast<object>().ToDictionary(x => (string)Read(x, "Address"));
            foreach (var (address, tag) in new[] {
                ("Prefabs/UI/Home/Start", "startup"), ("Prefabs/Characters/GrayboxPlayer", "game-player"),
                ("Prefabs/SceneObjects/SurvivorFarmVisual", "survivor"),
                ("Prefabs/Characters/ZombieShambler", "arcade")
            })
                Assert.That(Tags(assets[address]), Is.EquivalentTo(new[] { tag }), address);
            Assert.That(assets.Keys.Where(address => address.StartsWith("Prefabs/UI/Arcade/", StringComparison.Ordinal)), Is.Empty);
            foreach (var address in new[] { "Prefabs/UI/Online/OnlineLogin", "Prefabs/UI/Online/OnlineRoom" })
                Assert.That(Tags(assets[address]), Is.EquivalentTo(new[] { "startup", "arcade" }), address);
            foreach (var address in new[] {
                "Art/Challenge/Crater/CraterMap", "Prefabs/UI/Challenge/ChallengeHud",
                "Prefabs/Characters/EnemyArcher", "Prefabs/Characters/EnemyBrute",
                "Prefabs/Characters/EnemyBossArcher", "Prefabs/SceneObjects/ArcadeStagePortalVisual",
                "Prefabs/SceneObjects/ArcadeRoundRewardVisual", "Prefabs/SceneObjects/ArcadeFarmVisual"
            })
                Assert.That(assets.ContainsKey(address), Is.False, address);
            var tags = assets.Values.SelectMany(asset => Tags(asset).Cast<string>());
            Assert.That(tags, Does.Not.Contain("campaign").And.Not.Contain("arcade-online"));
        }

        /// <summary>街机场景必须随街机资源下载，不再沿用已退役地图的分包标签。</summary>
        [Test]
        public void ArcadeSceneIsCollectedWithArcadeTag()
        {
            AssertTags("Scenes/TaskSampleMap", "arcade");
        }

        /// <summary>两级骷髅必须以运行时请求的地址进入街机清单，否则入场预载会失败。</summary>
        [TestCase("Prefabs/SceneObjects/ArcadeDropSkullRed")]
        [TestCase("Prefabs/SceneObjects/ArcadeDropSkullPurple")]
        public void SkullDropsAreCollectedForArcadeEntry(string address)
        {
            var asset = Find(address);
            var assetInfo = Read(asset, "AssetInfo");
            Assert.That(assetInfo.GetType().GetField("AssetPath").GetValue(assetInfo), Is.EqualTo("Assets/Game/" + address + ".prefab"));
            Assert.That(Tags(asset), Does.Contain("arcade"));
        }

        /// <summary>覆盖入场预载的全部正式掉落配置，包含不以 ArcadeDrop 命名的武器和支援资源。</summary>
        [Test]
        public void ConfiguredDropVisualsAreCollectedForArcadeEntry()
        {
            var provider = new LubanRuntimeConfigProvider(() => new Tables(name =>
                new ByteBuf(File.ReadAllBytes("Assets/Game/Config/" + name + ".bytes"))));
            Assert.That(provider.TryGetArcadeCatalog(out var catalog, out var error), Is.True, error);
            Assert.That(catalog.Drops, Is.Not.Empty);
            Assert.That(provider.TryGetSurvivor(out var survivor, out error), Is.True, error);
            var assets = CollectAssets().Cast<object>().ToDictionary(asset => (string)Read(asset, "Address"), StringComparer.Ordinal);

            var addresses = catalog.Drops.Select(drop => drop.VisualPrefabAddress)
                .Concat(new[] { survivor.ExperienceVisualPrefabAddress })
                .Where(address => !string.IsNullOrWhiteSpace(address)).Distinct().ToArray();
            Assert.That(addresses, Is.Not.Empty);
            Assert.That(addresses.Where(address => !assets.ContainsKey(address)).ToArray(), Is.Empty,
                "正式掉落配置的入场预载地址必须全部收集");
            foreach (var address in addresses)
            {
                var asset = assets[address];
                Assert.That(Tags(asset), Does.Contain("arcade"), address);
                var assetInfo = Read(asset, "AssetInfo");
                var path = (string)assetInfo.GetType().GetField("AssetPath").GetValue(assetInfo);
                var prefab = AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(path);
                Assert.That(prefab, Is.Not.Null, address);
                Assert.That(prefab.GetComponentsInChildren<UnityEngine.Renderer>(true), Is.Not.Empty, address);
            }
        }

        [Test]
        public void ArcadeEnemiesAreNotStartupAndDoNotSharePlayerBundle()
        {
            var player = Find("Prefabs/Characters/GrayboxPlayer");
            var enemy = Find("Prefabs/Characters/EnemyBasic");
            Assert.That(Tags(player), Is.EquivalentTo(new[] { "game-player" }));
            Assert.That(Tags(enemy), Does.Contain("arcade"));
            Assert.That(Tags(enemy), Does.Not.Contain("startup"));
            Assert.That(Read(enemy, "BundleName"), Is.Not.EqualTo(Read(player, "BundleName")));
        }

        /// <summary>检查幸存者实际使用的环境和支援资产，不读取旧关卡视觉配置。</summary>
        [Test]
        public void SurvivorActivationAssetsAreCollected()
        {
            var provider = new LubanRuntimeConfigProvider(() => new Tables(name =>
                new ByteBuf(File.ReadAllBytes("Assets/Game/Config/" + name + ".bytes"))));
            Assert.That(provider.TryGetArcadeCatalog(out var catalog, out var error), Is.True, error);
            Assert.That(provider.TryGetSurvivor(out var survivor, out error), Is.True, error);
            Assert.That(provider.TryGetDefense(out var defense, out error), Is.True, error);
            var medicalStation = defense.Facilities.Single(item => item.Id == "medical_station");
            var drone = catalog.SupportVisuals.Single(p => p.ProductId == "arcade.support.drone");
            foreach (var (address, tag) in new[] {
                (survivor.EnvironmentPrefabAddress, "survivor"), (drone.ActiveVisualPrefabAddress, "arcade"),
                (medicalStation.PrefabAddress, "survivor"),
                ("Prefabs/SceneObjects/ArcadeDroneExplosion", "arcade")
            })
            {
                var asset = Find(address);
                Assert.That(Tags(asset), Does.Contain(tag), address);
                var path = (string)Read(asset, "AssetInfo").GetType().GetField("AssetPath").GetValue(Read(asset, "AssetInfo"));
                Assert.That(path, Is.EqualTo("Assets/Game/" + address + ".prefab"));
                var prefab = AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(path);
                Assert.That(prefab, Is.Not.Null, address);
                Assert.That(prefab.GetComponentsInChildren<UnityEngine.Renderer>(true), Is.Not.Empty, address);
                if (address == medicalStation.PrefabAddress)
                {
                    Assert.That(prefab.GetComponentInChildren<DefenseBuildingHealthView>(true)?.IsConfigured, Is.True);
                    foreach (var renderer in prefab.GetComponentsInChildren<UnityEngine.MeshRenderer>(true))
                        Assert.That(renderer.sharedMaterial?.shader?.name, Is.EqualTo("Universal Render Pipeline/Lit"));
                }
            }
        }

        /// <summary>独立敌池实际地址及爬出依赖必须进入正式收集，不能只查闯关表。</summary>
        [Test] public void SurvivorRosterDependenciesAreCollectedBeforeEntry()
        {
            AssertTags("tbsurvivorenemy.bytes","startup");
            var provider=new LubanRuntimeConfigProvider(()=>new Tables(n=>new ByteBuf(File.ReadAllBytes("Assets/Game/Config/"+n+".bytes"))));
            Assert.That(provider.TryGetSurvivorEnemyRoster(out var roster,out var error),Is.True,error);
            var assets=CollectAssets().Cast<object>().ToDictionary(a=>(string)Read(a,"Address"),StringComparer.Ordinal);
            foreach(var row in roster.Entries)
            {
                Assert.That(provider.TryGetEnemy(row.EnemyId,out var enemy,out error),Is.True,error);
                Assert.That(assets.ContainsKey(enemy.PrefabAddress),Is.True,enemy.PrefabAddress);
                Assert.That(Tags(assets[enemy.PrefabAddress]),Does.Contain("arcade"));
                var path=(string)Read(assets[enemy.PrefabAddress],"AssetInfo").GetType().GetField("AssetPath").GetValue(Read(assets[enemy.PrefabAddress],"AssetInfo"));
                var prefab=AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(path);
                Assert.That(prefab.GetComponent<EnemyView>().ValidateGroundEntry(out error),Is.True,error);
                var dependencies=AssetDatabase.GetDependencies(path,true);
                Assert.That(dependencies,Does.Contain("Assets/Game/Art/Survivor/GroundEntry/SurvivorGroundSoil.mat"));
                Assert.That(dependencies.Any(p=>p.EndsWith("DockSeaEntry.anim",StringComparison.Ordinal)),Is.True);
            }
        }

        /// <summary>正式敌人地址的真实收集依赖必须包含采用版元素Prefab、材质、纹理和着色器。</summary>
        [Test] public void SurvivorElementDependenciesAreCollectedWithEnemyPrefabs()
        {
            var setting=AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/AssetBundleCollectorSetting.asset");
            var result=setting.GetType().GetMethod("BeginCollect").Invoke(setting,new object[]{"DefaultPackage",false,false});
            var assets=((IEnumerable)Read(result,"CollectAssets")).Cast<object>().ToDictionary(a=>(string)Read(a,"Address"),StringComparer.Ordinal);
            var report=new System.Collections.Generic.List<string>();
            foreach(var name in new[]{"ZombieShambler","ZombieGaunt","ZombieBloated"})
            {
                string address="Prefabs/Characters/"+name;Assert.That(assets.ContainsKey(address),Is.True,address);var asset=assets[address];Assert.That(Tags(asset),Does.Contain("arcade"));
                string path=(string)Read(asset,"AssetInfo").GetType().GetField("AssetPath").GetValue(Read(asset,"AssetInfo"));Assert.That(path,Is.EqualTo("Assets/Game/"+address+".prefab"));
                var dependencies=((IEnumerable)asset.GetType().GetField("DependAssets").GetValue(asset)).Cast<object>().Select(a=>(string)a.GetType().GetField("AssetPath").GetValue(a)).ToArray();
                foreach(var required in new[]{"Assets/Game/Prefabs/Combat/SurvivorEnemyElements.prefab","Assets/Game/Art/Survivor/Elements/ElementFire.mat","Assets/Game/Art/Survivor/Elements/ElementFrost.mat","Assets/Game/Art/Survivor/Elements/ElementFireSoft.png","Assets/Game/Art/Survivor/Elements/ElementFrostSoft.png"})Assert.That(dependencies,Does.Contain(required),address);
                Assert.That(dependencies.Any(p=>p.EndsWith("ParticlesUnlit.shader",StringComparison.Ordinal)),Is.True,address);
                report.Add(address+" | "+Read(asset,"BundleName")+" | "+string.Join(";",Tags(asset).Cast<string>()));report.AddRange(dependencies.Where(p=>p.Contains("SurvivorEnemyElements")||p.Contains("Survivor/Elements")||p.EndsWith("ParticlesUnlit.shader")));
            }
            string file=Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,"../..","Client/Temp/SurvivorElementVisuals-20261101/source-collection.txt"));Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllLines(file,report);
        }
        private static void AssertTags(string address, string tag) => Assert.That(Tags(Find(address)), Does.Contain(tag), address);
        private static object Read(object asset, string name) => asset.GetType().GetProperty(name).GetValue(asset);
        private static IEnumerable Tags(object asset) => (IEnumerable)Read(asset, "AssetTags");
        private static object Find(string address)
        {
            foreach (var asset in CollectAssets())
                if ((string)Read(asset, "Address") == address) return asset;
            Assert.Fail("清单缺少地址：" + address);
            return null;
        }

        /// <summary>只查询正式收集器的寻址结果，不构建资源包。</summary>
        /// <summary>旧武器不应再被幸存者、造型库或启动图标目录间接收集。</summary>
        [Test]
        public void RetiredSciFiArsenalIsNotCollected()
        {
            var roots = CollectAssets().Cast<object>()
                .Select(asset => Read(asset, "AssetInfo"))
                .Select(info => (string)info.GetType().GetField("AssetPath").GetValue(info))
                .ToArray();
            var retired = new[]
            {
                "ArcadeScifiShotgun", "ArcadeScifiPlasmaRifle", "ArcadeSpreadWeaponShared",
                "ArcadeRaygunWeaponShared", "IconWeaponRocket", "IconWeaponShotgun", "IconWeaponPlasma",
                "ArcadeFireRaygun", "ArcadeFireSpread"
            };
            Assert.That(AssetDatabase.GetDependencies(roots, true)
                .Where(path => retired.Any(name => Path.GetFileName(path).StartsWith(name, StringComparison.Ordinal))),
                Is.Empty);
            AssertTags("Prefabs/Characters/GrayboxPlayer", "game-player");
            AssertTags("Prefabs/Characters/EnemyBasic", "arcade");
            AssertTags("Prefabs/Characters/Weapons/BasicWeaponShared", "arcade");
            AssertTags("Prefabs/UI/Diagnostics/Gallery/AppearanceGallery", "development");

            var tables = new Tables(name => new ByteBuf(File.ReadAllBytes($"Assets/Game/Config/{name}.bytes")));
            foreach (var itemId in new[] { 23, 24, 25 })
                Assert.That(tables.TbItem.GetOrDefault(itemId), Is.Null, itemId.ToString());
        }

        private static IEnumerable CollectAssets()
        {
            var setting = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/AssetBundleCollectorSetting.asset");
            var result = setting.GetType().GetMethod("BeginCollect").Invoke(setting, new object[] { "DefaultPackage", true, false });
            return (IEnumerable)Read(result, "CollectAssets");
        }
    }
}
