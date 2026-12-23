using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using Boot;
using Boot.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Tests.Flow
{
    [TestFixture]
    public sealed class BootMainStartupHandoffTests
    {
        private const string BootScenePath = "Assets/Game/Scenes/Boot.unity";
        private const string LauncherPath = "Assets/Boot/Launcher.cs";
        private const string GameStartPath = "Assets/Game/Scripts/GameStart.cs";
        private const string LinkXmlPath = "Assets/HybridCLRGenerate/link.xml";

        [TearDown]
        public void TearDown()
        {
            SetCurrentLauncher(null);
        }

        [Test]
        public void BootSceneHasOpaqueBlockingBackgroundBehindPanel()
        {
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.OpenScene(BootScenePath, OpenSceneMode.Additive);
            try
            {
                var canvasObject = scene.GetRootGameObjects().Single(root => root.name == "HotUpdateCanvas");
                Assert.That(canvasObject.transform.parent, Is.Null);
                Assert.That(canvasObject.transform.childCount, Is.GreaterThanOrEqualTo(2));

                var background = canvasObject.transform.GetChild(0);
                Assert.That(background.name, Is.EqualTo("Background"));
                var panel = canvasObject.transform.Find("Panel");
                Assert.That(panel, Is.Not.Null);
                Assert.That(panel.GetSiblingIndex(), Is.GreaterThan(background.GetSiblingIndex()));

                var rect = background.GetComponent<RectTransform>();
                Assert.NotNull(rect);
                Assert.That(rect.anchorMin, Is.EqualTo(Vector2.zero));
                Assert.That(rect.anchorMax, Is.EqualTo(Vector2.one));
                Assert.That(rect.offsetMin, Is.EqualTo(Vector2.zero));
                Assert.That(rect.offsetMax, Is.EqualTo(Vector2.zero));

                var image = background.GetComponent<Image>();
                Assert.NotNull(image);
                Assert.That(Mathf.RoundToInt(image.color.r * 255f), Is.EqualTo(0x23));
                Assert.That(Mathf.RoundToInt(image.color.g * 255f), Is.EqualTo(0x1F));
                Assert.That(Mathf.RoundToInt(image.color.b * 255f), Is.EqualTo(0x20));
                Assert.That(Mathf.RoundToInt(image.color.a * 255f), Is.EqualTo(0xFF));
                Assert.That(image.sprite, Is.Null);
                Assert.That(image.raycastTarget, Is.True);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded)
                {
                    SceneManager.SetActiveScene(previous);
                }
            }
        }

        [Test]
        public void BootCanvasIsBoundAndSortsAboveMainUiRoot()
        {
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.OpenScene(BootScenePath, OpenSceneMode.Additive);
            try
            {
                var launcher = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<Launcher>(true))
                    .Single();
                var canvasObject = scene.GetRootGameObjects().Single(root => root.name == "HotUpdateCanvas");
                var canvas = canvasObject.GetComponent<Canvas>();
                Assert.NotNull(canvas);
                Assert.That(canvas.overrideSorting, Is.True);
                Assert.That(canvas.sortingOrder, Is.EqualTo(1000));
                Assert.That(canvas.sortingOrder, Is.GreaterThan(0));

                var serialized = new SerializedObject(launcher);
                var screenProperty = serialized.FindProperty("_bootScreen");
                Assert.NotNull(screenProperty);
                var screen = (BootScreenView)screenProperty.objectReferenceValue;
                Assert.That(screen, Is.SameAs(canvasObject.GetComponent<BootScreenView>()));
                var screenSerialized = new SerializedObject(screen);
                var viewProperty = screenSerialized.FindProperty("_updateView");
                Assert.NotNull(viewProperty);
                var view = (HotUpdateView)viewProperty.objectReferenceValue;
                Assert.NotNull(view);
                Assert.That(view.transform.IsChildOf(screen.transform), Is.True);
                Assert.That(canvas.transform.parent, Is.Null);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded)
                {
                    SceneManager.SetActiveScene(previous);
                }
            }
        }

        [Test]
        public void LauncherExposesOnlyNarrowMainStartupReportingContract()
        {
            Assert.That(Enum.GetNames(typeof(BootMainStartupStage)), Is.EqualTo(new[]
            {
                "InitializingGame",
                "LoadingGameConfig",
                "PreparingStartUI"
            }));

            AssertStaticBoolMethod(typeof(Launcher), nameof(Launcher.TryReportMainStage), typeof(BootMainStartupStage));
            AssertStaticBoolMethod(typeof(BootHost), nameof(BootHost.ReportMainStage), typeof(BootMainStartupStage));
            AssertStaticBoolMethod(typeof(Launcher), nameof(Launcher.TryReportMainReady));
            AssertStaticBoolMethod(typeof(Launcher), nameof(Launcher.TryReportMainFailure));
        }

        [Test]
        public void LauncherKeepsOverlayVisibleUntilMainReady()
        {
            var fixture = CreateLauncherFixture();
            try
            {
                FoundationText.UseLanguage("zh-CN");
                string source = File.ReadAllText(LauncherPath);
                Assert.That(source.IndexOf("PublishScreenUpdate(BootScreenUpdate.Normal(BootScreenStatus.GameEntering))", StringComparison.Ordinal),
                    Is.LessThan(source.IndexOf("ResourceSceneLoader.LoadMainAsync()", StringComparison.Ordinal)));
                Assert.That(source, Does.Not.Contain("_bootScreen.gameObject.SetActive(false);"));
                Assert.That(source, Does.Contain("BootFailureCode.MainSceneLoadFailed"));
                Assert.That(source, Does.Contain("BootRetryScope.MainScene"));
                Assert.That(source, Does.Contain("BootScreenUpdate.ShowFailure(_currentFailure)"));
                Assert.That(source, Does.Contain("_isStarting = false;"));
                Assert.That(source, Does.Contain("await UniTask.NextFrame();"));
                Assert.That(source, Does.Contain("PublishScreenUpdate(BootScreenUpdate.Release())"));
                Assert.That(source, Does.Contain("DestroyOwnedObject(gameObject);"));
                Assert.That(source, Does.Not.Contain("Boot Camera"));
                Assert.That(source, Does.Not.Contain("Boot Light"));
                Assert.That(source, Does.Not.Contain("EventSystem"));

                InvokePrivate(fixture.Launcher, "ValidateRequiredReferences");
                SetCurrentLauncher(fixture.Launcher);
                Assert.That(Launcher.TryReportMainStage(BootMainStartupStage.InitializingGame), Is.True);
                Assert.That(fixture.Status.text, Is.EqualTo("正在初始化游戏……"));
                Assert.That(fixture.View.gameObject.activeSelf, Is.True);

                fixture.Status.text = string.Empty;
                FoundationText.UseLanguage("en-US");
                Assert.That(Launcher.TryReportMainStage(BootMainStartupStage.InitializingGame), Is.True);
                Assert.That(fixture.Status.text, Is.EqualTo("Initializing the game…"));
                FoundationText.UseLanguage("zh-CN");
                Assert.That(Launcher.TryReportMainStage(BootMainStartupStage.LoadingGameConfig), Is.True);
                Assert.That(fixture.Status.text, Is.EqualTo("正在加载游戏配置……"));
                Assert.That(Launcher.TryReportMainStage(BootMainStartupStage.PreparingStartUI), Is.True);
                Assert.That(fixture.Status.text, Is.EqualTo("正在准备开始界面……"));
                Assert.That(Launcher.TryReportMainReady(), Is.True);
                Assert.That(GetTerminalState(fixture.Launcher), Is.EqualTo("ReadyPendingRelease"));
                Assert.That(Launcher.TryReportMainStage(BootMainStartupStage.InitializingGame), Is.False);
                Assert.That(Launcher.TryReportMainFailure(), Is.False);
                Assert.That(GetCurrentLauncher(), Is.SameAs(fixture.Launcher));
            }
            finally
            {
                FoundationText.UseLanguage("zh-CN");
                UnityEngine.Object.DestroyImmediate(fixture.Root);
                UnityEngine.Object.DestroyImmediate(fixture.CanvasRoot);
            }
        }

        [TestCase(true, false)]
        [TestCase(false, false)]
        [TestCase(false, true)]
        public void HostVersionIsCommittedOnlyWhenMainBecomesReady(bool mainIsReady, bool useLegacyCandidate)
        {
            const string key = "FirepowerLoop.LastSuccessfulHostVersion";
            string[] keys = { key, key + ".pending", key + ".rejected", key + ".good" };
            var original = new (bool Exists, string Value)[keys.Length];
            for (int i = 0; i < keys.Length; i++)
                original[i] = (PlayerPrefs.HasKey(keys[i]), PlayerPrefs.GetString(keys[i]));

            var fixture = CreateLauncherFixture();
            try
            {
                string previousVersion = useLegacyCandidate ? "candidate" : "known-good";
                PlayerPrefs.SetString(key, previousVersion);
                PlayerPrefs.DeleteKey(keys[1]);
                PlayerPrefs.DeleteKey(keys[2]);
                if (useLegacyCandidate)
                    PlayerPrefs.DeleteKey(keys[3]);
                else
                    PlayerPrefs.SetString(keys[3], previousVersion);
                SetCurrentLauncher(fixture.Launcher);
                var resources = fixture.Root.GetComponent<ResourceBoot>();
                var select = typeof(ResourceBoot).GetMethod("TrySelectHostVersion",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(select);
                Assert.That(select.Invoke(resources, new object[] { "candidate" }), Is.True);

                Assert.That(PlayerPrefs.GetString(key), Is.EqualTo(previousVersion));
                Assert.That(PlayerPrefs.GetString(keys[1]), Is.EqualTo("candidate"));
                Assert.That(mainIsReady ? Launcher.TryReportMainReady() : Launcher.TryReportMainFailure(), Is.True);
                string expected = mainIsReady ? "candidate" : useLegacyCandidate ? "" : "known-good";
                Assert.That(PlayerPrefs.GetString(key), Is.EqualTo(expected));
                Assert.That(PlayerPrefs.GetString(keys[3]), Is.EqualTo(expected));
                Assert.That(PlayerPrefs.HasKey(keys[1]), Is.False);
                Assert.That(PlayerPrefs.GetString(keys[2]), Is.EqualTo(mainIsReady ? "" : "candidate"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(fixture.Root);
                UnityEngine.Object.DestroyImmediate(fixture.CanvasRoot);
                for (int i = 0; i < keys.Length; i++)
                {
                    if (original[i].Exists)
                        PlayerPrefs.SetString(keys[i], original[i].Value);
                    else
                        PlayerPrefs.DeleteKey(keys[i]);
                }
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void LauncherMainTerminalStateIsFirstWriterWins()
        {
            var fixture = CreateLauncherFixture();
            var readyFixture = CreateLauncherFixture("Stage9ReadyLauncher", "HotUpdateCanvasReady");
            var newOwnerFixture = CreateLauncherFixture("Stage9NewOwner", "HotUpdateCanvasNewOwner");
            var duplicateFixture = CreateLauncherFixture("Stage9Duplicate", "HotUpdateCanvasDuplicate");
            try
            {
                SetCurrentLauncher(fixture.Launcher);
                fixture.RetryButton.gameObject.SetActive(true);
                Assert.That(Launcher.TryReportMainFailure(), Is.True);
                Assert.That(fixture.Title.text, Is.EqualTo("游戏初始化失败"));
                Assert.That(fixture.RetryButton.gameObject.activeSelf, Is.False);
                Assert.That(fixture.CopyButton.gameObject.activeSelf, Is.True);
                Assert.That(fixture.QuitButton.gameObject.activeSelf, Is.True);
                Assert.That(Launcher.TryReportMainReady(), Is.False);
                Assert.That(Launcher.TryReportMainFailure(), Is.False);

                SetCurrentLauncher(readyFixture.Launcher);
                Assert.That(Launcher.TryReportMainReady(), Is.True);
                Assert.That(Launcher.TryReportMainFailure(), Is.False);
                Assert.That(GetTerminalState(readyFixture.Launcher), Is.EqualTo("ReadyPendingRelease"));

                SetCurrentLauncher(newOwnerFixture.Launcher);
                InvokePrivate(readyFixture.Launcher, "OnDestroy");
                Assert.That(GetCurrentLauncher(), Is.SameAs(newOwnerFixture.Launcher));

                SetCurrentLauncher(newOwnerFixture.Launcher);
                Assert.That(duplicateFixture.CanvasRoot.activeSelf, Is.True);
                InvokePrivate(duplicateFixture.Launcher, "Awake");
                Assert.That(GetCurrentLauncher(), Is.SameAs(newOwnerFixture.Launcher));
                Assert.That(duplicateFixture.Launcher.enabled, Is.False);
                Assert.That(duplicateFixture.CanvasRoot == null, Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(fixture.Root);
                UnityEngine.Object.DestroyImmediate(fixture.CanvasRoot);
                UnityEngine.Object.DestroyImmediate(readyFixture.Root);
                UnityEngine.Object.DestroyImmediate(readyFixture.CanvasRoot);
                UnityEngine.Object.DestroyImmediate(newOwnerFixture.Root);
                UnityEngine.Object.DestroyImmediate(newOwnerFixture.CanvasRoot);
                UnityEngine.Object.DestroyImmediate(duplicateFixture.Root);
                UnityEngine.Object.DestroyImmediate(duplicateFixture.CanvasRoot);
            }
        }

        [Test]
        public void LauncherMainFailureCopiesSafeMainDiagnostics()
        {
            var fixture = CreateLauncherFixture();
            var mainRoot = new GameObject("Main startup failure test");
            mainRoot.SetActive(false);
            try
            {
                SetCurrentLauncher(fixture.Launcher);
                var gameStart = mainRoot.AddComponent<GameStart>();
                Assert.That(gameStart.enabled, Is.True);
                const string failureReason = "准备游戏系统时出错。";
                string startupError = null;
                using (Log.CaptureForTests((_, message) => startupError = message))
                {
                    InvokePrivate(gameStart, "ReportMainStartupFailure", failureReason,
                        new MissingMethodException("secret C:/Users/Admin"));
                }

                Assert.That(gameStart.enabled, Is.False);
                Assert.That(startupError, Does.Contain(failureReason));
                Assert.That(fixture.Title.text, Is.EqualTo("游戏初始化失败"));
                Assert.That(fixture.RetryButton.gameObject.activeSelf, Is.False);
                Assert.That(fixture.CopyButton.gameObject.activeSelf, Is.True);
                Assert.That(fixture.QuitButton.gameObject.activeSelf, Is.True);
                Assert.That(fixture.View, Is.Not.Null);

                var failure = GetCurrentFailure(fixture.Launcher);
                Assert.That(failure.DiagnosticDetails, Does.Contain("Code: MainInitializationFailed"));
                Assert.That(failure.DiagnosticDetails, Does.Contain("Stage: MainInitialization"));
                Assert.That(failure.DiagnosticDetails, Does.Contain("RetryScope: None"));
                Assert.That(failure.DiagnosticDetails, Does.Contain($"reason: {failureReason}"));
                Assert.That(failure.DiagnosticDetails, Does.Contain("exceptionType: System.MissingMethodException"));
                Assert.That(failure.DiagnosticDetails, Does.Contain("hResult: -2146233069"));
                Assert.That(failure.DiagnosticDetails, Is.Not.StringContaining("mainPhase"));
                Assert.That(failure.DiagnosticDetails, Is.Not.StringContaining("secret"));
                Assert.That(failure.DiagnosticDetails, Is.Not.StringContaining("C:/Users/Admin"));
                Assert.That(failure.DiagnosticDetails, Is.Not.StringContaining(" at "));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mainRoot);
                UnityEngine.Object.DestroyImmediate(fixture.Root);
                UnityEngine.Object.DestroyImmediate(fixture.CanvasRoot);
            }
        }

        [Test]
        public void BootEventSystemDoesNotSurviveMainHandoff()
        {
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.OpenScene(BootScenePath, OpenSceneMode.Additive);
            try
            {
                var eventSystems = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<EventSystem>(true))
                    .ToArray();
                Assert.That(eventSystems, Has.Length.EqualTo(1));
                Assert.That(eventSystems[0].GetComponent(GetInputSystemUiInputModuleType()), Is.Not.Null);
                Assert.That(eventSystems[0].GetComponent<StandaloneInputModule>(), Is.Null);
                Assert.That(eventSystems[0].transform.parent, Is.Null);

                var launcher = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<Launcher>(true))
                    .Single();
                SetCurrentLauncher(launcher);
                Assert.That(Launcher.TryReportMainReady(), Is.True);
                Assert.That(GetTerminalState(launcher), Is.EqualTo("ReadyPendingRelease"));
                Assert.That(eventSystems[0].gameObject.scene, Is.EqualTo(scene));
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded)
                {
                    SceneManager.SetActiveScene(previous);
                }
            }
        }

        [Test]
        public void GameStartReportsStagesAndReadyOnlyAfterVisibleStartUi()
        {
            string source = File.ReadAllText(GameStartPath);
            Assert.That(source.IndexOf("BootHost.ReportMainStage(BootMainStartupStage.InitializingGame)", StringComparison.Ordinal),
                Is.LessThan(source.IndexOf("architecture = Game.Interface", StringComparison.Ordinal)));
            Assert.That(source.IndexOf("BootHost.ReportMainStage(BootMainStartupStage.LoadingGameConfig)", StringComparison.Ordinal),
                Is.LessThan(source.IndexOf("DataLoader.Init()", StringComparison.Ordinal)));
            Assert.That(source.IndexOf("BootHost.ReportMainStage(BootMainStartupStage.PreparingStartUI)", StringComparison.Ordinal),
                Is.LessThan(source.IndexOf("UIHelper.ShowUI<FloatUICtrl>()", StringComparison.Ordinal)));
            Assert.That(source, Does.Not.Contain("UIHelper.ShowUI<PlayerConditionHudUICtrl>()"));
            Assert.That(source, Does.Contain("UIHelper.ShowUI<StartUICtrl>()"));
            int homeCheck = source.IndexOf("if (!startCtrl.IsShow())", StringComparison.Ordinal);
            Assert.That(homeCheck, Is.GreaterThanOrEqualTo(0));
            Assert.That(source.IndexOf("if (!BootHost.ReportReady())", StringComparison.Ordinal), Is.GreaterThan(homeCheck));
            int bootInfoCheck = source.IndexOf("BootHost.TryGetResourceInfo(", StringComparison.Ordinal);
            Assert.That(bootInfoCheck, Is.GreaterThanOrEqualTo(0));
            Assert.That(source.IndexOf("ResourceLoader.Use(", StringComparison.Ordinal), Is.GreaterThan(bootInfoCheck));
            Assert.That(Launcher.TryReportMainStage(BootMainStartupStage.InitializingGame), Is.False);
            Assert.That(Launcher.TryReportMainReady(), Is.False);
            Assert.That(Launcher.TryReportMainFailure(), Is.False);
        }

        [Test]
        public void GameStartReportsEveryKnownStartupFailure()
        {
            string source = File.ReadAllText(GameStartPath);
            Assert.That(source, Does.Contain("ReportMainStartupFailure(\"找不到默认资源包（DefaultPackage）。\")"));
            Assert.That(source, Does.Contain("ReportMainStartupFailure(\"没有收到启动页传来的资源信息。\")"));
            Assert.That(source, Does.Contain("ReportMainStartupFailure(\"游戏配置读取失败，具体原因见配置加载日志。\")"));
            Assert.That(source, Does.Contain("ReportMainStartupFailure(\"游戏首页没有显示出来。\")"));
            Assert.That(source, Does.Contain("ReportMainStartupFailure(\"准备游戏系统时出错。\", exception)"));
            Assert.That(source, Does.Contain("ReportMainStartupFailure(\"启动游戏时出错。\", exception)"));
            Assert.That(source, Does.Not.Contain("mainPhase"));
            Assert.That(source, Does.Contain("fields[\"exceptionType\"] = exception.GetType().FullName"));
            Assert.That(source, Does.Contain("fields[\"hResult\"] = exception.HResult.ToString()"));
            Assert.That(source, Does.Not.Contain("Debug.Log"));
            Assert.That(source, Does.Not.Contain("Log.Debug"));
            Assert.That(File.ReadAllText(LauncherPath), Does.Not.Contain("Debug.Log("));
            Assert.That(File.ReadAllText(LauncherPath), Does.Not.Contain("Log.Debug"));

            var fixture = CreateLauncherFixture(withCanvas: false);
            try
            {
                var error = Assert.Throws<TargetInvocationException>(() =>
                    InvokePrivate(fixture.Launcher, "ValidateRequiredReferences"));
                Assert.That(error.InnerException, Is.TypeOf<InvalidOperationException>());
                Assert.That(error.InnerException.Message, Does.Contain("Launcher"));
                Assert.That(error.InnerException.Message, Does.Contain("_bootScreen"));
                Assert.That(error.InnerException.Message, Does.Contain("Stage9Launcher"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(fixture.Root);
                UnityEngine.Object.DestroyImmediate(fixture.CanvasRoot);
            }
        }

        [Test]
        public void HybridClrLinkXmlPreservesDisplayResolutionApis()
        {
            XDocument document = XDocument.Load(LinkXmlPath);
            XElement coreModule = document.Root?
                .Elements("assembly")
                .SingleOrDefault(element => (string)element.Attribute("fullname") == "UnityEngine.CoreModule");

            Assert.That(coreModule, Is.Not.Null, "UnityEngine.CoreModule assembly must be present in link.xml.");
            AssertPreservedType(
                coreModule,
                "UnityEngine.Resolution",
                "preserve=\"all\" covers Resolution.width and Resolution.height for display settings startup.");
            AssertPreservedType(
                coreModule,
                "UnityEngine.Screen",
                "preserve=\"all\" covers Screen.currentResolution and Screen.SetResolution(int,int,FullScreenMode).");
        }

        private static void AssertPreservedType(XElement assembly, string typeName, string semanticRequirement)
        {
            XElement type = assembly.Elements("type")
                .SingleOrDefault(element => (string)element.Attribute("fullname") == typeName);

            Assert.That(type, Is.Not.Null, $"{typeName} type must be present; {semanticRequirement}");
            Assert.That((string)type.Attribute("preserve"), Is.EqualTo("all"), semanticRequirement);
        }

        private static void AssertStaticBoolMethod(Type type, string name, params Type[] parameterTypes)
        {
            var method = type.GetMethod(name, BindingFlags.Public | BindingFlags.Static, null, parameterTypes, null);
            Assert.NotNull(method, name);
            Assert.That(method.ReturnType, Is.EqualTo(typeof(bool)));
        }

        private static void InvokePrivate(object target, string name, params object[] arguments)
        {
            var method = target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(method, name);
            method.Invoke(target, arguments);
        }

        private static void SetCurrentLauncher(Launcher launcher)
        {
            var field = typeof(Launcher).GetField("current", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.NotNull(field);
            field.SetValue(null, launcher);
            if (launcher != null)
            {
                var resources = typeof(Launcher).GetField("_resourceBoot", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(resources);
                resources.SetValue(launcher, launcher.GetComponent<ResourceBoot>());
            }
        }

        private static Launcher GetCurrentLauncher()
        {
            var field = typeof(Launcher).GetField("current", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.NotNull(field);
            return (Launcher)field.GetValue(null);
        }

        private static string GetTerminalState(Launcher launcher)
        {
            var field = typeof(Launcher).GetField("_terminalState", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field);
            return field.GetValue(launcher).ToString();
        }

        private static BootFailure GetCurrentFailure(Launcher launcher)
        {
            var field = typeof(Launcher).GetField("_currentFailure", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field);
            return (BootFailure)field.GetValue(launcher);
        }

        private static Type GetInputSystemUiInputModuleType()
        {
            Type type = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            Assert.That(type, Is.Not.Null);
            return type;
        }

        private static LauncherFixture CreateLauncherFixture(bool withCanvas = true)
        {
            return CreateLauncherFixture("Stage9Launcher", "HotUpdateCanvas", withCanvas);
        }

        private static LauncherFixture CreateLauncherFixture(string launcherName, string canvasName, bool withCanvas = true)
        {
            var root = new GameObject(launcherName);
            var canvasObject = new GameObject(canvasName, typeof(RectTransform), typeof(Canvas));
            var viewObject = new GameObject("Panel");
            viewObject.transform.SetParent(canvasObject.transform, false);
            var launcher = root.AddComponent<Launcher>();
            var resourceBoot = root.AddComponent<ResourceBoot>();
            var view = viewObject.AddComponent<HotUpdateView>();
            var resourceServerObject = new GameObject("ResourceServerSettings");
            resourceServerObject.transform.SetParent(canvasObject.transform, false);
            var resourceServerView = resourceServerObject.AddComponent<BootResourceServerView>();
            var screen = canvasObject.AddComponent<BootScreenView>();

            var status = AddText(viewObject.transform, "_statusText");
            var version = AddText(viewObject.transform, "_versionText");
            var progressText = AddText(viewObject.transform, "_progressText");
            var sizeText = AddText(viewObject.transform, "_sizeText");
            var fileCountText = AddText(viewObject.transform, "_fileCountText");
            var speedText = AddText(viewObject.transform, "_speedText");
            var slider = new GameObject("_progressSlider").AddComponent<Slider>();
            slider.transform.SetParent(viewObject.transform, false);
            var downloadStats = new GameObject("_downloadStatsArea");
            downloadStats.transform.SetParent(viewObject.transform, false);
            var buttonArea = new GameObject("_buttonArea");
            buttonArea.transform.SetParent(viewObject.transform, false);
            var retry = new GameObject("_retryButton").AddComponent<Button>();
            retry.transform.SetParent(buttonArea.transform, false);
            var copy = new GameObject("_copyDetailsButton").AddComponent<Button>();
            copy.transform.SetParent(buttonArea.transform, false);
            var quit = new GameObject("_quitButton").AddComponent<Button>();
            quit.transform.SetParent(buttonArea.transform, false);
            AddText(retry.transform, "Text");
            AddText(copy.transform, "Text");
            AddText(quit.transform, "Text");

            var viewSerialized = new SerializedObject(view);
            viewSerialized.FindProperty("_statusText").objectReferenceValue = status;
            viewSerialized.FindProperty("_versionText").objectReferenceValue = version;
            viewSerialized.FindProperty("_titleText").objectReferenceValue = progressText;
            viewSerialized.FindProperty("_guidanceText").objectReferenceValue = sizeText;
            viewSerialized.FindProperty("_detailsText").objectReferenceValue = speedText;
            viewSerialized.FindProperty("_progressArea").objectReferenceValue = slider.gameObject;
            viewSerialized.FindProperty("_downloadStatsArea").objectReferenceValue = downloadStats;
            viewSerialized.FindProperty("_buttonArea").objectReferenceValue = buttonArea;
            viewSerialized.FindProperty("_progressSlider").objectReferenceValue = slider;
            viewSerialized.FindProperty("_progressText").objectReferenceValue = progressText;
            viewSerialized.FindProperty("_sizeText").objectReferenceValue = sizeText;
            viewSerialized.FindProperty("_fileCountText").objectReferenceValue = fileCountText;
            viewSerialized.FindProperty("_speedText").objectReferenceValue = speedText;
            viewSerialized.FindProperty("_retryButton").objectReferenceValue = retry;
            viewSerialized.FindProperty("_copyDetailsButton").objectReferenceValue = copy;
            viewSerialized.FindProperty("_quitButton").objectReferenceValue = quit;
            viewSerialized.ApplyModifiedPropertiesWithoutUndo();

            var screenSerialized = new SerializedObject(screen);
            screenSerialized.FindProperty("_updateView").objectReferenceValue = view;
            screenSerialized.FindProperty("_resourceServerView").objectReferenceValue = resourceServerView;
            screenSerialized.ApplyModifiedPropertiesWithoutUndo();
            BindResourceServerView(resourceServerView, resourceServerObject.transform);

            var launcherSerialized = new SerializedObject(launcher);
            if (withCanvas)
            {
                launcherSerialized.FindProperty("_bootScreen").objectReferenceValue = screen;
            }
            launcherSerialized.ApplyModifiedPropertiesWithoutUndo();
            if (withCanvas)
            {
                screen.InitializeForTests();
                screen.AttachHost(launcher, resourceBoot);
            }

            return new LauncherFixture(root, canvasObject, launcher, view, status, progressText, retry, copy, quit);
        }

        private static void BindResourceServerView(BootResourceServerView view, Transform root)
        {
            var entryButton = CreateButton(root, "EntryButton");
            AddText(entryButton.transform, "Text");
            var editorPanel = new GameObject("EditorPanel");
            editorPanel.transform.SetParent(root, false);
            var dialog = new GameObject("Dialog");
            dialog.transform.SetParent(editorPanel.transform, false);
            AddText(dialog.transform, "Heading");
            var currentAddress = AddText(dialog.transform, "CurrentAddress");
            var inputObject = new GameObject("AddressInput", typeof(RectTransform), typeof(Image), typeof(InputField));
            inputObject.transform.SetParent(dialog.transform, false);
            var addressInput = inputObject.GetComponent<InputField>();
            addressInput.textComponent = AddText(inputObject.transform, "Text");
            addressInput.placeholder = AddText(inputObject.transform, "Placeholder");
            var feedback = AddText(dialog.transform, "Feedback");
            var saveButton = CreateButton(dialog.transform, "SaveButton");
            AddText(saveButton.transform, "Text");
            var resetButton = CreateButton(dialog.transform, "ResetButton");
            AddText(resetButton.transform, "Text");
            var cancelButton = CreateButton(dialog.transform, "CancelButton");
            AddText(cancelButton.transform, "Text");

            var serialized = new SerializedObject(view);
            serialized.FindProperty("_entryButton").objectReferenceValue = entryButton;
            serialized.FindProperty("_editorPanel").objectReferenceValue = editorPanel;
            serialized.FindProperty("_currentAddressText").objectReferenceValue = currentAddress;
            serialized.FindProperty("_addressInput").objectReferenceValue = addressInput;
            serialized.FindProperty("_feedbackText").objectReferenceValue = feedback;
            serialized.FindProperty("_saveButton").objectReferenceValue = saveButton;
            serialized.FindProperty("_resetButton").objectReferenceValue = resetButton;
            serialized.FindProperty("_cancelButton").objectReferenceValue = cancelButton;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Text AddText(Transform parent, string name)
        {
            var text = new GameObject(name).AddComponent<Text>();
            text.transform.SetParent(parent, false);
            return text;
        }

        private static Button CreateButton(Transform parent, string name)
        {
            var buttonObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            var image = buttonObject.GetComponent<Image>();
            image.raycastTarget = true;
            var button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            return button;
        }

        private readonly struct LauncherFixture
        {
            public LauncherFixture(
                GameObject root,
                GameObject canvasRoot,
                Launcher launcher,
                HotUpdateView view,
                Text status,
                Text title,
                Button retryButton,
                Button copyButton,
                Button quitButton)
            {
                Root = root;
                CanvasRoot = canvasRoot;
                Launcher = launcher;
                View = view;
                Status = status;
                Title = title;
                RetryButton = retryButton;
                CopyButton = copyButton;
                QuitButton = quitButton;
            }

            public GameObject Root { get; }
            public GameObject CanvasRoot { get; }
            public Launcher Launcher { get; }
            public HotUpdateView View { get; }
            public Text Status { get; }
            public Text Title { get; }
            public Button RetryButton { get; }
            public Button CopyButton { get; }
            public Button QuitButton { get; }
        }
    }
}
