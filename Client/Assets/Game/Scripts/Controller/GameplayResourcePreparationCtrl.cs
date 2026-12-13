using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using QFramework;

namespace Game
{
    /// <summary>进入玩法前检查并准备资源；失败或取消不会改变地图、存档或账号。</summary>
    public interface IGameplayResourcePreparation : IUtility
    {
        UniTask<bool> PrepareAsync(string mapId, Func<bool> isCurrent = null, CancellationToken cancellationToken = default);
    }

    /// <summary>玩法资源准备控制器，负责检查并准备进入玩法所需的资源。</summary>
    public sealed class GameplayResourcePreparationCtrl : IGameplayResourcePreparation, IController
    {
        private readonly IArchitecture architecture;
        private int generation;
        private bool busy;
        public GameplayResourcePreparationCtrl(IArchitecture architecture) => this.architecture = architecture;
        public IArchitecture GetArchitecture() => architecture;

        public async UniTask<bool> PrepareAsync(string mapId, Func<bool> isCurrent = null, CancellationToken cancellationToken = default)
        {
            if (busy || cancellationToken.IsCancellationRequested || isCurrent != null && !isCurrent()) return false;
            busy = true;
            int request = ++generation;
            LoadingUICtrl loading = null;
            MessageUICtrl message = null;
            List<MessageButtonConfig> confirmationButtons = null;
            bool downloading = false;
            try
            {
                var resources = this.GetSystem<OptionalGameplayResourceSystem>();
                var query = resources.QueryMap(mapId);
                if (cancellationToken.IsCancellationRequested || isCurrent != null && !isCurrent()) return false;
                if (query.State == OptionalGameplayResourceState.Ready) return true;
                if (query.State != OptionalGameplayResourceState.NeedsDownload)
                {
                    Log.Warning("[GameplayResourcePreparationCtrl] 资源检查失败：" + query.Error);
                    Notify.ShowFloatTips(Texts.OptionalContentUnavailable);
                    return false;
                }

                string name = mapId == OptionalGameplayResourceSystem.SurvivorScope ? Texts.SurvivorMode : Texts.OptionalContentArcade;
                var confirmation = new UniTaskCompletionSource<bool>();
                confirmationButtons = new List<MessageButtonConfig>
                    {
                        new MessageButtonConfig { ButtonText = Texts.CommonConfirm, Role = MessageButtonRole.Confirm,
                            OnClick = () => confirmation.TrySetResult(true) },
                        new MessageButtonConfig { ButtonText = Texts.CommonCancel, Role = MessageButtonRole.Cancel,
                            OnClick = () => confirmation.TrySetResult(false) }
                    };
                Notify.ShowMessage(Texts.OptionalContentTitle,
                    Texts.OptionalContentConfirm(name, ResourceDownloadSize.Format(query.TotalBytes), query.FileCount),
                    confirmationButtons);
                message = UIHelper.GetUICtrl<MessageUICtrl>();
                // 等待确认时也检查调用方是否仍有效；迟到的按钮只结束当前等待，不再开始资源准备。
                while (confirmation.Task.Status == UniTaskStatus.Pending)
                {
                    if (resources.IsReleased || cancellationToken.IsCancellationRequested || isCurrent != null && !isCurrent() ||
                        message?.IsShowingButtons(confirmationButtons) != true) return false;
                    await UniTask.Yield();
                }
                if (!await confirmation.Task || cancellationToken.IsCancellationRequested || isCurrent != null && !isCurrent()) return false;
                loading = UIHelper.ShowUI<LoadingUICtrl>();
                if (loading == null || !loading.IsShow()) return false;
                downloading = true;
                loading.BeginResourceDownload(request, new OptionalGameplayDownloadProgress(0, query.TotalBytes, 0, query.FileCount));
                var result = await resources.DownloadMapAsync(mapId, query.Version,
                    progress => loading?.SetResourceDownloadProgress(request, progress), cancellationToken, isCurrent);
                if (!result.Success) Log.Warning("[玩法下载] " + result.Error);
                loading.EndResourceDownload(request, result.Success);
                downloading = false;
                return result.Success && !cancellationToken.IsCancellationRequested && (isCurrent == null || isCurrent());
            }
            catch (Exception exception)
            {
                Log.Warning("[GameplayResourcePreparationCtrl] 资源准备失败：" + exception.Message);
                Notify.ShowFloatTips(Texts.OptionalContentFailed);
                return false;
            }
            finally
            {
                // 仅清理本请求仍拥有的确认框，不能隐藏其他业务覆盖的新弹窗。
                if (message?.IsShowingButtons(confirmationButtons) == true) message.Hide();
                if (downloading) loading?.EndResourceDownload(request, false);
                busy = false;
            }
        }
    }
}
