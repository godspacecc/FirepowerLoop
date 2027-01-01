using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
namespace Game.Tests
{
    /// <summary>只读取正式资源，验证反序列化后的生成View及本地化职责。</summary>
    public sealed class SurvivorUiTests
    {
        private const string Root="Assets/Game/Prefabs/UI/Survivor/";

        /// <summary>设施面板按建筑施工、研究、升级和拆除状态切换操作。</summary>
        [Test]
        public void DefenseHudShowsActionsForSelectedBuildingAndPlacement()
        {
            const BindingFlags instanceFlags = BindingFlags.Instance | BindingFlags.NonPublic;
            var architectureField = typeof(QFramework.Architecture<Game>).GetField(
                "mArchitecture", BindingFlags.Static | BindingFlags.NonPublic);
            var previousArchitecture = architectureField.GetValue(null);
            var previousLoader = ResourceLoader.Current;
            GameObject instance = null;
            try
            {
                var provider = new LubanRuntimeConfigProvider(() => new Tables(name =>
                    new Luban.ByteBuf(System.IO.File.ReadAllBytes("Assets/Game/Config/" + name + ".bytes"))));
                Assert.That(provider.TryGetDefense(out var catalog, out var error), Is.True, error);
                ResourceLoader.Use(new LocalizationAssetResourceLoader());
                var architecture = new Game();
                architectureField.SetValue(null, architecture);
                architecture.RegisterModel(new LocalizationModel());
                var localization = new LocalizationUtility(false);
                localization.LoadFromJson("zh-CN", System.IO.File.ReadAllText("Assets/Game/Config/Localization/zh-CN.json"));
                architecture.RegisterUtility(localization);

                var run = new DefenseRunModel { MapId = catalog.Rule.MapId };
                var facilities = new DefenseFacilityModel();
                var research = new DefenseResearchModel();
                var wave = new DefenseWaveModel();
                architecture.RegisterModel(run);
                architecture.RegisterModel(facilities);
                architecture.RegisterModel(research);
                architecture.RegisterModel(wave);
                var facilitySystem = new DefenseFacilitySystem();
                var researchSystem = new DefenseResearchSystem();
                architecture.RegisterSystem(facilitySystem);
                architecture.RegisterSystem(researchSystem);
                facilitySystem.Configure(catalog);
                researchSystem.Configure(catalog);

                instance = Object.Instantiate(Bound<DefenseHudUI>(Root + "DefenseHud.prefab").gameObject);
                var ui = instance.GetComponent<DefenseHudUI>();
                var collector = instance.GetComponent<ReferenceCollector>();
                Assert.That(ui.FacilityPanel, Is.Not.Null);
                Assert.That(collector.Get<GameObject>(nameof(DefenseHudUI.FacilityPanel)), Is.SameAs(ui.FacilityPanel));
                Assert.That(ui.FacilityPanel.activeSelf, Is.False);
                Assert.That(ui.BtnCraft.transform.parent, Is.SameAs(ui.BtnBarricade.transform.parent));
                Assert.That(ui.BtnCraft.transform.IsChildOf(ui.BuildViewport.transform), Is.True);
                Assert.That(ui.BtnUse.transform.IsChildOf(ui.BuildViewport.transform), Is.False);
                Assert.That(ui.BtnUse.transform.parent.parent, Is.SameAs(ui.FacilityPanel.transform.parent));
                Assert.That(ui.BuildViewport.gameObject.activeSelf, Is.False);
                Assert.That(ui.BtnBuildMenu.gameObject.activeSelf, Is.True);
                Assert.That(ui.BaseText.gameObject.activeSelf, Is.False);
                var viewport = (RectTransform)ui.BuildViewport.transform;
                var buildButton = (RectTransform)ui.BtnBuildMenu.transform;
                Assert.That(viewport.anchorMax, Is.EqualTo(Vector2.one));
                Assert.That(viewport.anchoredPosition.x, Is.EqualTo(buildButton.anchoredPosition.x));
                Assert.That(viewport.anchoredPosition.y, Is.LessThan(buildButton.anchoredPosition.y - buildButton.rect.height));
                var survivorHud = Bound<SurvivorHudUI>(Root + "SurvivorHud.prefab");
                var gold = survivorHud.ScoreText.rectTransform;
                Assert.That(ui.SupplyText.rectTransform.anchorMax, Is.EqualTo(gold.anchorMax));
                Assert.That(ui.SupplyText.rectTransform.anchoredPosition.x, Is.EqualTo(gold.anchoredPosition.x));
                Assert.That(ui.SupplyText.rectTransform.anchoredPosition.y, Is.EqualTo(gold.anchoredPosition.y - gold.rect.height));
                Assert.That(ui.WaveText.rectTransform.anchoredPosition.x, Is.Zero);
                Assert.That(((RectTransform)ui.WaveText.transform.parent).anchorMax.x, Is.EqualTo(.5f));
                Assert.That(collector.Get<TextMeshProUGUI>(nameof(DefenseHudUI.EvacuateText)), Is.SameAs(ui.EvacuateText));
                Assert.That(ui.EvacuateText, Is.Not.Null);
                Assert.That(collector.Get<TextMeshProUGUI>(nameof(DefenseHudUI.RepairText)), Is.SameAs(ui.RepairText));
                foreach (var button in new[] { ui.BtnDemolish, ui.BtnRebuildBase, ui.BtnConfirmDemolition,
                             ui.BtnCancelDemolition, ui.BtnEvacuate, ui.BtnRepair })
                {
                    Assert.That(button, Is.Not.Null);
                    Assert.That(collector.Get<UnityEngine.UI.Button>(button.name), Is.SameAs(button));
                    Assert.That(button.gameObject.activeSelf, Is.False);
                }
                var controller = new DefenseHudUICtrl();
                typeof(BaseUICtrl).GetField("BaseUI", instanceFlags).SetValue(controller, ui);
                typeof(DefenseHudUICtrl).GetField("config", instanceFlags).SetValue(controller, catalog);
                var refresh = typeof(DefenseHudUICtrl).GetMethod("RefreshFacility", instanceFlags);
                var barricadeRect = (RectTransform)ui.BtnBarricade.transform;
                var turretRect = (RectTransform)ui.BtnTurret.transform;
                float rowStep = barricadeRect.anchoredPosition.y - turretRect.anchoredPosition.y;
                typeof(DefenseHudUICtrl).GetField("buildMenuRowStep", instanceFlags).SetValue(controller, rowStep);
                run.BaseHealth = 1;
                typeof(DefenseHudUICtrl).GetMethod("RefreshBuildOptions", instanceFlags)
                    .Invoke(controller, new object[] { false });
                var setMenuOpen = typeof(DefenseHudUICtrl).GetMethod("SetBuildMenuOpen", instanceFlags);
                setMenuOpen.Invoke(controller, new object[] { true, false });
                Assert.That(ui.BtnTurret.gameObject.activeInHierarchy, Is.False);
                Assert.That(ui.BtnBarricade.gameObject.activeInHierarchy, Is.True);
                Assert.That(ui.BtnCraft.gameObject.activeInHierarchy, Is.True);
                Assert.That(((RectTransform)ui.BtnCraft.transform).anchoredPosition.y, Is.EqualTo(-rowStep));
                bool workshopEnabled = catalog.Facilities.Any(item => item.Id == DefenseWorkshopSystem.FacilityId);
                Assert.That(ui.BtnBuildWorkshop.gameObject.activeInHierarchy, Is.EqualTo(workshopEnabled));
                if (workshopEnabled)
                    Assert.That(((RectTransform)ui.BtnBuildWorkshop.transform).anchoredPosition.y, Is.EqualTo(-2 * rowStep));
                float expectedHeight = barricadeRect.rect.height + (workshopEnabled ? 2 : 1) * rowStep;
                Assert.That(viewport.rect.height, Is.EqualTo(expectedHeight).Within(.001f));
                Assert.That(catalog.Facilities.Any(item => item.Id == "turret"), Is.False);
                Assert.That(catalog.FacilityLevels.Any(item => item.FacilityId == "turret"), Is.False);
                Assert.That(catalog.Researches.Any(item => item.Id.StartsWith("research.turret.")), Is.False);
                Assert.That(researchSystem.TryResearchNext("turret"), Is.False);
                Assert.That(ui.BuildViewport.blocksRaycasts, Is.True);
                setMenuOpen.Invoke(controller, new object[] { false, false });
                Assert.That(ui.BtnCraft.gameObject.activeInHierarchy, Is.False);
                Assert.That(ui.BuildViewport.blocksRaycasts, Is.False);
                run.BaseHealth = 0;

                // 单独提供一个可研究的炮塔测试目录，保留研究、升级和维修面板覆盖。
                catalog.Facilities = catalog.Facilities.Append(new DefenseFacilityDefinition(
                    "turret", "ui.defense.turret", "", "Attack", 3, "building_material:20", true, 5, 0, 0)).ToArray();
                catalog.FacilityLevels = catalog.FacilityLevels.Concat(new[]
                {
                    new DefenseFacilityLevelDefinition("turret.1", "turret", 1, "", "", 150, 0, 0, 0, 0),
                    new DefenseFacilityLevelDefinition("turret.2", "turret", 2, "test.turret.2", "building_material:25", 180, 0, 0, 0, 5),
                    new DefenseFacilityLevelDefinition("turret.3", "turret", 3, "test.turret.3", "building_material:40", 220, 0, 0, 0, 5)
                }).ToArray();
                catalog.Researches = catalog.Researches.Concat(new[]
                {
                    new DefenseResearchDefinition("test.turret.2", "ui.defense.research_turret_level2", "building_material:30", 8),
                    new DefenseResearchDefinition("test.turret.3", "ui.defense.research_turret_level3", "building_material:30", 8)
                }).ToArray();

                void CheckActions(DefenseFacilityState selectedFacility, int materials,
                    params UnityEngine.UI.Button[] visible)
                {
                    refresh.Invoke(controller, new object[] { selectedFacility, false, true, materials });
                    foreach (var button in new[] { ui.BtnResearch, ui.BtnUpgrade,
                                 ui.BtnDemolish, ui.BtnRebuildBase, ui.BtnConfirmDemolition, ui.BtnCancelDemolition, ui.BtnRepair })
                        Assert.That(button.gameObject.activeInHierarchy, Is.EqualTo(System.Array.IndexOf(visible, button) >= 0),
                            button.name);
                    Assert.That(ui.BtnUse.gameObject.activeInHierarchy, Is.False);
                    Assert.That(ui.BtnCraft.gameObject.activeInHierarchy, Is.False);
                }

                CheckActions(null, 100);
                var construction = new DefenseFacilityState { InstanceId = "building", FacilityId = "turret", BuildRemainingSeconds = 3.1f };
                CheckActions(construction, 100);
                Assert.That(ui.PointText.text, Does.EndWith(Loc.T("ui.defense.building", 4)));
                var selection = typeof(DefenseHudUICtrl).GetField("placement", instanceFlags);
                selection.SetValue(controller, "turret");
                CheckActions(null, 100, ui.BtnCancelDemolition);
                Assert.That(ui.PointText.text, Is.EqualTo(Loc.T("ui.defense.placement_hint", Loc.T("ui.defense.turret"))));
                selection.SetValue(controller, null);
                var tower = new DefenseFacilityState { InstanceId = "tower", FacilityId = "turret", Level = 1, Health = 150, MaxHealth = 150 };
                facilities.Facilities.Add(tower.InstanceId, tower);
                CheckActions(tower, 100, ui.BtnResearch);
                Assert.That(ui.BtnResearch.interactable, Is.True);

                string researchId = researchSystem.GetNextResearch("turret").Id;
                research.PendingResearchId = researchId;
                research.RemainingSeconds = 5f;
                CheckActions(tower, 100, ui.BtnResearch);
                Assert.That(ui.ResearchText.text, Is.EqualTo(Loc.T("ui.defense.researching", 5)));
                Assert.That(ui.BtnResearch.interactable, Is.False);
                researchSystem.Tick(5f);
                CheckActions(tower, 0, ui.BtnUpgrade);
                Assert.That(ui.BtnUpgrade.interactable, Is.False);
                CheckActions(tower, 100, ui.BtnUpgrade);
                Assert.That(ui.BtnUpgrade.interactable, Is.True);

                tower.UpgradeRemainingSeconds = 2f;
                CheckActions(tower, 100, ui.BtnUpgrade);
                Assert.That(ui.UpgradeText.text, Is.EqualTo(Loc.T("ui.defense.upgrading", 2)));
                Assert.That(ui.BtnUpgrade.interactable, Is.False);
                tower.UpgradeRemainingSeconds = 0f;
                tower.Level = 2;
                CheckActions(tower, 100, ui.BtnResearch);
                tower.Level = 3;
                CheckActions(tower, 100);
                CheckActions(null, 100);
                CheckActions(tower, 100);

                architecture.RegisterModel(new SurvivorPlayerModel());
                architecture.GetModel<SurvivorPlayerModel>().Health = 100;
                architecture.RegisterSystem(new SurvivorPlayerSystem());
                run.Phase = DefenseRunPhase.Playing;
                wave.Phase = DefenseWavePhase.Rest;
                tower.Level = 2;
                tower.Health = 108;
                tower.MaxHealth = 180;
                CheckActions(tower, 100, ui.BtnResearch, ui.BtnDemolish, ui.BtnRepair);
                Assert.That(ui.DemolishText.text, Is.EqualTo(Loc.T("ui.defense.demolish_refund", 27)));
                Assert.That(ui.RepairText.text, Is.EqualTo(Loc.T("ui.defense.repair_cost", 18)));
                Assert.That(ui.PointText.text, Does.Contain("2.0"));
                Assert.That(ui.BtnRepair.interactable, Is.True);
                CheckActions(tower, 17, ui.BtnResearch, ui.BtnDemolish, ui.BtnRepair);
                Assert.That(ui.BtnRepair.interactable, Is.False);
                tower.RepairRemainingSeconds = 1f;
                CheckActions(tower, 100, ui.BtnDemolish, ui.BtnRepair);
                Assert.That(ui.RepairText.text, Is.EqualTo(Loc.T("ui.defense.repairing", 1f)));
                Assert.That(ui.BtnRepair.interactable, Is.False);
                tower.RepairRemainingSeconds = 0f;

                var pending = typeof(DefenseHudUICtrl).GetField("pendingDemolition", instanceFlags);
                pending.SetValue(controller, tower.InstanceId);
                CheckActions(tower, 100, ui.BtnConfirmDemolition, ui.BtnCancelDemolition);
                Assert.That(ui.PointText.text, Is.EqualTo(Loc.T("ui.defense.demolish_prompt", Loc.T("ui.defense.turret"), 27)));

                wave.Phase = DefenseWavePhase.Assault;
                CheckActions(tower, 100, ui.BtnResearch, ui.BtnRepair);
                Assert.That(pending.GetValue(controller), Is.Null);
            }
            finally
            {
                if (instance != null) Object.DestroyImmediate(instance);
                architectureField.SetValue(null, previousArchitecture);
                ResourceLoader.Use(previousLoader);
            }
        }

        /// <summary>元素弹头条件、强度和三选一说明完整容纳于既有正式卡片。</summary>
        [Test] public void ElementDescriptionsFitExistingCardsInBothLanguages()
        {
            var go=Object.Instantiate(Bound<SurvivorUpgradeBoxUI>(Root+"Box/SurvivorUpgrade.prefab").gameObject);
            try
            {
                var ui=go.GetComponent<SurvivorUpgradeBoxUI>();
                foreach(var language in new[]{"zh-CN","en-US"})
                {
                    Assert.That(RuntimeJson.TryParseStringTable(System.IO.File.ReadAllText("Assets/Game/Config/Localization/"+language+".json"),out var table),Is.True);
                    foreach(var kind in new[]{"Fire","Frost"})
                    {
                        string title=table["ui.survivor.modifier."+kind];
                        Assert.That(ui.TitleText.GetPreferredValues(title,ui.TitleText.rectTransform.rect.width,float.PositiveInfinity).y,Is.LessThanOrEqualTo(ui.TitleText.rectTransform.rect.height),title);
                        foreach(var level in new[]{new[]{0,20},new[]{30,40}})
                        {
                            string value=string.Format(table["ui.survivor.modifier."+kind+".detail"],kind=="Fire"?3:2,level[0],level[1]);
                            Assert.That(ui.DetailText.GetPreferredValues(value,ui.DetailText.rectTransform.rect.width,float.PositiveInfinity).y,Is.LessThanOrEqualTo(ui.DetailText.rectTransform.rect.height),value);
                        }
                    }
                }
            }finally{Object.DestroyImmediate(go);}
        }
        /// <summary>三类恢复首级与末级条件和比例完整容纳于正式卡片，不改变布局。</summary>
        [Test] public void RecoveryDescriptionsFitExistingCardsInBothLanguages()
        {
            var instance=Object.Instantiate(Bound<SurvivorUpgradeBoxUI>(Root+"Box/SurvivorUpgrade.prefab").gameObject);
            try
            {
                var ui=instance.GetComponent<SurvivorUpgradeBoxUI>();
                foreach(var language in new[]{"zh-CN","en-US"})
                {
                    Assert.That(RuntimeJson.TryParseStringTable(System.IO.File.ReadAllText("Assets/Game/Config/Localization/"+language+".json"),out var table),Is.True);
                    foreach(var row in new[]{new[]{"RecoveryStill","Still","2","1","5"},new[]{"RecoverySafe","Safe","5","0.6","3"},new[]{"RecoveryAlways","Always","0","0.3","1.5"}})
                    {
                        var title=table["ui.survivor.upgrade."+row[0]+".title"];
                        Assert.That(ui.TitleText.GetPreferredValues(title,ui.TitleText.rectTransform.rect.width,float.PositiveInfinity).y,Is.LessThanOrEqualTo(ui.TitleText.rectTransform.rect.height),title);
                        foreach(var level in new[]{new[]{"0",row[3]},new[]{"1.2",row[4]}})
                        {
                            var value=string.Format(table["ui.survivor.upgrade.Recovery"+row[1]+".detail"],row[2],level[0],level[1]);
                            Assert.That(ui.DetailText.GetPreferredValues(value,ui.DetailText.rectTransform.rect.width,float.PositiveInfinity).y,Is.LessThanOrEqualTo(ui.DetailText.rectTransform.rect.height),value);
                        }
                    }
                }
            }finally{Object.DestroyImmediate(instance);}
        }
        /// <summary>入口引用必须由正式生成器反序列化回绑，静态标签不混入动态余额。</summary>
        [Test] public void GoldEntryHasGeneratedReferencesAndDynamicBalance()
        {
            var ui=Bound<SurvivorEntryUI>(Root+"SurvivorEntry.prefab");
            Assert.That(ui.BalanceText,Is.Not.Null);Assert.That(ui.ErrorText,Is.Not.Null);
            Assert.That(ui.BtnStart,Is.Not.Null);Assert.That(ui.BtnBack,Is.Not.Null);
            Assert.That(ui.BalanceText.GetComponent<LocalizedText>(),Is.Null);
        }
        /// <summary>新强化只复用既有卡片，实际容量与换弹单位必须完整放入说明区。</summary>
        [Test] public void RifleUpgradeTextFitsExistingCard()
        {
            var instance=Object.Instantiate(Bound<SurvivorUpgradeBoxUI>(Root+"Box/SurvivorUpgrade.prefab").gameObject);
            try
            {
                var text=instance.GetComponent<SurvivorUpgradeBoxUI>().DetailText;
                foreach(var language in new[]{"zh-CN","en-US"})
                {
                    Assert.That(RuntimeJson.TryParseStringTable(System.IO.File.ReadAllText("Assets/Game/Config/Localization/"+language+".json"),out var table),Is.True);
                    Assert.That(table["ui.survivor.upgrade.Magazine.title"],Is.Not.Empty);Assert.That(table["ui.survivor.upgrade.Reload.title"],Is.Not.Empty);
                    foreach(var value in new[]{string.Format(table["ui.survivor.upgrade.magazine_detail"],"30","33","3"),string.Format(table["ui.survivor.upgrade.reload_detail"],"2","1.8","0.2")})
                        Assert.That(text.GetPreferredValues(value,text.rectTransform.rect.width,float.PositiveInfinity).y,Is.LessThanOrEqualTo(text.rectTransform.rect.height),value);
                }
            }finally{Object.DestroyImmediate(instance);}
        }
        /// <summary>已发布的拾取文案带实际距离和单位，并能放入现有卡片说明区域。</summary>
        [Test] public void PickupDetailsFitExistingCardInBothLanguages()
        {
            var source=Bound<SurvivorUpgradeBoxUI>(Root+"Box/SurvivorUpgrade.prefab");
            var instance=Object.Instantiate(source.gameObject);
            try
            {
                var text=instance.GetComponent<SurvivorUpgradeBoxUI>().DetailText;
                foreach(var language in new[]{"zh-CN","en-US"})
                {
                    Assert.That(RuntimeJson.TryParseStringTable(System.IO.File.ReadAllText("Assets/Game/Config/Localization/"+language+".json"),out var table),Is.True);
                    foreach(var current in new[]{2d,4.75d})
                    {
                        var value=string.Format(table["ui.survivor.upgrade.pickup_detail"],current.ToString("0.##"),(current+.25).ToString("0.##"),"0.25");
                        Assert.That(value,Does.Contain(language=="zh-CN"?"米":" m"));Assert.That(value,Does.Contain("0.25"));
                        var size=text.GetPreferredValues(value,text.rectTransform.rect.width,float.PositiveInfinity);
                        Assert.That(size.y,Is.LessThanOrEqualTo(text.rectTransform.rect.height),value);
                    }
                }
            }finally{Object.DestroyImmediate(instance);}
        }
        [Test] public void WeaponModifierDescriptionsFitExistingCardsInBothLanguages()
        {
            var go=Object.Instantiate(Bound<SurvivorUpgradeBoxUI>(Root+"Box/SurvivorUpgrade.prefab").gameObject);
            try {
                var text=go.GetComponent<SurvivorUpgradeBoxUI>().DetailText;
                foreach(var language in new[]{"zh-CN","en-US"})
                {
                    Assert.That(RuntimeJson.TryParseStringTable(System.IO.File.ReadAllText("Assets/Game/Config/Localization/"+language+".json"),out var table),Is.True);
                    foreach(var kind in new[]{"Pierce","Explosion","Split","Multishot"})
                    {
                        var value=string.Format(table["ui.survivor.modifier."+kind+".detail"],2,3,kind=="Explosion"?"1.8":"2",kind=="Explosion"?"2.2":kind=="Split"?"4":"3",45,55);
                        Assert.That(text.GetPreferredValues(value,text.rectTransform.rect.width,float.PositiveInfinity).y,Is.LessThanOrEqualTo(text.rectTransform.rect.height),language+" "+kind);
                    }
                }
            }finally{Object.DestroyImmediate(go);}
        }
        /// <summary>游戏时钟与昼夜表现使用同一循环，正午白天、午夜深夜并在周期边界回到正午。</summary>
        [Test] public void HudClockMatchesDayNightPresentationClock()
        {
            var architectureField=typeof(QFramework.Architecture<Game>).GetField("mArchitecture",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
            var previous=architectureField.GetValue(null);GameObject instance=null;
            var previousLoader=ResourceLoader.Current;
            try{
                ResourceLoader.Use(new LocalizationAssetResourceLoader());
                var arch=new Game();architectureField.SetValue(null,arch);var languageModel=new LocalizationModel();arch.RegisterModel(languageModel);
                var loc=new LocalizationUtility(false);loc.LoadFromJson("zh-CN",System.IO.File.ReadAllText("Assets/Game/Config/Localization/zh-CN.json"));arch.RegisterUtility(loc);
                instance=Object.Instantiate(Bound<SurvivorHudUI>(Root+"SurvivorHud.prefab").gameObject);
                var ctrl=new SurvivorHudUICtrl();typeof(BaseUICtrl).GetField("BaseUI",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(ctrl,instance.GetComponent<SurvivorHudUI>());
                var method=typeof(SurvivorHudUICtrl).GetMethod("RenderSurvivorClock",BindingFlags.Instance|BindingFlags.NonPublic);
                Assert.That(method,Is.Not.Null,"游戏时钟尚未接入");
                var field=typeof(SurvivorHudUI).GetField("ClockText");Assert.That(field,Is.Not.Null);
                var clock=(TMP_Text)field.GetValue(instance.GetComponent<SurvivorHudUI>());Assert.That(clock,Is.Not.Null);
                Assert.That(method.Invoke(ctrl,new object[]{0d,true}),Is.EqualTo(true));
                Assert.That(clock.text,Does.Contain("12:00"));
                Assert.That(method.Invoke(ctrl,new object[]{1d,false}),Is.EqualTo(true));
                Assert.That(clock.text,Does.Contain("12:01"));
                Assert.That(method.Invoke(ctrl,new object[]{360d,false}),Is.EqualTo(true));
                Assert.That(clock.text,Does.Contain("18:00"));
                Assert.That(method.Invoke(ctrl,new object[]{720d,false}),Is.EqualTo(true));
                Assert.That(clock.text,Does.Contain("00:00"));
                Assert.That(method.Invoke(ctrl,new object[]{1440d,false}),Is.EqualTo(true));
                Assert.That(clock.text,Does.Contain("12:00"));
                string chineseClock=clock.text;
                loc.LoadFromJson("en-US",System.IO.File.ReadAllText("Assets/Game/Config/Localization/en-US.json"));
                languageModel.SetLanguageCode("en-US");
                Assert.That(method.Invoke(ctrl,new object[]{1440d,true}),Is.EqualTo(true),"语言切换必须强刷");
                Assert.That(clock.text,Is.EqualTo(loc.Translate("en-US","ui.survivor.hud.clock","12:00")));
                Assert.That(clock.text,Is.Not.EqualTo(chineseClock));
                arch.RegisterSystem(new MobileInputSystem());arch.RegisterModel(new MobileControlLayoutModel());
                arch.RegisterModel(new SurvivorModel{Active=true,Paused=true,State=new SurvivorRunState(10,5)});
                arch.RegisterModel(new SurvivorPlayerModel());
                arch.RegisterSystem(new SurvivorPlayerSystem());
                arch.RegisterSystem(new SurvivorSystem());
                typeof(BaseUICtrl).GetField("_isActive",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(ctrl,true);
                typeof(SurvivorHudUICtrl).GetField("renderedClockMinute",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(ctrl,long.MinValue);
                var tick=typeof(SurvivorHudUICtrl).GetMethod("RefreshVisibleHud",BindingFlags.Instance|BindingFlags.NonPublic);
                float oldScale=Time.timeScale;
                try{
                    Time.timeScale=0;clock.text="paused";tick.Invoke(ctrl,null);
                    Assert.That(clock.text,Is.EqualTo("paused"),"暂停时不能由实时时钟覆盖游戏时钟");
                    clock.text="same-frame";tick.Invoke(ctrl,null);Assert.That(clock.text,Is.EqualTo("same-frame"),"采样间隔内不重复写");
                }finally{Time.timeScale=oldScale;}
            }finally{if(instance!=null)Object.DestroyImmediate(instance);architectureField.SetValue(null,previous);ResourceLoader.Use(previousLoader);}
        }
        /// <summary>时钟随HUD可见期回调一起解除，重复隐藏不会残留或误删其他订阅。</summary>
        [Test] public void HudClockUpdateIsReleasedOnHideAndUnload()
        {
            var instance=Object.Instantiate(Bound<SurvivorHudUI>(Root+"SurvivorHud.prefab").gameObject);
            var ctrl=new SurvivorHudUICtrl();const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            typeof(BaseUICtrl).GetField("BaseUI",flags).SetValue(ctrl,instance.GetComponent<SurvivorHudUI>());
            var callback=(System.Action)System.Delegate.CreateDelegate(typeof(System.Action),ctrl,typeof(SurvivorHudUICtrl).GetMethod("RefreshVisibleHud",flags));
            var updates=(System.Collections.IList)typeof(LifeCycle).GetField("Updates",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
            try{
                int before=updates.Count;LifeCycle.RegisterUpdate(callback);
                typeof(SurvivorHudUICtrl).GetField("joystickRegistered",flags).SetValue(ctrl,true);
                typeof(SurvivorHudUICtrl).GetMethod("OnHide",flags).Invoke(ctrl,null);
                Assert.That(updates.Contains(callback),Is.False);Assert.That(updates.Count,Is.EqualTo(before));
                typeof(SurvivorHudUICtrl).GetMethod("OnUnload",flags).Invoke(ctrl,null);
                Assert.That(updates.Count,Is.EqualTo(before));
            }finally{LifeCycle.UnregisterUpdate(callback);Object.DestroyImmediate(instance);}
        }
        /// <summary>密集金币最多复用十六个Box，到账显示与轻跳不修改真实余额，隐藏清理不重播。</summary>
        [Test] public void GoldFlightsAreBoundedArriveAndClearWithoutChangingBalance()
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var architectureField=typeof(QFramework.Architecture<Game>).GetField("mArchitecture",BindingFlags.Static|BindingFlags.NonPublic);
            var previous=architectureField.GetValue(null);var previousLoader=ResourceLoader.Current;
            GameObject root=null;
            try{
                ResourceLoader.Use(new LocalizationAssetResourceLoader());
                var arch=new Game();architectureField.SetValue(null,arch);arch.RegisterModel(new LocalizationModel());
                var loc=new LocalizationUtility(false);loc.LoadFromJson("zh-CN",System.IO.File.ReadAllText("Assets/Game/Config/Localization/zh-CN.json"));arch.RegisterUtility(loc);
                var model=new SurvivorModel();arch.RegisterModel(model);
                root=new GameObject("GoldTestCanvas",typeof(RectTransform),typeof(Canvas));root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
                var ui=Object.Instantiate(Bound<SurvivorHudUI>(Root+"SurvivorHud.prefab"),root.transform);
                var ctrl=new SurvivorHudUICtrl();typeof(BaseUICtrl).GetField("BaseUI",flags).SetValue(ctrl,ui);
                typeof(SurvivorHudUICtrl).GetMethod("OnInit",flags).Invoke(ctrl,null);typeof(BaseUICtrl).GetField("_isActive",flags).SetValue(ctrl,true);Canvas.ForceUpdateCanvases();
                Assert.That(ctrl.TryPlayGoldPickup(0,Vector2.zero),Is.False);
                Assert.That(ctrl.TryPlayGoldPickup(1,new Vector2(float.NaN,0)),Is.False);
                for(int i=0;i<100;i++){model.RunGold++;Assert.That(ctrl.TryPlayGoldPickup(1,new Vector2(Screen.width/2f,Screen.height/2f)),Is.True);}
                Assert.That(model.CollectedGold,Is.EqualTo(100));Assert.That(ui.ScoreText.text,Is.EqualTo(Loc.T("ui.survivor.hud.score","0")));
                Assert.That(ui.GoldFlightList.totalCount,Is.EqualTo(16));Assert.That(ui.GoldFlightList.transform.childCount,Is.EqualTo(16));
                var presenter=typeof(SurvivorHudUICtrl).GetField("goldFlightPresenter",flags).GetValue(ctrl);
                var advance=presenter.GetType().GetMethod("Advance",flags|BindingFlags.Public);
                advance.Invoke(presenter,new object[]{.55f});Assert.That(ui.ScoreText.text,Is.EqualTo(Loc.T("ui.survivor.hud.score","100")));Assert.That(ui.GoldFlightList.totalCount,Is.Zero);
                advance.Invoke(presenter,new object[]{.15f});Assert.That(ui.ScoreText.transform.localScale.x,Is.EqualTo(1.22f).Within(.001f));
                advance.Invoke(presenter,new object[]{.5f});Assert.That(ui.ScoreText.transform.localScale.x,Is.EqualTo(1).Within(.001f));
                for(int i=0;i<20;i++){model.RunGold++;ctrl.TryPlayGoldPickup(1,new Vector2(-1000,-1000));}
                Assert.That(ui.GoldFlightList.transform.childCount,Is.EqualTo(16),"第二批复用原Box");
                typeof(SurvivorHudUICtrl).GetMethod("OnHide",flags).Invoke(ctrl,null);
                Assert.That(ui.GoldFlightList.totalCount,Is.Zero);Assert.That(ui.GoldFlightList.GetDraggableItems(),Is.Empty);
                Assert.That(ui.ScoreText.transform.localScale.x,Is.EqualTo(1));Assert.That(model.CollectedGold,Is.EqualTo(120));
                typeof(BaseUICtrl).GetField("_isActive",flags).SetValue(ctrl,false);Assert.That(ctrl.TryPlayGoldPickup(1,Vector2.zero),Is.False);
            }finally{if(root!=null)Object.DestroyImmediate(root);architectureField.SetValue(null,previous);ResourceLoader.Use(previousLoader);}
        }
        [Test] public void Start_HasDirectSurvivorEntry()
        {
            var view=Bound<StartUI>("Assets/Game/Prefabs/UI/Home/Start.prefab");
            Assert.That(view.BtnNewGame,Is.Not.Null);
            Assert.That(view.BtnNewGame.gameObject.activeSelf,Is.True);
            Assert.That(view.BtnNewGame.GetComponentInChildren<LocalizedText>(true).Key,Is.EqualTo("ui.start.new_game"));
        }
        [Test] public void Upgrade_ReferencesExternalGeneratedBox()
        {
            var host=Bound<SurvivorUpgradeUI>(Root+"SurvivorUpgrade.prefab");
            var box=Bound<SurvivorUpgradeBoxUI>(Root+"Box/SurvivorUpgrade.prefab");
            Assert.That(host.Cards.itemPrefab,Is.EqualTo(box.gameObject));
            Assert.That(AssetDatabase.GetAssetPath(host.Cards.itemPrefab),Is.EqualTo(Root+"Box/SurvivorUpgrade.prefab"));
        }
        [Test] public void HudAndResult_HaveAllGeneratedReferences()
        {
            Bound<SurvivorHudUI>(Root+"SurvivorHud.prefab");
            Bound<SurvivorResultUI>(Root+"SurvivorResult.prefab");
            Assert.That(new SurvivorHudUICtrl().BlocksGame,Is.False);
            Assert.That(new SurvivorResultUICtrl().BlocksGame,Is.True);
        }
        [Test]
        public void DefenseWeaponHotbarBindsIconsAndKeepsEmptySlotHiddenAboveHealth()
        {
            var defense = Bound<DefenseHudUI>(Root + "DefenseHud.prefab");
            var shared = Bound<SurvivorHudUI>(Root + "SurvivorHud.prefab");
            var instance = Object.Instantiate(defense.gameObject);
            var sharedInstance = Object.Instantiate(shared.gameObject);
            try
            {
                var ui = instance.GetComponent<DefenseHudUI>();
                var collector = ui.GetComponent<ReferenceCollector>();
                Assert.That(ui.BtnFistSlot, Is.Not.Null);
                Assert.That(collector.Get<UnityEngine.UI.Button>(nameof(DefenseHudUI.BtnFistSlot)), Is.SameAs(ui.BtnFistSlot));
                Assert.That(collector.Get<UnityEngine.UI.Button>(nameof(DefenseHudUI.BtnWeaponSlot1)), Is.SameAs(ui.BtnWeaponSlot1));
                Assert.That(collector.Get<UnityEngine.UI.Button>(nameof(DefenseHudUI.BtnWeaponSlot2)), Is.SameAs(ui.BtnWeaponSlot2));
                Assert.That(ui.BtnWeaponSlot2.gameObject.activeSelf, Is.False);
                Assert.That(ui.BtnFistSlot.gameObject.activeSelf, Is.True);
                Assert.That(ui.BtnFistSlot.GetComponentInChildren<TMP_Text>(true).text, Is.EqualTo("X"));
                Assert.That(ui.BtnFistSlot.transform.GetSiblingIndex(), Is.LessThan(ui.BtnWeaponSlot1.transform.GetSiblingIndex()));
                Assert.That(ui.BtnWeaponSlot1.GetComponentInChildren<TMP_Text>(true).text, Is.EqualTo("1"));
                Assert.That(ui.BtnWeaponSlot2.GetComponentInChildren<TMP_Text>(true).text, Is.EqualTo("2"));

                var sharedUi = sharedInstance.GetComponent<SurvivorHudUI>();
                var sharedCollector = sharedUi.GetComponent<ReferenceCollector>();
                Assert.That(sharedCollector.Get<UnityEngine.UI.Slider>(nameof(SurvivorHudUI.DefenseHealthBar)), Is.SameAs(sharedUi.DefenseHealthBar));
                Assert.That(sharedCollector.Get<TMP_Text>(nameof(SurvivorHudUI.DefenseHealthText)), Is.SameAs(sharedUi.DefenseHealthText));
                SurvivorHudUICtrl.RenderHealth(sharedUi, true, 80, 100);
                Assert.That(sharedUi.HealthBar.gameObject.activeSelf, Is.False);
                Assert.That(sharedUi.HealthText.gameObject.activeSelf, Is.False);
                Assert.That(sharedUi.DefenseHealthBar.value, Is.EqualTo(.8f).Within(.001f));
                Assert.That(sharedUi.DefenseHealthText.text, Is.EqualTo(Texts.SurvivorHudHealth(80, 100)));
                var defenseBar = (RectTransform)sharedUi.DefenseHealthBar.transform;
                var defenseText = sharedUi.DefenseHealthText.rectTransform;
                var experience = (RectTransform)sharedUi.ExperienceBar.transform;
                var weaponBar = (RectTransform)ui.BtnFistSlot.transform.parent;
                foreach (int width in new[] { 1440, 1920, 2340 })
                {
                    ((RectTransform)instance.transform).sizeDelta = new Vector2(width, 1080);
                    ((RectTransform)sharedInstance.transform).sizeDelta = new Vector2(width, 1080);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(EdgeY(experience, true), Is.LessThan(EdgeY(defenseText, false)), $"Experience/health text at {width}");
                    Assert.That(EdgeY(defenseText, true), Is.LessThan(EdgeY(defenseBar, false)), $"Health text/bar at {width}");
                    Assert.That(EdgeY(defenseBar, true), Is.LessThan(EdgeY(weaponBar, false)), $"Health/weapon bar at {width}");
                }
                SurvivorHudUICtrl.RenderHealth(sharedUi, false, 25, 100);
                Assert.That(sharedUi.DefenseHealthBar.gameObject.activeSelf, Is.False);
                Assert.That(sharedUi.DefenseHealthText.gameObject.activeSelf, Is.False);
                Assert.That(sharedUi.HealthBar.gameObject.activeSelf, Is.True);
                Assert.That(sharedUi.HealthText.gameObject.activeSelf, Is.True);
                Assert.That(sharedUi.HealthBar.value, Is.EqualTo(.25f).Within(.001f));
                Assert.That(sharedUi.HealthText.text, Is.EqualTo(Texts.SurvivorHudHealth(25, 100)));

                DefenseHudUICtrl.RenderWeaponSlot(ui.BtnWeaponSlot2, ui.WeaponSlot2Icon, ui.ShortSwordSlotSprite, false, true);
                Assert.That(ui.BtnWeaponSlot2.gameObject.activeSelf, Is.True);
                Assert.That(ui.BtnWeaponSlot2.interactable, Is.True);
                Assert.That(ui.WeaponSlot2Icon.sprite, Is.SameAs(ui.ShortSwordSlotSprite));
                var inactiveColor = ui.BtnWeaponSlot2.targetGraphic.color;
                DefenseHudUICtrl.RenderWeaponSlot(ui.BtnWeaponSlot2, ui.WeaponSlot2Icon, ui.GreatswordSlotSprite, true, true);
                Assert.That(ui.BtnWeaponSlot2.targetGraphic.color, Is.Not.EqualTo(inactiveColor));
                Assert.That(ui.WeaponSlot2Icon.sprite, Is.SameAs(ui.GreatswordSlotSprite));
                DefenseHudUICtrl.RenderWeaponSlot(ui.BtnWeaponSlot2, ui.WeaponSlot2Icon, null, false, true);
                Assert.That(ui.BtnWeaponSlot2.gameObject.activeSelf, Is.False);
                Assert.That(ui.WeaponSlot2Icon.sprite, Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(sharedInstance);
                Object.DestroyImmediate(instance);
            }

            static float EdgeY(RectTransform rect, bool top) =>
                rect.TransformPoint(new Vector3(0f, top ? rect.rect.yMax : rect.rect.yMin)).y;
        }

        [Test] public void WeaponSlotsStayAboveTextFreeBottomExperienceAcrossAspectRatios()
        {
            var source=Bound<SurvivorHudUI>(Root+"SurvivorHud.prefab");
            var box=Bound<SurvivorWeaponSlotBoxUI>(Root+"Box/SurvivorWeaponSlot.prefab");Assert.That(source.WeaponSlots.itemPrefab,Is.EqualTo(box.gameObject));
            Assert.That(source.transform.Find("ExperiencePanel"),Is.Null);Assert.That(typeof(SurvivorHudUI).GetField("ExperienceText"),Is.Null);
            var instance=Object.Instantiate(source.gameObject);
            try
            {
                var ui=instance.GetComponent<SurvivorHudUI>();var root=(RectTransform)instance.transform;
                foreach(int width in new[]{1440,1920,2340})
                {
                    root.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);root.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,1080);
                    Canvas.ForceUpdateCanvases();var xp=new Vector3[4];var slots=new Vector3[4];var bounds=new Vector3[4];
                    ((RectTransform)ui.ExperienceBar.transform).GetWorldCorners(xp);((RectTransform)ui.WeaponSlots.transform).GetWorldCorners(slots);root.GetWorldCorners(bounds);
                    Assert.That(xp[0].y,Is.EqualTo(bounds[0].y).Within(.1f));Assert.That(xp[1].y,Is.LessThan(slots[0].y));
                    Assert.That(xp[0].x,Is.EqualTo(bounds[0].x).Within(.1f));Assert.That(xp[2].x,Is.EqualTo(bounds[2].x).Within(.1f));
                }
            }finally{Object.DestroyImmediate(instance);}
        }
        [Test] public void TextOwnership_DynamicFieldsHaveNoLocalizedTextAndFixedTextUsesKeys()
        {
            foreach(var path in new[]{Root+"SurvivorHud.prefab",Root+"SurvivorResult.prefab",Root+"SurvivorUpgrade.prefab",Root+"Box/SurvivorUpgrade.prefab"})
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.That(prefab,Is.Not.Null,path);
                var view=(Component)prefab.GetComponent<BaseUI>()??prefab.GetComponent<BaseBoxUI>();
                Assert.That(view,Is.Not.Null,path);
                var dynamicTexts=new System.Collections.Generic.HashSet<TMP_Text>();
                foreach(var field in view.GetType().GetFields(BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly))
                    if(field.GetValue(view) is TMP_Text text){dynamicTexts.Add(text);Assert.That(text.GetComponent<LocalizedText>(),Is.Null,path+" "+field.Name);}
                foreach(var text in prefab.GetComponentsInChildren<TMP_Text>(true))
                {
                    Assert.That(text.text??string.Empty,Does.Not.StartWith("ui."),path+" "+text.name);
                    if(dynamicTexts.Contains(text))continue;
                    var localized=text.GetComponent<LocalizedText>();Assert.That(localized,Is.Not.Null,path+" "+text.name);
                    Assert.That(localized.Key,Is.Not.Empty,path+" "+text.name);
                    Assert.That(localized.Texts,Is.Empty,path+" "+text.name);
                }
            }
        }
        [Test] public void HudBars_FillStaysInsideTrack()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"SurvivorHud.prefab");
            Assert.That(prefab,Is.Not.Null);
            var instance=Object.Instantiate(prefab);
            try
            {
                var view=instance.GetComponent<SurvivorHudUI>();
                view.HealthBar.value=.8f;view.ExperienceBar.value=.5f;
                Canvas.ForceUpdateCanvases();
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)instance.transform);
                foreach(var slider in new[]{view.HealthBar,view.ExperienceBar})
                {
                    var track=(RectTransform)slider.fillRect.parent;
                    Assert.That(slider.fillRect.rect.width,Is.LessThanOrEqualTo(track.rect.width+.01f),slider.name);
                    Assert.That(slider.fillRect.rect.height,Is.EqualTo(track.rect.height).Within(.01f),slider.name);
                }
            }
            finally{Object.DestroyImmediate(instance);}
        }
        [Test] public void MobileMoveJoystickKeepsOneBoundScreenStick()
        {
            var hud=Bound<SurvivorHudUI>(Root+"SurvivorHud.prefab");
            var field=typeof(SurvivorHudUI).GetField("MoveJoystickRoot");Assert.That(field,Is.Not.Null);
            var target=(GameObject)field.GetValue(hud);Assert.That(target,Is.Not.Null);
            Assert.That(hud.GetComponentsInChildren<UnityEngine.InputSystem.OnScreen.OnScreenStick>(true),Has.Length.EqualTo(1));
            Assert.That(typeof(SurvivorHudUI).GetField("MoveJoystick"),Is.Not.Null);
            Assert.That(typeof(SurvivorHudUI).GetField("MoveOpacity"),Is.Not.Null);
            Assert.That(typeof(SurvivorHudUI).GetField("JoystickLayoutArea"),Is.Not.Null);
        }
        /// <summary>所有生成字段都必须绑定当前Prefab自身对象，不能引用外部失效对象。</summary>
        private static T Bound<T>(string path) where T:Component
        {
            var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.That(root,Is.Not.Null,path);
            Assert.That(root.GetComponent<ReferenceCollector>(),Is.Not.Null,path);
            var view=root.GetComponent<T>();Assert.That(view,Is.Not.Null,path);
            foreach(var field in typeof(T).GetFields(BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly))
            {
                if(!typeof(Object).IsAssignableFrom(field.FieldType))continue;
                var value=field.GetValue(view) as Object;Assert.That(value!=null,Is.True,path+" "+field.Name);
                var transform=value is Component c?c.transform:(value as GameObject)?.transform;
                if(transform!=null)Assert.That(transform==root.transform||transform.IsChildOf(root.transform),Is.True,path+" "+field.Name);
            }
            return view;
        }
    }
}
