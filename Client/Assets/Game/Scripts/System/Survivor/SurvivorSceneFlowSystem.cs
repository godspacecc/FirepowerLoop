using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using QFramework;

namespace Game
{
    /// <summary>幸存者入口、退出与界面协调；不调用闯关存档事务。</summary>
    public sealed class SurvivorSceneFlowSystem : AbstractSystem
    {
        /// <summary>串行化开局和退出，生命周期结束取消所有未完成入口。</summary>
        private bool busy;
        /// <summary>同一场地故障只展示一次；返回失败时可重新提供退出操作。</summary>
        private string shownBattleError;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();

        protected override void OnInit()
        {
            this.RegisterEvent<SurvivorChangedEvent>(_ => RefreshPresentation());
        }

        protected override void OnDeinit()
        {
            lifetime.Cancel();
            lifetime.Dispose();
        }

        /// <summary>完整入口流程：资源预检、配置验证、地图加载及对局启动由场景流统一串行化。</summary>
        public UniTask<SurvivorSceneFlowResult> StartAsync(CancellationToken cancellationToken = default) =>
            StartSurvivorAsync(cancellationToken);

        /// <summary>系统持有完整开局互斥、加载界面及资源准备，不依赖菜单界面的存活状态。</summary>
        private async UniTask<SurvivorSceneFlowResult> StartSurvivorAsync(CancellationToken cancellationToken)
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
            bool ready = false;
            busy = true;
            try
            {
                if (restoreStartUI)
                {
                    // 先由场景流接管入口遮罩，再退出菜单；资源准备和地图加载共用该入口事务。
                    loading = UIHelper.ShowUI<LoadingUICtrl>();
                    if (loading == null || !loading.IsShow())
                    {
                        UIHelper.HideUI<SurvivorEntryUICtrl>();
                        return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.ResourcePreparationFailed, "无法显示开局加载界面");
                    }
                    loadingRequest = loading.BeginSurvivorEntryPreparation();
                    UIHelper.HideUI<SurvivorEntryUICtrl>();
                    UIHelper.HideUI<StartUICtrl>();
                    await UniTask.NextFrame(linked.Token);
                }
                else
                {
                    UIHelper.HideUI<SurvivorEntryUICtrl>();
                }

                // 资源查询、下载确认与下载进度属于同一开局事务，不由开始界面编排。
                var preparation = this.GetUtility<IGameplayResourcePreparation>();
                if (preparation != null && !await preparation.PrepareAsync(
                        OptionalGameplayResourceSystem.SurvivorScope, cancellationToken: linked.Token))
                    return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.EntryCancelled, "开局资源未准备完成");
                linked.Token.ThrowIfCancellationRequested();

                var result = await StartSurvivorSceneAsync(linked.Token, loading, loadingRequest);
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

        /// <summary>资源准备通过后才验证运行配置并进入地图事务；失败清理本次现场。</summary>
        private async UniTask<SurvivorSceneFlowResult> StartSurvivorSceneAsync(
            CancellationToken cancellationToken, LoadingUICtrl loading, int loadingRequest)
        {
            if (cancellationToken.IsCancellationRequested || lifetime.IsCancellationRequested)
                return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.EntryCancelled, "幸存者开局已取消");
            if (!this.GetUtility<IRuntimeConfigProvider>().TryGetSurvivor(out _, out var error))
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
                var result = await LoadBattlefieldAsync(cancellationToken);
                if (!result.Success) return result;
                entered = true;
                cancellationToken.ThrowIfCancellationRequested();
                loading?.ReportEntryPreparation(loadingRequest, .82f, "ui.loading.stage.Players");
                if (!system.TryStart(out errorCode,out errorDetail)) throw new SurvivorErrorException(errorCode,errorDetail);
                // 场景句柄就绪并不等于农场资源就绪；错误仍属于这次入场事务。
                loading?.ReportEntryPreparation(loadingRequest, .85f, "ui.arcade.island.loading");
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
                loading?.ReportEntryPreparation(loadingRequest, .95f, "ui.loading.stage.Activate");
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
                system.ConfirmBattlePrepared();
                if (!this.GetSystem<AppStateSystem>().TryTransition(AppState.Playing))
                    throw new SurvivorErrorException(SurvivorErrorCode.Unexpected,"幸存者战场无法进入可操作状态");
                UIHelper.ShowUI<SurvivorHudUICtrl>();
                return SurvivorSceneFlowResult.Ok();
            }
            catch (Exception exception)
            {
                system.Stop();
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
        private async UniTask<SurvivorSceneFlowResult> LoadBattlefieldAsync(CancellationToken cancellationToken)
        {
            var map = this.GetModel<MapSceneModel>();
            if (map.CurrentMapId == MapIds.Arcade && map.CurrentMode == MapPreparationMode.Survivor &&
                map.CurrentHandle != null && map.CurrentHandle.IsValid)
                return SurvivorSceneFlowResult.Ok();

            var result = await this.GetSystem<MapSceneSystem>().LoadSurvivorMapAsync(cancellationToken);
            if (!result.Success) return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.SceneLoadFailed,result.Error);
            return SurvivorSceneFlowResult.Ok();
        }

        /// <summary>先释放地图，再切回主菜单。等待一帧让场景对象先完成销毁。</summary>
        private async UniTask<SurvivorSceneFlowResult> UnloadBattlefieldAsync(CancellationToken cancellationToken)
        {
            bool hadMap = this.GetModel<MapSceneModel>().CurrentHandle != null;
            var result = await this.GetSystem<MapSceneSystem>().UnloadCurrentMapAsync(cancellationToken);
            if (!result.Success) return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.SceneLoadFailed,result.Error);

            this.GetSystem<AppStateSystem>().TryTransition(AppState.Paused);
            UIHelper.HideUI<PauseUICtrl>();
            if (hadMap) await UniTask.NextFrame();
            UIHelper.ShowUI<StartUICtrl>();
            return SurvivorSceneFlowResult.Ok();
        }

        /// <summary>保存结果成功后才释放现场；失败保留已结束结果供再次退出重试。</summary>
        public async UniTask<SurvivorSceneFlowResult> ReturnToMenuAsync(CancellationToken cancellationToken = default)
        {
            if (busy) return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.SceneBusy,"幸存者场景正在切换");
            var system = this.GetSystem<SurvivorSystem>();
            if (system.Snapshot.Active && !system.TryFinish(out var error))
                return SurvivorSceneFlowResult.Fail(SurvivorErrorCode.Unexpected,error);
            busy = true;
            try
            {
                var result = await UnloadBattlefieldAsync(cancellationToken);
                if (result.Success)
                {
                    system.Stop();
                    UIHelper.HideUI<SurvivorUpgradeUICtrl>();
                    UIHelper.HideUI<SurvivorHudUICtrl>();
                    UIHelper.HideUI<SurvivorResultUICtrl>();
                }
                return result;
            }
            finally { busy = false; }
        }

        /// <summary>先完成原局保存和释放，再走同一开局事务，防止复用旧敌人及强化。</summary>
        public async UniTask<SurvivorSceneFlowResult> RestartAsync(CancellationToken cancellationToken = default)
        {
            var result = await ReturnToMenuAsync(cancellationToken);
            return result.Success ? await StartSurvivorAsync(cancellationToken) : result;
        }

        /// <summary>只打开已采用的升级窗口，领域状态决定候选与暂停。</summary>
        private void RefreshPresentation()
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
                if (UIHelper.GetUICtrl<SurvivorResultUICtrl>()?.IsShow() != true)
                    UIHelper.ShowUI<SurvivorResultUICtrl>();
                return;
            }
            if (snapshot.Active && this.GetSystem<SurvivorDraftSystem>().HasOffer &&
                UIHelper.GetUICtrl<SurvivorUpgradeUICtrl>()?.IsShow() != true)
                UIHelper.ShowUI<SurvivorUpgradeUICtrl>();
        }

        /// <summary>复用现有错误弹窗；损坏现场提供返回入口，不允许继续静默暂停。</summary>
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

        /// <summary>故障退出只卸载无效现场；不伪造死亡、放弃结果或触碰闯关存档。</summary>
        private async UniTask ReturnFromFailedBattleAsync()
        {
            if (busy) return;
            busy = true;
            try
            {
                var result = await UnloadBattlefieldAsync(default);
                if (!result.Success) { shownBattleError = null; ShowBattleFailure(SurvivorErrorText.Format(result.ErrorCode,result.ErrorDetail)); return; }
                this.GetSystem<SurvivorSystem>().Stop();
                UIHelper.HideUI<SurvivorUpgradeUICtrl>();
                UIHelper.HideUI<SurvivorHudUICtrl>();
            }
            catch (Exception exception) { shownBattleError = null; ShowBattleFailure(exception.Message); }
            finally { busy = false; }
        }
    }
}
