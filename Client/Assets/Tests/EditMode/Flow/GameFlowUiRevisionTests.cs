using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class GameFlowUiRevisionTests
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [Test]
        public void StartUiDoesNotGateItsOwnDisplay()
        {
            var start = ReadGameFile("Scripts/Controller/UICtrl/Home/StartUICtrl.cs");
            var flow = ReadGameFile("Scripts/System/Survivor/SurvivorSceneFlowSystem.cs");

            Assert.That(start, Does.Not.Contain("CurrentState.Value"));
            Assert.That(start, Does.Not.Contain("Start UI 只能在暂停状态显示。"));
            Assert.That(flow, Does.Contain("if (appState == AppState.Paused)"));
            Assert.That(flow.IndexOf("if (appState == AppState.Paused)", System.StringComparison.Ordinal),
                Is.LessThan(flow.IndexOf("UIHelper.ShowUI<StartUICtrl>();", System.StringComparison.Ordinal)));
        }

        [Test]
        public void StartResumeUsesRecoverableWorldBeforeResuming()
        {
            var start = ReadGameFile("Scripts/Controller/UICtrl/Home/StartUICtrl.cs");

            Assert.That(start, Does.Contain("HasRecoverableCurrentWorld()"));
            Assert.That(start, Does.Contain("TryResume()"));
        }

        [Test]
        public void NotifyFailures_UseSingleMeaningfulSurface()
        {
            var start = ReadGameFile("Scripts/Controller/UICtrl/Home/StartUICtrl.cs");

            Assert.That(start, Does.Contain("Notify.ShowFloatTips(Texts.StartUpdateCheckFailed)"));
            Assert.That(start, Does.Contain("SetTitle(Texts.StartUpdateRestartFailed)"));
            Assert.That(start, Does.Not.Contain("Notify.ShowFloatTips(Texts.StartUpdateRestartFailed)"));
            Assert.That(start, Does.Not.Contain("Notify.ShowMessage(Texts.StartUpdateCheckFailed, Texts.StartUpdateCheckFailed)"));
            Assert.That(start, Does.Not.Contain("Notify.ShowMessage(Texts.StartUpdateRestartFailed, Texts.StartUpdateRestartFailed)"));
        }

        private static string ReadGameFile(string path)
        {
            return File.ReadAllText(Path.Combine(ProjectRoot, "Assets/Game", path.Replace('/', Path.DirectorySeparatorChar)));
        }
    }
}
