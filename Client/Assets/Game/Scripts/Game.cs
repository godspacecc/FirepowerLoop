using System;
using System.Collections.Generic;
using QFramework;
using Game.Network;

namespace Game
{
    /// <summary>
    /// FirepowerLoop 街机架构入口类型 Game，负责连接启动顺序与业务容器初始化。
    /// </summary>
    public class Game : Architecture<Game>
    {
        private readonly List<Action> beforeSystemCleanup = new List<Action>();
        private readonly List<Action> afterSystemCleanup = new List<Action>();

        protected override void Init()
        {
            RegisterModels();
            RegisterUtilities();
            RegisterSurvivorPresentation();
            RegisterSystems();
            RegisterOnline();
        }

        private void RegisterModels()
        {
            RegisterModel(new LocalizationModel());
            RegisterModel(new DisplaySettingsModel());
            RegisterModel(new AudioSettingsModel());
            RegisterModel(new HotKeyModel());
            RegisterModel(new TestToolSettingsModel());
            RegisterModel(new MobileControlLayoutModel());
            RegisterModel(new WeaponPoseSettingsModel());
            RegisterModel(new AppStateModel());
            RegisterModel(new RuntimeLogModel());
            RegisterSurvivorModels();
            RegisterModel(new MapSceneModel());
            RegisterModel(new UnitModel());
            RegisterModel(new PlayerModel());
            RegisterModel(new PlayerCameraModeModel());
            RegisterModel(new TestCmdModel());
            RegisterModel(new ResourceUpdateModel());
            RegisterModel(new OnlineAccountModel());
            RegisterModel(new OnlineRoomModel());
            RegisterModel(new OnlineRoomChatModel());
        }

        /// <summary>注册幸存者对局及各战斗子系统的状态。</summary>
        private void RegisterSurvivorModels()
        {
            RegisterModel(new SurvivorModel());
            RegisterModel(new SurvivorWeatherModel());
            RegisterModel(new SurvivorPlayerModel());
            RegisterModel(new SurvivorRecoveryModel());
            RegisterModel(new SurvivorUpgradeModel());
            RegisterModel(new SurvivorWeaponUpgradeModel());
            RegisterModel(new SurvivorDraftModel());
            RegisterModel(new SurvivorEnemyModel());
            RegisterModel(new SurvivorEnemyEntryModel());
            RegisterModel(new SurvivorEnemyAuraModel());
            RegisterModel(new SurvivorEnemyAbilityModel());
            RegisterModel(new SurvivorHordeModel());
            RegisterModel(new SurvivorWeaponModel());
            RegisterModel(new SurvivorMagazineModel());
            RegisterModel(new SurvivorThrowableModel());
            RegisterModel(new SurvivorDroneModel());
            RegisterModel(new SurvivorSupportWeaponModel());
            RegisterModel(new SurvivorWeaponModifierModel());
            RegisterModel(new SurvivorPickupModel());
            RegisterModel(new SurvivorStatusEffectModel());
            RegisterModel(new DefenseRunModel());
            RegisterModel(new RunMissionModel());
            RegisterModel(new DefenseWaveModel());
            RegisterModel(new DefenseSupplyModel());
            RegisterModel(new DefenseBackpackModel());
            RegisterModel(new DefenseGroundWeaponModel());
            RegisterModel(new DefenseWeaponCodexModel());
            RegisterModel(new DefenseWorkshopModel());
            RegisterModel(new DefenseFacilityModel());
            RegisterModel(new DefenseResearchModel());
        }

        private void RegisterUtilities()
        {
            RegisterUtility<ISettingsFileStore>(new SettingsFileStore());
            RegisterUtility<IWeaponPoseFileStore>(new WeaponPoseFileStore());
            RegisterUtility<IDisplayResolutionApplier>(new UnityDisplayResolutionApplier());
            RegisterUtility(new LocalizationUtility(loadConfiguredTables: false));
            RegisterUtility(new HotKeyActionRegistry());
            RegisterUtility<IMapContentLoader>(new AdditiveSceneMapLoader());
            RegisterUtility<IViewInstanceProvider>(new UnityViewInstanceProvider());
            RegisterUtility(new ViewCtrlRegistry());
            RegisterUtility<IRuntimeConfigProvider>(new LubanRuntimeConfigProvider());
            RegisterUtility<IResourceUpdateRuntimeChecker>(new YooAssetResourceUpdateRuntimeChecker());
            RegisterUtility<IRemoteResourceVersionProbe>(new UnityWebRequestResourceVersionProbe());
            RegisterUtility<IResourceUpdateNoticeClient>(new UnityWebRequestResourceUpdateNoticeClient());
            RegisterUtility<IApplicationUpdateChecker>(new ApplicationUpdateChecker());
            RegisterUtility<IWindowsApplicationUpdateChecker>(new WindowsApplicationUpdateChecker());
            RegisterUtility<IResourceServerConfigProvider>(new ResourceServerConfigProvider());
            RegisterUtility<IApplicationRestartUtility>(new ApplicationRestartUtility());
            RegisterUtility<ICursorLockPort>(new UnityCursorLockPort());
            RegisterUtility<IGameplayResourcePreparation>(new GameplayResourcePreparationCtrl(this));
        }

        /// <summary>按切图顺序登记控制器，将同一实例注册为业务使用的端口。</summary>
        private void RegisterMapSystem()
        {
            var map = new MapSceneSystem();
            RegisterAfterSystemCleanup(map.ReleaseControllers);
            RegisterSystem(map);
            RegisterUtility<IProjectilePresentationPort>(map.RegisterController(new ProjectileCtrl(this)));
            RegisterUtility<IPlayerRuntimePortProvider>(map.RegisterController(new PlayerCtrl(this)));
            RegisterUtility<IEnemyPresentationPort>(map.RegisterController(new EnemyCtrl(this)));
            RegisterUtility<ILootPresentationPort>(map.RegisterController(new LootCtrl(this)));
        }

        /// <summary>绑定幸存者表现控制器，并将同一组实例注册为各系统使用的端口。</summary>
        private void RegisterSurvivorPresentation()
        {
            var arena = new SurvivorArenaPresentationController();
            var player = new SurvivorPlayerPresentationController();
            var enemy = new SurvivorEnemyPresentationController();
            var projectile = new SurvivorProjectileEffectsPresentationController();
            var support = new SurvivorSupportWeaponPresentationController();
            var throwable = new SurvivorThrowablePresentationController();
            var pickup = new SurvivorPickupFeedbackPresentationController();

            var combatView = new SurvivorCombatViewController();
            combatView.BindPresentationControllers(arena, player, enemy, projectile, support, throwable, pickup);
            RegisterAfterSystemCleanup(combatView.Dispose);

            RegisterUtility<ISurvivorCombatViewPort>(combatView);
            RegisterUtility<ISurvivorArenaPresentationPort>(arena);
            RegisterUtility<ISurvivorPlayerPresentationPort>(player);
            RegisterUtility<ISurvivorEnemyPresentationPort>(enemy);
            RegisterUtility<ISurvivorProjectilePresentationPort>(projectile);
            RegisterUtility<ISurvivorThrowablePresentationPort>(throwable);
            RegisterUtility<ISurvivorSupportWeaponPresentationPort>(support);
            RegisterUtility<ISurvivorPickupFeedbackPresentationPort>(pickup);
        }

        private void RegisterSystems()
        {
            RegisterSystem(new SettingsSystem());
            RegisterSystem(new WeaponPoseSettingsSystem());
            RegisterSystem(new AppStateSystem());
            RegisterSystem(new UnitSystem());
            RegisterSystem(new MobileInputSystem());
            RegisterSystem(new PlayerCameraSystem());
            RegisterSystem(new RuntimeLogSystem());
            RegisterSystem(new AudioSystem());
            RegisterSystem(new CombatSoundSystem());
            RegisterSystem(new HotKeySystem());
            RegisterMapSystem();
            RegisterSystem(new MapBuildSystem());
            RegisterSurvivorSystems();
            RegisterSystem(new ServerTestCmdSystem());
            RegisterSystem(new TestCmdSystem());
            RegisterSystem(new AppearanceGallerySceneFlowSystem());
            RegisterSystem(new RedPointSystem());
            RegisterSystem(new ResourceUpdateSystem());
            RegisterSystem(new OptionalGameplayResourceSystem());
        }

        /// <summary>按现有顺序注册幸存者规则、对局编排与场景流。</summary>
        private void RegisterSurvivorSystems()
        {
            RegisterSystem(new SurvivorEconomySystem());
            RegisterSystem(new SurvivorStatusEffectSystem());
            RegisterSystem(new SurvivorPlayerSystem());
            RegisterSystem(new SurvivorEnemySystem());
            RegisterSystem(new SurvivorEnemyEntrySystem());
            RegisterSystem(new SurvivorEnemyAuraSystem());
            RegisterSystem(new SurvivorEnemyAbilitySystem());
            RegisterSystem(new SurvivorHordeSystem());
            RegisterSystem(new SurvivorMagazineSystem());
            RegisterSystem(new SurvivorThrowableSystem());
            RegisterSystem(new SurvivorDroneSystem());
            RegisterSystem(new SurvivorSupportWeaponSystem());
            RegisterSystem(new SurvivorWeaponModifierSystem());
            RegisterSystem(new SurvivorWeaponSystem());
            RegisterSystem(new SurvivorAutoAttackSystem());
            RegisterSystem(new SurvivorManualAttackSystem());
            RegisterSystem(new SurvivorUpgradeSystem());
            RegisterSystem(new SurvivorRecoverySystem());
            RegisterSystem(new SurvivorWeaponUpgradeSystem());
            RegisterSystem(new SurvivorDraftSystem());
            RegisterSystem(new SurvivorPickupSystem());
            RegisterSystem(new SurvivorWeatherSystem());
            RegisterSystem(new SurvivorSystem());
            RegisterSystem(new SurvivorSceneFlowSystem());
            RegisterSystem(new DefenseWaveSystem());
            RegisterSystem(new DefenseDeploymentSystem());
            RegisterSystem(new DefenseSupplySystem());
            RegisterSystem(new DefenseBackpackSystem());
            RegisterSystem(new DefenseGroundWeaponSystem());
            RegisterSystem(new DefenseWorkshopSystem());
            RegisterSystem(new DefenseFacilitySystem());
            RegisterSystem(new DefenseResearchSystem());
            RegisterSystem(new DefenseEnemyTargetSystem());
            RegisterSystem(new DefenseRunSystem());
            RegisterSystem(new RunMissionSystem());
        }

        /// <summary>注册联机基础设施、账号、房间和聊天服务。</summary>
        private void RegisterOnline()
        {
            var runtime = new NetworkRuntime();
            RegisterAfterSystemCleanup(runtime.Dispose);
            runtime.Initialize();
            RegisterUtility<INetworkRuntime>(runtime);
            RegisterUtility<INetworkConfigProvider>(new StreamingAssetsNetworkConfigProvider());
            RegisterUtility<IOnlineAccountPreferenceStore>(new OnlineAccountPreferenceStore());
            RegisterSystem(new OnlineAccountSystem());
            RegisterSystem(new OnlineRoomSystem());
            RegisterSystem(new OnlineRoomChatSystem());
        }

        /// <summary>联机系统就绪后，将帧更新和应用回调绑定到容器中的实际依赖。</summary>
        protected override void OnInitialized()
        {
            var lifecycle = new OnlineAccountLifecycleController();
            RegisterBeforeSystemCleanup(lifecycle.Dispose);
            lifecycle.Initialize(GetUtility<INetworkRuntime>(), GetSystem<OnlineAccountSystem>());
        }

        /// <summary>先停止外部联机回调，让业务系统关闭时仍能使用网络运行时。</summary>
        protected override void OnDeinit()
        {
            var errors = new List<Exception>();
            foreach (var cleanup in beforeSystemCleanup)
                CollectCleanupError(errors, cleanup);
            beforeSystemCleanup.Clear();

            if (errors.Count > 0)
                throw new AggregateException("游戏外部回调清理失败。", errors);
        }

        /// <summary>业务停止后释放架构持有的表现和网络资源，各项独立清理。</summary>
        protected override void OnDeinitialized()
        {
            var errors = new List<Exception>();
            CollectCleanupError(errors, () => GetUtility<ViewCtrlRegistry>()?.DisposeAll());
            foreach (var cleanup in afterSystemCleanup)
                CollectCleanupError(errors, cleanup);
            afterSystemCleanup.Clear();

            if (errors.Count > 0)
                throw new AggregateException("游戏资源清理失败。", errors);
        }

        private void RegisterBeforeSystemCleanup(Action cleanup)
        {
            beforeSystemCleanup.Add(cleanup ?? throw new ArgumentNullException(nameof(cleanup)));
        }

        private void RegisterAfterSystemCleanup(Action cleanup)
        {
            afterSystemCleanup.Add(cleanup ?? throw new ArgumentNullException(nameof(cleanup)));
        }
    }
}
