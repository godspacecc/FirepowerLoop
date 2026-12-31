using QFramework;

namespace Game
{
    /// <summary>在对话框中显示指定的本局任务。</summary>
    public sealed class RunMissionPanelUICtrl : BaseUICtrl
    {
        private RunMissionPanelUI UI => (RunMissionPanelUI)BaseUI;
        private string missionId;
        private IUnRegister missionsChanged;
        private IUnRegister languageChanged;

        protected override string Path() => "Survivor/RunMissionPanel";
        public override UILayer Layer() => UILayer.Dialog;
        protected override BackgroundConfig GetBackgroundConfig() => new BackgroundConfig
        {
            ColorType = BackgroundColorType.DarkGray,
            ClickEffect = BackgroundClickEffect.CloseOnly
        };

        /// <summary>由据点 HUD 在校验当前对局后调用。</summary>
        internal void Open(string id)
        {
            missionId = id;
            if (IsShow()) Refresh();
            Show();
        }

        protected override void OnInit() => UI.CloseButton.onClick.AddListener(Hide);

        protected override void OnShow()
        {
            missionsChanged = this.RegisterEvent<RunMissionsChangedEvent>(_ => Refresh());
            languageChanged = this.RegisterEvent<LanguageChangedEvent>(_ => Refresh());
            Refresh();
        }

        protected override void OnHide()
        {
            missionsChanged?.UnRegister();
            languageChanged?.UnRegister();
            missionsChanged = null;
            languageChanged = null;
            missionId = null;
        }

        private void Refresh()
        {
            foreach (var mission in this.GetSystem<RunMissionSystem>().Missions)
            {
                if (!mission.Published || mission.Definition.Id != missionId) continue;
                var definition = mission.Definition;
                UI.TitleText.text = Loc.T(definition.TitleKey);
                UI.ObjectiveText.text = Loc.T(definition.ObjectiveKey, definition.TargetCount);
                UI.ProgressText.text = mission.Completed ? Loc.T("ui.run_mission.completed") :
                    $"{mission.Progress} / {definition.TargetCount}";
                UI.RewardText.text = Loc.T(mission.Completed ? "ui.run_mission.reward_received" :
                    "ui.run_mission.reward", definition.RewardMaterials);
                return;
            }
        }
    }
}
