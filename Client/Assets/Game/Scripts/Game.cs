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
        private PlayerCtrl playerCtrl;
        private EnemyCtrl enemyCtrl;
        private LootCtrl lootCtrl;
        private ProjectileCtrl projectileCtrl;
        private INetworkRuntime networkRuntime;
        private OnlineAccountLifecycleController networkLifecycle;
        private SurvivorCombatViewController survivorCombatView;

        protected override void Init()
        {
            RegisterModels();
            RegisterUtilities();
            RegisterMapControllers();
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

        /// <summary>创建地图控制器并注册供运行时系统使用的端口。</summary>
        private void RegisterMapControllers()
        {
            playerCtrl = new PlayerCtrl(this);
            projectileCtrl = new ProjectileCtrl(this);
            enemyCtrl = new EnemyCtrl(this);
            lootCtrl = new LootCtrl(this);

            RegisterUtility<IPlayerRuntimePortProvider>(playerCtrl);
            RegisterUtility<IProjectilePresentationPort>(projectileCtrl);
            RegisterUtility<IEnemyPresentationPort>(enemyCtrl);
            RegisterUtility<ILootPresentationPort>(lootCtrl);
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

            survivorCombatView = new SurvivorCombatViewController();
            survivorCombatView.BindPresentationControllers(arena, player, enemy, projectile, support, throwable, pickup);

            RegisterUtility<ISurvivorCombatViewPort>(survivorCombatView);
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
            RegisterSystem(new MapSceneSystem(projectileCtrl, playerCtrl, enemyCtrl, lootCtrl));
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
            RegisterSystem(new SurvivorUpgradeSystem());
            RegisterSystem(new SurvivorRecoverySystem());
            RegisterSystem(new SurvivorWeaponUpgradeSystem());
            RegisterSystem(new SurvivorDraftSystem());
            RegisterSystem(new SurvivorPickupSystem());
            RegisterSystem(new SurvivorSystem());
            RegisterSystem(new SurvivorSceneFlowSystem());
        }

        /// <summary>注册联机基础设施、账号、房间和聊天服务。</summary>
        private void RegisterOnline()
        {
            networkRuntime = new NetworkRuntime();
            networkRuntime.Initialize();
            RegisterUtility<INetworkRuntime>(networkRuntime);
            RegisterUtility<INetworkConfigProvider>(new StreamingAssetsNetworkConfigProvider());
            RegisterUtility<IOnlineAccountPreferenceStore>(new OnlineAccountPreferenceStore());
            RegisterSystem(new OnlineAccountSystem());
            RegisterSystem(new OnlineRoomSystem());
            RegisterSystem(new OnlineRoomChatSystem());
        }

        /// <summary>联机系统就绪后，将帧更新和应用回调绑定到容器中的实际依赖。</summary>
        protected override void OnInitialized()
        {
            networkLifecycle = new OnlineAccountLifecycleController();
            networkLifecycle.Initialize(GetUtility<INetworkRuntime>(), GetSystem<OnlineAccountSystem>());
        }

        /// <summary>先停止外部联机回调，让业务系统关闭时仍能使用网络运行时。</summary>
        protected override void OnDeinit()
        {
            var lifecycle = networkLifecycle;
            networkLifecycle = null;
            lifecycle?.Dispose();
        }

        /// <summary>业务停止后释放架构持有的表现和网络资源，各项独立清理。</summary>
        protected override void OnDeinitialized()
        {
            var errors = new List<Exception>();
            CollectCleanupError(errors, () => survivorCombatView?.Dispose());
            CollectCleanupError(errors, () => lootCtrl?.ReleaseAll());
            CollectCleanupError(errors, () => enemyCtrl?.ReleaseAll());
            CollectCleanupError(errors, () => playerCtrl?.ReleaseAll());
            CollectCleanupError(errors, () => projectileCtrl?.ReleaseAll());
            CollectCleanupError(errors, () => GetUtility<ViewCtrlRegistry>()?.DisposeAll());
            CollectCleanupError(errors, () => networkRuntime?.Dispose());

            survivorCombatView = null;
            lootCtrl = null;
            enemyCtrl = null;
            playerCtrl = null;
            projectileCtrl = null;
            networkRuntime = null;

            if (errors.Count > 0)
                throw new AggregateException("游戏资源清理失败。", errors);
        }
    }
}
