using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者场景流程，负责进入、退出和重开战斗，并处理战斗失败。</summary>
    public sealed class SurvivorSceneFlowSystem : AbstractSystem
    {
        /// <summary>一次只处理一个开局或退出请求；系统关闭时取消未完成的请求。</summary>
        private bool busy;
        /// <summary>当前据点防守地图的场内表现。</summary>
        private readonly DefenseWorldViewCtrl defenseWorld = new DefenseWorldViewCtrl();
        /// <summary>同一场地故障只提示一次；退出失败时仍保留退出入口。</summary>
        private string shownBattleError;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();

        protected override void OnInit()
        {
            this.RegisterEvent<SurvivorChangedEvent>(RefreshPresentation);
            LifeCycle.RegisterLateUpdate(defenseWorld.FaceHealthBars);
        }

        protected override void OnDeinit()
        {
            lifetime.Cancel();
            lifetime.Dispose();
            LifeCycle.UnregisterLateUpdate(defenseWorld.FaceHealthBars);
            defenseWorld.Stop();
        }

        /// <summary>系统持有完整开局互斥、加载界面及资源准备，不依赖菜单界面的存活状态。</summary>
        /// <param name="cancellationToken">请求取消本次开局时使用的信号。</param>
        public UniTask<SurvivorSceneFlowResult> StartAsync(CancellationToken cancellationToken = default)
            => StartRunAsync(null, null, () => this.GetSystem<SurvivorAutoAttackSystem>(), cancellationToken);

        /// <summary>通过统一的场景流程启动据点防守新局。</summary>
        public UniTask<SurvivorSceneFlowResult> StartDefenseAsync(CancellationToken cancellationToken = default)
        {
            if (!this.GetUtility<IRuntimeConfigProvider>().TryGetDefense(out var config, out var error))
                return UniTask.FromResult(SurvivorSceneFlowResult.Fail(SurvivorErrorCode.ResourcePreparationFailed, error));
            return StartRunAsync(config, null, BeginDefensePrimaryAttack, cancellationToken);
        }

        /// <summary>按玩家选中的地图开始据点对局。</summary>
        public UniTask<SurvivorSceneFlowResult> StartDefenseAsync(string mapId, CancellationToken cancellationToken = default)
        {
            if (!this.GetUtility<IRuntimeConfigProvider>().TryGetDefenseMap(mapId, out _, out var config, out var error))
                return UniTask.FromResult(SurvivorSceneFlowResult.Fail(SurvivorErrorCode.ResourcePreparationFailed, error));
            return StartRunAsync(config, null, BeginDefensePrimaryAttack, cancellationToken);
        }

        /// <summary>据点开局与续局共用手动攻击，输入来自当前战场 HUD。</summary>
        private ISurvivorPrimaryAttack BeginDefensePrimaryAttack() =>
            this.GetSystem<SurvivorManualAttackSystem>().BeginRun(ReadDefensePrimaryAim);

        private static Vector2? ReadDefensePrimaryAim(out bool held)
        {
            held = false;
            return UIHelper.GetUICtrl<DefenseHudUICtrl>()?.ReadPrimaryAim(out held);
        }

        private async UniTask<SurvivorSceneFlowResult> StartRunAsync(
            DefenseConfigCatalogDefinition defenseConfig, DefenseRunSaveData save,
            Func<ISurvivorPrimaryAttack> createPrimaryAttack, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested || lifetime.IsCancellationRequested)
            {
                UIHelper.HideUI<SurvivorEntryUICtrl>();
                return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.EntryCancelled, "幸存者开局已取消");
            }
            if (busy)
            {
                UIHelper.HideUI<SurvivorEntryUICtrl>();
                return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.SceneBusy, "幸存者场景正在切换");
            }

            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, lifetime.Token);
            var startUI = UIHelper.GetUICtrl<StartUICtrl>();
            bool restoreStartUI = startUI != null && startUI.IsShow();
            LoadingUICtrl loading = null;
            int loadingRequest = 0;
            ResourceLoadHandle artworkHandle = default;
            bool ready = false;
            busy = true;
            try
            {
                if (restoreStartUI || defenseConfig != null)
                {
                    // 在遮罩第一帧之前确定地图背景，后续下载和地图事件沿用该图。
                    var defenseMap = defenseConfig?.Map;
                    Sprite artwork = null;
                    if (!string.IsNullOrWhiteSpace(defenseMap?.LoadingBackgroundAddress))
                    {
                        var completion = new UniTaskCompletionSource<Sprite>();
                        artworkHandle = ResourceLoader.LoadAssetAsync<Sprite>(defenseMap.LoadingBackgroundAddress,
                            sprite => completion.TrySetResult(sprite));
                        artwork = await completion.Task.AttachExternalCancellation(linked.Token);
                    }
                    linked.Token.ThrowIfCancellationRequested();
                    loading = UIHelper.GetOrCreateUI<LoadingUICtrl>();
                    if (defenseConfig != null)
                    {
                        loadingRequest = loading.BeginDefenseEntryPreparation(
                            defenseMap?.MapId ?? MapIds.Arcade, artwork, artworkHandle);
                        artworkHandle = default;
                    }
                    else
                    {
                        loadingRequest = loading.BeginSurvivorEntryPreparation();
                    }
                    if (loading == null || !loading.IsShow())
                    {
                        UIHelper.HideUI<SurvivorEntryUICtrl>();
                        return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.ResourcePreparationFailed, "无法显示开局加载界面");
                    }
                    UIHelper.HideUI<SurvivorEntryUICtrl>();
                    UIHelper.HideUI<GameModeSelectUICtrl>();
                    UIHelper.HideUI<DefenseMapSelectUICtrl>();
                    UIHelper.HideUI<StartUICtrl>();
                    await UniTask.NextFrame(linked.Token);
                }
                else
                {
                    UIHelper.HideUI<SurvivorEntryUICtrl>();
                }

                // 开局所需资源的检查、下载确认和进度都由这里处理；开始界面只负责启动开局流程。
                var preparation = this.GetUtility<IGameplayResourcePreparation>();
                if (preparation != null && !await preparation.PrepareAsync(
                        OptionalGameplayResourceSystem.SurvivorScope, cancellationToken: linked.Token))
                    return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.EntryCancelled, "开局资源未准备完成");
                linked.Token.ThrowIfCancellationRequested();

                var result = await StartSurvivorSceneAsync(linked.Token, loading, loadingRequest, defenseConfig,
                    save, createPrimaryAttack);
                ready = result.Success;
                return result;
            }
            catch (OperationCanceledException)
            {
                return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.EntryCancelled, "幸存者开局已取消");
            }
            catch (Exception exception)
            {
                return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.Unexpected, exception.Message);
            }
            finally
            {
                if (artworkHandle.IsValid) ResourceLoader.Release(artworkHandle);
                UIHelper.HideUI<SurvivorEntryUICtrl>();
                loading?.EndEntryPreparation(loadingRequest, ready);
                busy = false;
                // 开局失败且状态已恢复暂停时回到开始页；成功则由对局接管界面。
                if (!ready && restoreStartUI && !lifetime.IsCancellationRequested)
                {
                    var appState = this.GetModel<AppStateModel>().CurrentState.Value;
                    if (appState == AppState.Paused)
                        UIHelper.ShowUI<StartUICtrl>();
                    else
                        Log.Warning($"[SurvivorSceneFlowSystem] 开局失败后未回到暂停状态（{appState}），不恢复开始界面。");
                }
            }
        }

        /// <summary>先准备所需资源，再检查开局配置并进入地图；任一步失败都会清理本次开局。</summary>
        private async UniTask<SurvivorSceneFlowResult> StartSurvivorSceneAsync(
            CancellationToken cancellationToken, LoadingUICtrl loading, int loadingRequest,
            DefenseConfigCatalogDefinition defenseConfig, DefenseRunSaveData save,
            Func<ISurvivorPrimaryAttack> createPrimaryAttack)
        {
            if (cancellationToken.IsCancellationRequested || lifetime.IsCancellationRequested)
                return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.EntryCancelled, "幸存者开局已取消");
            if (!this.GetUtility<IRuntimeConfigProvider>().TryGetSurvivor(out var survivorConfig, out var error))
                return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.ResourcePreparationFailed, error);
            if (this.GetSystem<SurvivorSystem>().Snapshot.Active)
                return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.RunAlreadyActive, "请先结束当前幸存者局");
            var system = this.GetSystem<SurvivorSystem>();
            if (!this.GetSystem<SurvivorEconomySystem>().TrySelectCharacter(this.GetModel<SurvivorModel>().SelectedCharacter,out var errorCode,out var errorDetail))
                return SurvivorSceneFlowResult.Fail(errorCode,errorDetail);
            if (!system.TryPrepare(out errorCode,out errorDetail))
                return SurvivorSceneFlowResult.Fail(errorCode,errorDetail);
            shownBattleError = null;
            bool entered = false;
            try
            {
                if (defenseConfig?.Map != null)
                    defenseConfig.Gameplay = await LoadDefenseGameplayAsync(defenseConfig.Map, cancellationToken);
                var result = await LoadBattlefieldAsync(cancellationToken, defenseConfig?.Map?.MapId);
                if (!result.Success) return result;
                entered = true;
                cancellationToken.ThrowIfCancellationRequested();
                if (defenseConfig?.Gameplay != null)
                {
                    var map = this.GetModel<MapSceneModel>();
                    await this.GetSystem<MapBuildSystem>().PrepareAsync(defenseConfig.Map.MapId,
                        map.CurrentHandle.Context, defenseConfig.Gameplay.HalfSize,
                        survivorConfig.Layout.BarrelHealth, cancellationToken);
                }
                loading?.ReportEntryPreparationText(loadingRequest, .82f, () => Texts.LoadingStagePlayers);
                if (save != null) this.GetModel<SurvivorModel>().SelectedCharacter = save.CharacterId;
                UnityEngine.Vector2? deploymentPosition = null;
                if (defenseConfig != null && save == null)
                    deploymentPosition = this.GetSystem<DefenseDeploymentSystem>().PickPlayerSpawn(defenseConfig);
                if (!system.TryStart(out errorCode, out errorDetail, deploymentPosition, defenseConfig?.Gameplay,
                        defenseConfig?.Rule.RifleReserveCapacity ?? 0, createPrimaryAttack))
                    throw new SurvivorErrorException(errorCode, errorDetail);
                // 地图加载完成不代表农场资源已就绪；资源出错时仍按本次进入失败处理。
                loading?.ReportEntryPreparationText(loadingRequest, .85f, () => Texts.ArcadeIslandLoading);
                var arenaView = this.GetUtility<ISurvivorArenaPresentationPort>();
                var throwableView = this.GetUtility<ISurvivorThrowablePresentationPort>();
                float deadline = UnityEngine.Time.realtimeSinceStartup + 30f;
                while (!arenaView.IsRoundLayoutReady || !throwableView.IsSurvivorMolotovReady || !throwableView.IsSurvivorSlimeBottleReady)
                {
                    if (!string.IsNullOrEmpty(arenaView.RoundLayoutLoadError ?? throwableView.SurvivorMolotovLoadError ?? throwableView.SurvivorSlimeBottleLoadError))
                        throw new SurvivorErrorException(SurvivorErrorCode.ResourcePreparationFailed,
                            arenaView.RoundLayoutLoadError ?? throwableView.SurvivorMolotovLoadError ?? throwableView.SurvivorSlimeBottleLoadError);
                    if (UnityEngine.Time.realtimeSinceStartup >= deadline)
                        throw new SurvivorErrorException(SurvivorErrorCode.ResourcePreparationFailed,"草地战场准备超时，请重试");
                    await UniTask.NextFrame(cancellationToken);
                }
                loading?.ReportEntryPreparationText(loadingRequest, .95f, () => Texts.LoadingStageActivate);
                float warmDeadline=UnityEngine.Time.realtimeSinceStartup+30f;
                while(true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if(!system.TryPrepareHordePresentation(out bool warmed,out error))
                        throw new SurvivorErrorException(SurvivorErrorCode.ResourcePreparationFailed,error);
                    if(warmed)break;
                    if(UnityEngine.Time.realtimeSinceStartup>=warmDeadline)
                        throw new SurvivorErrorException(SurvivorErrorCode.ResourcePreparationFailed,"尸潮角色准备超时，请重试");
                    await UniTask.NextFrame(cancellationToken);
                }
                if (defenseConfig != null)
                {
                    var defense = this.GetSystem<DefenseRunSystem>();
                    bool prepared = save == null
                        ? defense.StartNew(null, this.GetModel<SurvivorModel>().RunCharacter, defenseConfig, out error)
                        : defense.TryRestore(save, defenseConfig, out error);
                    if (!prepared) throw new SurvivorErrorException(SurvivorErrorCode.Unexpected, error);
                    var mapRoot = this.GetModel<MapSceneModel>().CurrentHandle?.Context?.DynamicObjectRoot;
                    if (mapRoot == null)
                        throw new SurvivorErrorException(SurvivorErrorCode.SceneLoadFailed, "缺少据点防守地图对象根");
                    defenseWorld.Begin(mapRoot, defenseConfig, arenaView);
                    float defenseDeadline = UnityEngine.Time.realtimeSinceStartup + 30f;
                    while (!defenseWorld.IsReady)
                    {
                        if (defenseWorld.LoadError != null)
                            throw new SurvivorErrorException(SurvivorErrorCode.ResourcePreparationFailed, defenseWorld.LoadError);
                        if (UnityEngine.Time.realtimeSinceStartup >= defenseDeadline)
                            throw new SurvivorErrorException(SurvivorErrorCode.ResourcePreparationFailed, "据点防守 Prefab 准备超时，请重试");
                        await UniTask.NextFrame(cancellationToken);
                    }
                    cancellationToken.ThrowIfCancellationRequested();
                    if (mapRoot == null || this.GetModel<MapSceneModel>().CurrentHandle?.Context?.DynamicObjectRoot != mapRoot)
                        throw new SurvivorErrorException(SurvivorErrorCode.SceneLoadFailed, "据点防守资源准备期间地图已切换");
                    this.GetUtility<ISurvivorEnemyPresentationPort>().BindDefenseWeaponPrefabs(defenseWorld.GetCarriedWeaponPrefab);
                }
                system.ConfirmBattlePrepared();
                if (defenseConfig != null) RefreshDefenseWorld();
                if (!this.GetSystem<AppStateSystem>().TryTransition(AppState.Playing))
                    throw new SurvivorErrorException(SurvivorErrorCode.Unexpected,"幸存者战场无法进入可操作状态");
                UIHelper.ShowUI<SurvivorHudUICtrl>();
                if (defenseConfig != null)
                {
                    var hud = UIHelper.ShowUI<DefenseHudUICtrl>();
                    if (!hud.IsShow())
                        throw new SurvivorErrorException(SurvivorErrorCode.ResourcePreparationFailed, "据点防守战斗界面加载失败");
                }
                return SurvivorSceneFlowResult.Ok();
            }
            catch (Exception exception)
            {
                system.Stop();
                if (defenseConfig != null) this.GetSystem<DefenseRunSystem>().Stop();
                UIHelper.HideUI<SurvivorHudUICtrl>();
                UIHelper.HideUI<DefenseHudUICtrl>();
                defenseWorld.Stop();
                if (entered && !lifetime.IsCancellationRequested)
                    await UnloadBattlefieldAsync(default);
                if (exception is SurvivorErrorException survivorError)
                    return SurvivorSceneFlowResult.Fail(survivorError.ErrorCode,survivorError.Detail);
                if (exception is OperationCanceledException)
                    return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.EntryCancelled,"幸存者开局已取消");
                return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.Unexpected,exception.Message);
            }
        }

        /// <summary>加载幸存者地图前确保加载界面已订阅，失败由原入口处理。</summary>
        private async UniTask<SurvivorSceneFlowResult> LoadBattlefieldAsync(CancellationToken cancellationToken, string defenseMapId = null)
        {
            var map = this.GetModel<MapSceneModel>();
            if (map.CurrentMapId == (defenseMapId ?? MapIds.Arcade) && map.CurrentMode == MapPreparationMode.Survivor &&
                map.CurrentHandle != null && map.CurrentHandle.IsValid)
                return SurvivorSceneFlowResult.Ok();

            var maps = this.GetSystem<MapSceneSystem>();
            var result = defenseMapId == null ? await maps.LoadSurvivorMapAsync(cancellationToken)
                : await maps.LoadDefenseMapAsync(defenseMapId, cancellationToken);
            if (!result.Success) return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.SceneLoadFailed,result.Error);
            return SurvivorSceneFlowResult.Ok();
        }

        private static async UniTask<DefenseMapGameplayData> LoadDefenseGameplayAsync(
            DefenseMapOption map, CancellationToken cancellationToken)
        {
            var completion = new UniTaskCompletionSource<TextAsset>();
            var handle = ResourceLoader.LoadAssetAsync<TextAsset>(map.GameplayDataAddress,
                asset => completion.TrySetResult(asset));
            try
            {
                var asset = await completion.Task.AttachExternalCancellation(cancellationToken);
                if (asset == null)
                    throw new InvalidOperationException($"无法读取据点地图玩法数据：{map.GameplayDataAddress}");
                return DefenseMapGameplayData.Read(asset.bytes);
            }
            finally { ResourceLoader.Release(handle); }
        }

        /// <summary>先释放地图，再切回主菜单。等待一帧让场景对象先完成销毁。</summary>
        private async UniTask<SurvivorSceneFlowResult> UnloadBattlefieldAsync(CancellationToken cancellationToken, bool showMenu = true)
        {
            bool hadMap = this.GetModel<MapSceneModel>().CurrentHandle != null;
            var result = await this.GetSystem<MapSceneSystem>().UnloadCurrentMapAsync(cancellationToken);
            if (!result.Success) return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.SceneLoadFailed,result.Error);

            defenseWorld.Stop();
            UIHelper.HideUI<DefenseHudUICtrl>();
            this.GetSystem<AppStateSystem>().TryTransition(AppState.Paused);
            UIHelper.HideUI<PauseUICtrl>();
            if (hadMap) await UniTask.NextFrame();
            if (showMenu) UIHelper.ShowUI<StartUICtrl>();
            return SurvivorSceneFlowResult.Ok();
        }

        /// <summary>结算存档成功后才清理对局；保存失败时保留结果，允许重试。</summary>
        public async UniTask<SurvivorSceneFlowResult> ReturnToMenuAsync(CancellationToken cancellationToken = default)
        {
            if (busy) return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.SceneBusy,"幸存者场景正在切换");
            if (cancellationToken.IsCancellationRequested) return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.EntryCancelled);
            var system = this.GetSystem<SurvivorSystem>();
            busy = true;
            string stage = "SaveMapLayout";
            try
            {
                if (!this.GetSystem<MapBuildSystem>().TrySave(out var layoutError))
                {
                    Log.Error($"[SurvivorSceneFlowSystem] ReturnToMenu/SaveMapLayout: {layoutError}");
                    return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.Unexpected, layoutError);
                }
                stage = "SaveResult";
                // 先占用退场流程，保存结算时发布的状态不会再次打开结算界面。
                if (system.Snapshot.Active && !system.TryFinish(out var error))
                {
                    Log.Error($"[SurvivorSceneFlowSystem] ReturnToMenu/SaveResult: {error}");
                    return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.Unexpected, Texts.PauseErrorReturnMainMenuFailed);
                }

                stage = "UnloadBattlefield";
                var result = await UnloadBattlefieldAsync(cancellationToken, showMenu: false);
                if (!result.Success)
                {
                    if (cancellationToken.IsCancellationRequested)
                        return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.EntryCancelled);
                    Log.Error($"[SurvivorSceneFlowSystem] ReturnToMenu/UnloadBattlefield: {result.ErrorDetail}");
                    return SurvivorSceneFlowResult.Fail(result.ErrorCode, Texts.PauseErrorReturnMainMenuFailed);
                }

                stage = "StopRun";
                system.Stop();
                this.GetSystem<DefenseRunSystem>()?.Stop();
                UIHelper.HideUI<SurvivorUpgradeUICtrl>();
                UIHelper.HideUI<SurvivorHudUICtrl>();
                UIHelper.HideUI<SurvivorResultUICtrl>();

                stage = "ShowMenu";
                UIHelper.ShowUI<StartUICtrl>();
                return result;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.EntryCancelled);
            }
            catch (Exception exception)
            {
                Log.Error($"[SurvivorSceneFlowSystem] ReturnToMenu/{stage}: {exception}");
                return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.Unexpected, Texts.PauseErrorReturnMainMenuFailed);
            }
            finally { busy = false; }
        }

        /// <summary>保存据点防守进行中状态后退回主菜单，不把本局标记为放弃。</summary>
        public async UniTask<SurvivorSceneFlowResult> SaveDefenseAndReturnToMenuAsync(long playerId, CancellationToken cancellationToken = default)
        {
            if (busy) return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.SceneBusy, "幸存者场景正在切换");
            var defense = this.GetSystem<DefenseRunSystem>();
            if (!defense.TrySave(playerId, out var saveError))
                return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.Unexpected, saveError);
            busy = true;
            try
            {
                var result = await UnloadBattlefieldAsync(cancellationToken);
                if (result.Success)
                {
                    this.GetSystem<SurvivorSystem>().Stop();
                    defense.Stop();
                    UIHelper.HideUI<SurvivorUpgradeUICtrl>();
                    UIHelper.HideUI<SurvivorHudUICtrl>();
                    UIHelper.HideUI<SurvivorResultUICtrl>();
                }
                return result;
            }
            finally { busy = false; }
        }

        /// <summary>读取据点防守存档，加载地图后恢复各模块状态并进入可操作状态。</summary>
        public UniTask<SurvivorSceneFlowResult> ContinueDefenseAsync(long playerId, CancellationToken cancellationToken = default)
        {
            if (!DefenseRunSystem.IsPersistenceEnabled)
                return UniTask.FromResult(SurvivorSceneFlowResult.Fail(SurvivorErrorCode.EntryCancelled));
            if (busy) return UniTask.FromResult(SurvivorSceneFlowResult.Fail(SurvivorErrorCode.SceneBusy, "幸存者场景正在切换"));
            var store = new DefenseRunFileStore(playerId);
            if (!store.TryRead(out var save, out var readError))
                return UniTask.FromResult(SurvivorSceneFlowResult.Fail(SurvivorErrorCode.Unexpected, readError));
            if (save == null) return UniTask.FromResult(SurvivorSceneFlowResult.Fail(SurvivorErrorCode.EntryCancelled, "没有可继续的据点防守存档"));
            var provider = this.GetUtility<IRuntimeConfigProvider>();
            if (!provider.TryGetDefenseMap(save.MapId, out _, out var defenseConfig, out var configError))
                return UniTask.FromResult(SurvivorSceneFlowResult.Fail(SurvivorErrorCode.ResourcePreparationFailed, configError));
            if (save.RuleId != defenseConfig.Rule.Id)
                return UniTask.FromResult(SurvivorSceneFlowResult.Fail(SurvivorErrorCode.Unexpected, "据点防守存档与当前地图配置不匹配"));
            return StartRunAsync(defenseConfig, save, BeginDefensePrimaryAttack, cancellationToken);
        }

        /// <summary>重开前先保存并清理当前对局，再按新局流程开始，避免沿用旧敌人和强化。</summary>
        public async UniTask<SurvivorSceneFlowResult> RestartAsync(CancellationToken cancellationToken = default)
        {
            bool defending = this.GetSystem<DefenseRunSystem>()?.IsActive == true;
            string mapId = this.GetModel<MapSceneModel>().CurrentMapId;
            var result = await ReturnToMenuAsync(cancellationToken);
            if (!result.Success) return result;
            if (!defending) return await StartAsync(cancellationToken);
            return mapId == MapIds.Arcade ? await StartDefenseAsync(cancellationToken)
                : await StartDefenseAsync(mapId, cancellationToken);
        }

        /// <summary>只在有可选强化时打开升级界面；对局系统负责候选卡和暂停状态。</summary>
        private void RefreshPresentation(SurvivorChangedEvent _)
        {
            var system = this.GetSystem<SurvivorSystem>();
            var snapshot = system.Snapshot;
            var error = system.LastError;
            if (snapshot.Active && !snapshot.Finished && !busy && !string.IsNullOrEmpty(error))
            {
                ShowBattleFailure(error);
                return;
            }
            if (snapshot.Active && snapshot.Finished && !busy)
            {
                UIHelper.HideUI<SurvivorUpgradeUICtrl>();
                UIHelper.HideUI<SurvivorHudUICtrl>();
                UIHelper.HideUI<DefenseHudUICtrl>();
                if (UIHelper.GetUICtrl<SurvivorResultUICtrl>()?.IsShow() != true)
                    UIHelper.ShowUI<SurvivorResultUICtrl>();
                return;
            }
            if (snapshot.Active && this.GetSystem<SurvivorDraftSystem>().HasOffer &&
                UIHelper.GetUICtrl<SurvivorUpgradeUICtrl>()?.IsShow() != true)
                UIHelper.ShowUI<SurvivorUpgradeUICtrl>();
        }

        /// <summary>只从已提交的据点防守状态恢复场内表现。</summary>
        internal void RefreshDefenseWorld() => defenseWorld.Sync(this.GetModel<DefenseRunModel>(),
            this.GetModel<DefenseFacilityModel>(), this.GetModel<DefenseSupplyModel>(), this.GetModel<DefenseGroundWeaponModel>());

        /// <summary>在拆除事务成功当帧刷新建筑与敌人显示。</summary>
        internal void RefreshDefenseDemolition()
        {
            RefreshDefenseWorld();
            this.GetSystem<SurvivorEnemySystem>().SyncEnemyPresentations();
        }

        /// <summary>将 HUD 指针投影到当前据点地图地面。</summary>
        internal bool TryProjectDefenseGround(Vector2 screen, out Vector2 position)
            => defenseWorld.TryProjectGround(screen, out position);

        /// <summary>在地图根节点下显示当前选址占地。</summary>
        internal void ShowDefensePlacement(Vector2 position, Vector2 halfExtents, bool allowed)
            => defenseWorld.ShowPlacement(position, halfExtents, allowed);

        /// <summary>结束据点 HUD 选址预览。</summary>
        internal void HideDefensePlacement() => defenseWorld.HidePlacement();

        /// <summary>场地损坏时显示错误弹窗和返回按钮，避免玩家停在无法继续的暂停界面。</summary>
        private void ShowBattleFailure(string error)
        {
            if (shownBattleError == error) return;
            shownBattleError = error;
            Log.Error("[SurvivorSceneFlowSystem] 战场失效：" + error);
            Notify.ShowMessage(Texts.SaveErrorLoadFailed, error,
                new System.Collections.Generic.List<MessageButtonConfig> {
                    new MessageButtonConfig { ButtonText = Texts.CommonConfirm,
                        Role = MessageButtonRole.Confirm, OnClick = () => ReturnFromFailedBattleAsync().Forget() }
                });
        }

        /// <summary>损坏场地只会被卸载，不会记作死亡或放弃，也不会修改闯关存档。</summary>
        private async UniTask ReturnFromFailedBattleAsync()
        {
            if (busy) return;
            busy = true;
            try
            {
                var result = await UnloadBattlefieldAsync(default);
                if (!result.Success) { shownBattleError = null; ShowBattleFailure(SurvivorErrorText.Format(result.ErrorCode,result.ErrorDetail)); return; }
                this.GetSystem<SurvivorSystem>().Stop();
                this.GetSystem<DefenseRunSystem>()?.Stop();
                UIHelper.HideUI<SurvivorUpgradeUICtrl>();
                UIHelper.HideUI<SurvivorHudUICtrl>();
            }
            catch (Exception exception) { shownBattleError = null; ShowBattleFailure(exception.Message); }
            finally { busy = false; }
        }
    }
}
