using System;
using Cysharp.Threading.Tasks;
using QFramework;
using UnityEngine.EventSystems;

namespace Game
{
    /// <summary>联机登录控制器，负责显示账号状态并提交登录和房间操作。</summary>
    public sealed class OnlineLoginUICtrl : BaseUICtrl
    {
        private OnlineLoginUI UI => BaseUI as OnlineLoginUI;
        /// <summary>每次操作或隐藏时递增，使旧异步回调失效。</summary>
        private int operationGeneration;
        private bool isVisible;
        // 注册确认仅短暂持有本次输入，隐藏、取消或提交立即清理，绝不写入偏好。
        private string registrationUser, registrationPassword;
        private OnlineOperationState lastNoticeOperationState;
        private OnlineAccountResultCode lastNoticeResultCode;
        private static bool requestArcadeRoomMode;
        private bool arcadeRoomMode;
        /// <summary>从主菜单双人入口发起的登录，认证成功后自动交还大厅导航。</summary>
        private bool enterLobbyAfterLogin;

        /// <summary>双人入口：已认证直接进入大厅；未认证只补登录步骤，成功后自动进入大厅。</summary>
        public static void ShowForArcadeLobby()
        {
            if (Game.Interface.GetModel<OnlineAccountModel>().Snapshot.Value.IsAuthenticated)
            {
                UIHelper.HideUI<OnlineLoginUICtrl>();
                OnlineRoomUICtrl.ShowArcadeLobby();
                return;
            }
            requestArcadeRoomMode = true;
            OnlineLoginUICtrl controller = UIHelper.ShowUI<OnlineLoginUICtrl>();
            // Show 已可见时不会重进 OnShow，因此同步写入当前实例，保证入口意图不丢失。
            if (controller != null)
            {
                controller.arcadeRoomMode = true;
                controller.enterLobbyAfterLogin = true;
            }
        }

        public override UILayer Layer()
        {
            return UILayer.Dialog;
        }

        protected override string Path()
        {
            return "Online/OnlineLogin";
        }

        protected override void OnInit()
        {
            UI.ResultText.gameObject.SetActive(false);
            UI.LoginButton.onClick.AddListener(() => SubmitLogin().Forget());
            UI.LogoutButton.onClick.AddListener(() => SubmitLogout().Forget());
            if (UI.RoomButton != null)
            {
                UI.RoomButton.onClick.AddListener(OpenRoom);
            }
            UI.WorldButton.gameObject.SetActive(false);
            UI.CloseButton.onClick.AddListener(Hide);
            this.RegisterEvent<OnlineAccountChangedEvent>(evt => Render(evt.Snapshot))
                .UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<LanguageChangedEvent>(_ => Render(this.GetSystem<OnlineAccountSystem>().Snapshot))
                .UnRegisterWhenGameObjectDestroyed(BaseUI);
        }

        protected override void OnShow()
        {
            registrationUser = registrationPassword = null;
            isVisible = true;
            arcadeRoomMode = true;
            requestArcadeRoomMode = false;
            var snapshot = this.GetSystem<OnlineAccountSystem>().Snapshot;
            lastNoticeOperationState = snapshot.OperationState;
            lastNoticeResultCode = snapshot.LastResultCode;
            if (!snapshot.IsAuthenticated)
            {
                UI.UserNameInput.text = snapshot.LastUserName;
                UI.PasswordInput.text = string.Empty;
            }
            Render(snapshot);
        }

        protected override void OnHide()
        {
            registrationUser = registrationPassword = null;
            enterLobbyAfterLogin = false;
            isVisible = false;
            arcadeRoomMode = false;
            operationGeneration++;
            ClearPasswordAndFocus();
            this.GetSystem<OnlineAccountSystem>().CloseAnonymousSession();
        }

        /// <summary>登录成功后打开房间界面；房间界面会按当前玩法显示对应内容。</summary>
        private void OpenRoom()
        {
            if (arcadeRoomMode)
            {
                OnlineRoomUICtrl.ShowArcadeLobby();
                return;
            }

            UIHelper.ShowUI<OnlineRoomUICtrl>();
        }

        /// <summary>提交账号登录；账号系统读取网络设置，本弹窗不保存或覆盖服务器地址。</summary>
        private UniTask SubmitLogin()
        {
            return RunOperation((system, user, password) => system.LoginAsync(user, password), true);
        }

        private async UniTask SubmitLogout()
        {
            registrationUser = registrationPassword = null;
            int generation = ++operationGeneration;
            try
            {
                SetInputsEnabled(false);
                await this.GetSystem<OnlineAccountSystem>().LogoutAsync();
                if (generation == operationGeneration && UI != null)
                {
                    ClearPasswordAndFocus();
                }
            }
            catch (OperationCanceledException)
            {
                RestoreAfterCancellation(generation);
            }
            catch (Exception exception)
            {
                Log.Error($"[OnlineLoginUICtrl] 注销异常：generation={generation} exception={exception}");
                RestoreAfterUnexpectedFailure(generation);
            }
        }

        private async UniTask RunOperation(System.Func<OnlineAccountSystem, string, string, System.Threading.Tasks.Task<OnlineAccountOperationResult>> operation,
            bool offerRegistration = false)
        {
            registrationUser = registrationPassword = null;
            int generation = ++operationGeneration;
            try
            {
                SetInputsEnabled(false);
                string user = UI.UserNameInput.text;
                string password = UI.PasswordInput.text;
                var result = await operation(this.GetSystem<OnlineAccountSystem>(), user, password);
                if (generation == operationGeneration && UI != null)
                {
                    ClearPasswordAndFocus();
                    if (offerRegistration && isVisible && result.Code == OnlineAccountResultCode.PasswordWrong)
                        OfferRegistration(user, password, generation);
                }
            }
            catch (OperationCanceledException)
            {
                RestoreAfterCancellation(generation);
            }
            catch (Exception exception)
            {
                Log.Error($"[OnlineLoginUICtrl] 账号操作异常：generation={generation} exception={exception}");
                RestoreAfterUnexpectedFailure(generation);
            }
        }

        private void OfferRegistration(string user, string password, int generation)
        {
            registrationUser = user; registrationPassword = password;
            Notify.ShowMessage(Texts.OnlineRegister, Texts.OnlineRegisterConfirm,
                new System.Collections.Generic.List<MessageButtonConfig>
                {
                    new MessageButtonConfig { ButtonText = Texts.CommonCancel, Role = MessageButtonRole.Cancel,
                        OnClick = () => { if (generation == operationGeneration) registrationUser = registrationPassword = null; } },
                    new MessageButtonConfig { ButtonText = Texts.OnlineRegister, Role = MessageButtonRole.Confirm,
                        OnClick = () =>
                        {
                            if (!isVisible || generation != operationGeneration) return;
                            string name = registrationUser, secret = registrationPassword;
                            registrationUser = registrationPassword = null;
                            RunOperation((system, _, __) => system.RegisterAsync(name, secret)).Forget();
                        } }
                });
        }

        private void RestoreAfterUnexpectedFailure(int generation)
        {
            if (generation != operationGeneration || UI == null)
            {
                return;
            }

            SetInputsEnabled(true);
            ClearPasswordAndFocus();
            Notify.ShowFloatTips(OnlineAccountText.Result(OnlineAccountResultCode.UnknownFailure));
        }

        private void RestoreAfterCancellation(int generation)
        {
            if (generation == operationGeneration && UI != null)
            {
                SetInputsEnabled(true);
            }
        }

        private void Render(OnlineAccountSnapshot snapshot)
        {
            if (UI == null)
            {
                return;
            }

            if (isVisible && enterLobbyAfterLogin && snapshot.IsAuthenticated)
            {
                enterLobbyAfterLogin = false;
                Hide();
                OnlineRoomUICtrl.ShowArcadeLobby();
                return;
            }

            bool anonymous = !snapshot.IsAuthenticated;
            UI.AnonymousRoot.SetActive(anonymous);
            UI.AuthenticatedRoot.SetActive(!anonymous);
            SetInputsEnabled(snapshot.OperationState == OnlineOperationState.Idle);

            if (snapshot.IsAuthenticated)
            {
                UI.AuthenticatedUserText.text = snapshot.UserName;
                UI.AuthenticatedPlayerText.text = Texts.OnlinePlayerId(snapshot.PlayerId);
            }

            ShowSnapshotNotice(snapshot);
        }

        private void ShowSnapshotNotice(OnlineAccountSnapshot snapshot)
        {
            bool changed = snapshot.OperationState != lastNoticeOperationState ||
                           snapshot.LastResultCode != lastNoticeResultCode;
            lastNoticeOperationState = snapshot.OperationState;
            lastNoticeResultCode = snapshot.LastResultCode;

            if (!isVisible || !changed)
            {
                return;
            }

            string message = snapshot.OperationState == OnlineOperationState.Idle
                ? OnlineAccountText.Result(snapshot.LastResultCode)
                : OnlineAccountText.Operation(snapshot.OperationState);
            Notify.ShowFloatTips(message);
        }

        private void SetInputsEnabled(bool enabled)
        {
            if (UI == null)
            {
                return;
            }

            bool anonymousInputsEnabled = enabled;
            UI.UserNameInput.interactable = anonymousInputsEnabled;
            UI.PasswordInput.interactable = anonymousInputsEnabled;
            UI.LoginButton.interactable = anonymousInputsEnabled;
            UI.LogoutButton.interactable = enabled;
            if (UI.RoomButton != null)
            {
                UI.RoomButton.interactable = enabled && this.GetSystem<OnlineAccountSystem>().Snapshot.IsAuthenticated;
            }
        }

        private void ClearPasswordAndFocus()
        {
            if (UI?.PasswordInput != null)
            {
                UI.PasswordInput.text = string.Empty;
            }

            EventSystem.current?.SetSelectedGameObject(null);
        }
    }


    /// <summary>联机账号文案，负责把账号操作结果转换为玩家可读提示。</summary>
    public static class OnlineAccountText
    {
        /// <summary>返回账号结果对应的提示文案。</summary>
        /// <param name="code">要转换为文案的账号结果。</param>
        public static string Result(OnlineAccountResultCode code)
        {
            switch (code)
            {
                case OnlineAccountResultCode.AccountCreated: return Texts.OnlineAccountCreated;
                case OnlineAccountResultCode.InvalidUserName: return Texts.OnlineErrorUsername;
                case OnlineAccountResultCode.InvalidPassword: return Texts.OnlineErrorPassword;
                case OnlineAccountResultCode.RateLimited: return Texts.OnlineErrorRateLimited;
                case OnlineAccountResultCode.AccountLocked: return Texts.OnlineErrorLocked;
                case OnlineAccountResultCode.AccountDisabled: return Texts.OnlineErrorDisabled;
                case OnlineAccountResultCode.AccountBanned: return Texts.OnlineErrorBanned;
                case OnlineAccountResultCode.InvalidNetworkConfig: return Texts.OnlineErrorConfig;
                case OnlineAccountResultCode.ConnectFailed: return Texts.OnlineErrorConnectFailed;
                case OnlineAccountResultCode.ConnectTimeout: return Texts.OnlineErrorConnectTimeout;
                case OnlineAccountResultCode.RequestTimeout: return Texts.OnlineErrorRequestTimeout;
                case OnlineAccountResultCode.UserNameExists: return Texts.OnlineErrorUsernameExists;
                case OnlineAccountResultCode.AccountOrPasswordWrong: return Texts.OnlineErrorAccountOrPassword;
                case OnlineAccountResultCode.PasswordWrong: return Texts.OnlineErrorPasswordWrong;
                case OnlineAccountResultCode.NotLoggedIn: return Texts.OnlineErrorNotLoggedIn;
                case OnlineAccountResultCode.ServiceUnavailable: return Texts.OnlineErrorServiceUnavailable;
                case OnlineAccountResultCode.SessionConflict: return Texts.OnlineErrorSessionConflict;
                case OnlineAccountResultCode.RegisterSuccessLoginFailed: return Texts.OnlineErrorRegisterLoginFailed;
                case OnlineAccountResultCode.Disconnected: return Texts.OnlineErrorDisconnected;
                case OnlineAccountResultCode.SessionReplaced: return Texts.OnlineErrorSessionReplaced;
                case OnlineAccountResultCode.PreferenceSaveFailed: return Texts.OnlineErrorPreferenceSave;
                case OnlineAccountResultCode.OperationInProgress: return Texts.OnlineErrorBusy;
                case OnlineAccountResultCode.Success: return Texts.OnlineSuccess;
                case OnlineAccountResultCode.None: return string.Empty;
                default: return Texts.OnlineErrorUnknown;
            }
        }

        public static string Operation(OnlineOperationState state)
        {
            switch (state)
            {
                case OnlineOperationState.LoggingIn: return Texts.OnlineLoggingIn;
                case OnlineOperationState.Registering: return Texts.OnlineRegistering;
                case OnlineOperationState.LoggingOut: return Texts.OnlineLoggingOut;
                default: return string.Empty;
            }
        }
    }
}
