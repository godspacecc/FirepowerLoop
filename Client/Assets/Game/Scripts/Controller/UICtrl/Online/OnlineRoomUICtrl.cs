using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using QFramework;
using UnityEngine.EventSystems;
using UnityEngine;
using TMPro;

namespace Game
{
    /// <summary>联机房间控制器，负责显示房间和聊天状态并处理大厅操作。</summary>
    public sealed class OnlineRoomUICtrl : BaseUICtrl
    {
        /// <summary>匹配只校验大厅协议版本，不读取关卡或战斗配置。</summary>
        private const string LobbyFingerprint = "room-lobby-v1";
        private const float ChatBottomFollowTolerance = 0.02f;

        private OnlineRoomUI UI => BaseUI as OnlineRoomUI;
        private int operationGeneration;
        private int chatGeneration;
        private bool chatSubmitInFlight;
        private OnlineRoomSnapshot latest = OnlineRoomSnapshot.Empty();
        private OnlinePublicRoomListSnapshot latestPublicRooms = OnlinePublicRoomListSnapshot.Empty();
        private OnlineRoomChatSnapshot latestChat = OnlineRoomChatSnapshot.Empty();
        private readonly List<OnlineRoomChatMessageSnapshot> chatMessages = new List<OnlineRoomChatMessageSnapshot>();
        private long displayedChatRoomId;
        private bool chatListFilled;
        private bool publicRoomListFilled;
        private bool isVisible;
        private static bool requestPrivateLobby;
        private bool privateLobby;
        private OnlineRoomOperationState lastNoticeOperationState;
        private OnlineRoomResultCode lastNoticeResultCode;
        /// <summary>仅属于当前界面的聊天展开状态；隐藏、离房或换房时重置。</summary>
        private bool chatExpanded;
        /// <summary>记录本房间已显示的最大消息编号；0 表示还没有读取过聊天记录。</summary>
        private long observedChatSequence;
        private bool chatHistoryObserved;
        /// <summary>历史基线后、面板收起时收到的消息数；打开面板即清零，不写入业务 Model。</summary>
        private int unreadChatCount;

        public static void ShowArcadeLobby()
        {
            requestPrivateLobby = true;
            var controller = UIHelper.ShowUI<OnlineRoomUICtrl>();
            requestPrivateLobby = false;
            if (controller == null || controller.privateLobby) return;
            controller.privateLobby = true;
            controller.ApplyModeVisibility();
            controller.SetButtons();
        }

        public override UILayer Layer()
        {
            return UILayer.Dialog;
        }

        protected override string Path()
        {
            return "Online/OnlineRoom";
        }

        protected override void OnInit()
        {
            UI.CreateButton.onClick.AddListener(() => SubmitCreate().Forget());
            UI.JoinButton.onClick.AddListener(() => SubmitJoin().Forget());
            UI.RefreshRoomListButton.onClick.AddListener(() => SubmitMatch().Forget());
            UI.LoadMoreButton.onClick.AddListener(() => LoadMorePublicRooms(showFailureTip: true).Forget());
            UI.LeaveButton.onClick.AddListener(() => SubmitLeave().Forget());
            UI.CloseButton.onClick.AddListener(Hide);
            UI.MemberList.AddItemRefreshListener(RenderMember);
            UI.PublicRoomList.AddItemRefreshListener(RenderPublicRoom);
            UI.ChatMessageList.AddItemRefreshListener(RenderChatMessage);
            UI.ChatSendButton.onClick.AddListener(() => SubmitChat().Forget());
            UI.ChatInput.onSubmit.AddListener(_ => SubmitChat().Forget());
            UI.ChatOpenButton.onClick.AddListener(() => SetChatExpanded(true));
            UI.ChatCloseButton.onClick.AddListener(() => SetChatExpanded(false));
            this.RegisterEvent<OnlineRoomChangedEvent>(evt => Render(evt.Snapshot))
                .UnRegisterWhenGameObjectDestroyed(BaseUI);
            // 界面销毁时自动取消订阅；隐藏期间不更新界面，重新显示时读取最新状态。
            this.RegisterEvent<OnlinePublicRoomListChangedEvent>(evt =>
                {
                    if (isVisible && UI != null && !latest.HasRoom)
                    {
                        RenderPublicRooms(evt.Snapshot);
                    }
                })
                .UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<LanguageChangedEvent>(RefreshDynamicLocalizedText)
                .UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<OnlineRoomChatChangedEvent>(evt => RenderChat(evt.Snapshot))
                .UnRegisterWhenGameObjectDestroyed(BaseUI);
            UI.ChatInput.lineType = TMPro.TMP_InputField.LineType.SingleLine;
        }

        protected override void OnShow()
        {
            isVisible = true;
            SetChatExpanded(false);
            OnlineRoomSnapshot snapshot = this.GetSystem<OnlineRoomSystem>().Snapshot;
            privateLobby = requestPrivateLobby;
            latestPublicRooms = this.GetSystem<OnlineRoomSystem>().PublicRooms;
            lastNoticeOperationState = snapshot.OperationState;
            lastNoticeResultCode = snapshot.LastResultCode;
            Render(snapshot);
            RenderChat(this.GetSystem<OnlineRoomChatSystem>().Snapshot);
            ApplyModeVisibility();
            if (!snapshot.HasRoom && !privateLobby) RefreshPublicRooms(showFailureTip: false).Forget();
        }

        protected override void OnHide()
        {
            SetChatExpanded(false);
            InvalidateViewOperations();
            ClearChatList();
            EventSystem.current?.SetSelectedGameObject(null);
        }

        protected override void OnUnload()
        {
            InvalidateViewOperations();
            chatMessages.Clear();
            latest = OnlineRoomSnapshot.Empty();
            latestChat = OnlineRoomChatSnapshot.Empty();
            displayedChatRoomId = 0;
            chatListFilled = false;
            publicRoomListFilled = false;
            chatExpanded = false;
            observedChatSequence = 0;
            chatHistoryObserved = false;
            unreadChatCount = 0;
        }

        private void InvalidateViewOperations()
        {
            isVisible = false;
            operationGeneration++;
            publicRoomListRequestGeneration++;
            chatGeneration++;
            chatSubmitInFlight = false;
        }

        private async UniTask SubmitCreate()
        {
            int generation = ++operationGeneration;
            try
            {
                if (privateLobby)
                    await this.GetSystem<OnlineRoomSystem>().CreateArcadeRoomAsync(Application.version, LobbyFingerprint);
                else
                    await this.GetSystem<OnlineRoomSystem>().CreateRoomAsync();
            }
            catch (System.Exception exception)
            {
                Log.Error($"[OnlineRoomUICtrl] 创建提交失败：generation={generation}，异常={exception}");
                if (generation == operationGeneration && UI != null)
                {
                    Notify.ShowFloatTips(OnlineRoomText.Result(OnlineRoomResultCode.UnknownFailure));
                }
            }
        }

        private async UniTask SubmitJoin()
        {
            await SubmitJoin(UI.RoomCodeInput.text);
        }

        /// <summary>只匹配房间与玩家，入房后继续停留在大厅。</summary>
        private async UniTask SubmitMatch()
        {
            if (!privateLobby)
            {
                await RefreshPublicRooms(showFailureTip: true);
                return;
            }

            int generation = ++operationGeneration;
            try
            {
                await this.GetSystem<OnlineRoomSystem>().MatchArcadeRoomAsync(Application.version, LobbyFingerprint);
            }
            catch (System.Exception exception)
            {
                Log.Error($"[OnlineRoomUICtrl] 匹配提交失败：generation={generation}，异常={exception}");
                if (generation == operationGeneration && UI != null)
                    Notify.ShowFloatTips(OnlineRoomText.Result(OnlineRoomResultCode.UnknownFailure));
            }
        }

        private async UniTask SubmitJoin(string roomCode)
        {
            int generation = ++operationGeneration;
            try
            {
                if (privateLobby)
                    await this.GetSystem<OnlineRoomSystem>().JoinArcadeRoomAsync(roomCode, Application.version, LobbyFingerprint);
                else
                    await this.GetSystem<OnlineRoomSystem>().JoinRoomAsync(roomCode);
                if (generation == operationGeneration && UI != null)
                {
                    UI.RoomCodeInput.text = OnlineRoomSystem.NormalizeRoomCode(roomCode);
                }
            }
            catch (System.Exception exception)
            {
                Log.Error($"[OnlineRoomUICtrl] 加入提交失败：generation={generation}，异常={exception}");
                if (generation == operationGeneration && UI != null)
                {
                    Notify.ShowFloatTips(OnlineRoomText.Result(OnlineRoomResultCode.UnknownFailure));
                }
            }
        }

        private async UniTask SubmitLeave()
        {
            int generation = ++operationGeneration;
            try
            {
                await this.GetSystem<OnlineRoomSystem>().LeaveRoomAsync();
            }
            catch (System.Exception exception)
            {
                Log.Error($"[OnlineRoomUICtrl] 离开提交失败：generation={generation}，异常={exception}");
                if (generation == operationGeneration && UI != null)
                {
                    Notify.ShowFloatTips(OnlineRoomText.Result(OnlineRoomResultCode.UnknownFailure));
                }
            }
        }

        private void ApplyModeVisibility()
        {
            if (UI == null) return;
            UI.PublicRoomList.gameObject.SetActive(!privateLobby);
            UI.PublicRoomListStateText.gameObject.SetActive(!privateLobby);
            UI.RefreshRoomListButton.gameObject.SetActive(true);
            UI.RefreshRoomListButtonText.text = privateLobby ? Texts.ArcadeOnlineMatch : Texts.OnlineRoomListRefresh;
            UI.CreateButtonText.text = privateLobby ? Texts.ArcadeOnlineCreate : Texts.OnlineRoomCreate;
            UI.JoinButtonText.text = privateLobby ? Texts.ArcadeOnlineJoin : Texts.OnlineRoomJoin;
            UI.WorldButtonText.text = privateLobby ? Texts.ArcadeOnlineOpen : Texts.OnlineWorldEnter;
        }

        private void Render(OnlineRoomSnapshot snapshot)
        {
            bool wasInRoom = latest.HasRoom;
            // 界面隐藏时只保存最新房间数据，不更新已隐藏或即将重建的界面对象。
            if (!isVisible)
            {
                latest = snapshot;
                return;
            }
            if (snapshot.HasRoom && latest.HasRoom && snapshot.RoomId != latest.RoomId)
            {
                ClearChatList();
            }
            latest = snapshot;
            if (UI == null)
            {
                return;
            }

            UI.EmptyRoot.SetActive(!snapshot.HasRoom);
            UI.JoinedRoot.SetActive(snapshot.HasRoom);
            if (!snapshot.HasRoom)
            {
                ClearChatList();
            }
            UI.CurrentRoomCodeText.text = snapshot.RoomCode;
            ShowSnapshotNotice(snapshot);
            UI.DisconnectHintRoot.SetActive(snapshot.ConnectionLost);
            UI.MemberList.totalCount = snapshot.Members.Count;
            UI.MemberList.RefreshCells();
            SetButtons();
            UI.ChatInput.interactable = snapshot.HasRoom && !snapshot.ConnectionLost;
            UI.ChatSendButton.interactable = snapshot.HasRoom && !snapshot.ConnectionLost && !chatSubmitInFlight;
            RefreshChatPresentation();
            if (!snapshot.HasRoom && !privateLobby)
            {
                RenderPublicRooms(this.GetSystem<OnlineRoomSystem>().PublicRooms);
                if (wasInRoom) RefreshPublicRooms(showFailureTip: false).Forget();
            }
        }

        /// <summary>自动读取由列表状态反馈，按钮请求失败时同时提示当前界面。</summary>
        private async UniTask RefreshPublicRooms(bool showFailureTip)
        {
            int generation = ++publicRoomListRequestGeneration;
            OnlineRoomResultCode code;
            try
            {
                code = (await this.GetSystem<OnlineRoomSystem>().RefreshPublicRoomsAsync()).Code;
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception exception)
            {
                if (!IsCurrentPublicRoomRequest(generation)) return;
                Log.Error($"[OnlineRoomUICtrl] 刷新公开房间列表异常：{exception}");
                code = OnlineRoomResultCode.UnknownFailure;
            }
            FinishPublicRoomRequest(generation, code, showFailureTip, true);
        }

        /// <summary>加载下一页，忽略加载期间重复触发的操作。</summary>
        private async UniTask LoadMorePublicRooms(bool showFailureTip)
        {
            if (latestPublicRooms.State != OnlinePublicRoomListState.Idle) return;
            int generation = ++publicRoomListRequestGeneration;
            OnlineRoomResultCode code;
            try
            {
                code = (await this.GetSystem<OnlineRoomSystem>().LoadMorePublicRoomsAsync()).Code;
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception exception)
            {
                if (!IsCurrentPublicRoomRequest(generation)) return;
                Log.Error($"[OnlineRoomUICtrl] 加载公开房间列表异常：{exception}");
                code = OnlineRoomResultCode.UnknownFailure;
            }
            FinishPublicRoomRequest(generation, code, showFailureTip, false);
        }

        private void RenderPublicRooms(OnlinePublicRoomListSnapshot snapshot)
        {
            latestPublicRooms = snapshot ?? OnlinePublicRoomListSnapshot.Empty();
            if (UI == null || !isVisible || latest.HasRoom)
            {
                return;
            }

            UI.PublicRoomListStateText.text = OnlinePublicRoomListText.State(latestPublicRooms);
            UI.PublicRoomList.totalCount = latestPublicRooms.Items.Count;
            bool replaced = latestPublicRooms.State == OnlinePublicRoomListState.Idle &&
                            latestPublicRooms.LastOperation == OnlinePublicRoomListOperation.Refresh &&
                            latestPublicRooms.LastResultCode == OnlineRoomResultCode.Success;
            if (!publicRoomListFilled || replaced)
            {
                UI.PublicRoomList.RefillCells(0);
                publicRoomListFilled = true;
            }
            else
            {
                UI.PublicRoomList.RefreshCells();
            }

            RefreshInteractionState();
        }

        private void RenderPublicRoom(UnityEngine.Transform item, int index)
        {
            if (index < 0 || index >= latestPublicRooms.Items.Count)
            {
                item.gameObject.SetActive(false);
                return;
            }

            OnlineRoomListItemBoxUI row = item.GetComponent<OnlineRoomListItemBoxUI>();
            if (row == null)
            {
                item.gameObject.SetActive(false);
                Log.Error("[OnlineRoomUICtrl] 公开房间行 Prefab 契约损坏：缺少 OnlineRoomListItemBoxUI。");
                return;
            }

            OnlinePublicRoomItem room = latestPublicRooms.Items[index];
            item.gameObject.SetActive(true);
            row.RoomCodeText.text = room.RoomCode;
            row.OwnerText.text = Texts.OnlineRoomListOwner(room.OwnerDisplayName);
            row.MemberCountText.text = Texts.OnlineRoomListMembers(room.MemberCount, room.Capacity);
            row.JoinButton.gameObject.SetActive(true);
            // LoopScrollRect 会复用同一个行实例；绑定当前房间前移除旧监听，避免点击后加入上一轮绑定的房间。
            row.JoinButton.RemoveAllOnClickEvents();
            row.JoinButton.OnClickEvent(OnPublicRoomJoin, room.RoomCode);
            row.JoinButton.interactable = CanJoinPublicRoom(room);
        }

        /// <summary>加入列表当前显示的公开房间。</summary>
        private void OnPublicRoomJoin(object[] args)
        {
            SubmitJoin(args.GetArg<string>(0)).Forget();
        }

        private async UniTask SubmitChat()
        {
            if (chatSubmitInFlight || UI == null)
            {
                return;
            }

            chatSubmitInFlight = true;
            int generation = ++chatGeneration;
            string content = UI.ChatInput.text;
            UI.ChatSendButton.interactable = false;
            try
            {
                OnlineRoomChatSendResult result = await this.GetSystem<OnlineRoomChatSystem>().SendAsync(content);
                if (generation != chatGeneration || UI == null)
                {
                    return;
                }

                if (result.ShouldClearInput)
                {
                    UI.ChatInput.SetTextWithoutNotify(string.Empty);
                }
                string message = OnlineRoomChatText.Result(result.Code);
                if (!string.IsNullOrEmpty(message))
                {
                    Notify.ShowFloatTips(message);
                }
            }
            catch (System.Exception exception)
            {
                Log.Error($"[OnlineRoomUICtrl] 聊天提交失败：generation={generation}，异常={exception}");
                if (generation == chatGeneration && UI != null)
                {
                    Notify.ShowFloatTips(OnlineRoomChatText.Result(OnlineRoomChatResultCode.UnknownFailure));
                }
            }
            finally
            {
                if (generation == chatGeneration && UI != null)
                {
                    chatSubmitInFlight = false;
                    UI.ChatSendButton.interactable = latest.HasRoom && !latest.ConnectionLost;
                }
            }
        }

        private void RenderChat(OnlineRoomChatSnapshot snapshot)
        {
            if (UI == null)
            {
                return;
            }

            if (!isVisible)
            {
                latestChat = snapshot;
                ClearChatList();
                return;
            }

            if (!latest.HasRoom || snapshot.RoomId == 0)
            {
                latestChat = snapshot;
                ClearChatList();
                UI.ChatStateText.text = OnlineRoomChatText.State(snapshot);
                return;
            }

            if (snapshot.RoomId != latest.RoomId)
            {
                Log.Warning($"[OnlineRoomUICtrl] 已忽略过期聊天快照：roomId={snapshot.RoomId}，currentRoomId={latest.RoomId}。");
                return;
            }

            if (!TryGetChatRowPrefab(out _))
            {
                return;
            }

            bool roomChanged = displayedChatRoomId != snapshot.RoomId;
            ObserveChat(snapshot, roomChanged);
            bool followBottom = !chatListFilled || roomChanged ||
                                UI.ChatMessageList.verticalNormalizedPosition <= ChatBottomFollowTolerance;
            latestChat = snapshot;
            chatMessages.Clear();
            chatMessages.AddRange(snapshot.Messages);
            displayedChatRoomId = snapshot.RoomId;

            UI.ChatStateText.text = OnlineRoomChatText.State(snapshot);
            UI.ChatInput.interactable = latest.HasRoom && !snapshot.ConnectionLost;
            UI.ChatSendButton.interactable = latest.HasRoom && !snapshot.ConnectionLost &&
                                             snapshot.SendState == OnlineRoomChatSendState.Idle && !chatSubmitInFlight;

            UI.ChatMessageList.totalCount = chatMessages.Count;
            RefreshChatPresentation();
            if (!chatExpanded)
            {
                // 展开列表时才创建所有房间项；收起时预览直接读取同一份数据，避免计算隐藏列表的布局。
                return;
            }
            if (followBottom)
            {
                UI.ChatMessageList.RefillCellsFromEnd(0);
                chatListFilled = true;
            }
            else
            {
                UI.ChatMessageList.RefreshCells();
            }
        }

        private void RenderChatMessage(UnityEngine.Transform item, int index)
        {
            if (index < 0 || index >= chatMessages.Count)
            {
                item.gameObject.SetActive(false);
                Log.Error($"[OnlineRoomUICtrl] 聊天消息行跳过刷新：index={index} 超出快照 count={chatMessages.Count}，行已隐藏。");
                return;
            }

            OnlineRoomChatMessageBoxUI row = item.GetComponent<OnlineRoomChatMessageBoxUI>();
            if (row == null)
            {
                item.gameObject.SetActive(false);
                Log.Error("[OnlineRoomUICtrl] 聊天消息行 Prefab 契约损坏：缺少 OnlineRoomChatMessageBoxUI，行已隐藏。");
                return;
            }

            if (!TryGetChatRowPrefab(out OnlineRoomChatMessageBoxUI design) ||
                row.SenderText == null || row.ContentText == null || row.TimeText == null || row.Background == null ||
                design.SenderText == null || design.ContentText == null || design.TimeText == null || design.Background == null)
            {
                item.gameObject.SetActive(false);
                Log.Error("[OnlineRoomUICtrl] 聊天消息行 Prefab 契约损坏：缺少文本和背景绑定，行已隐藏。");
                return;
            }

            var message = chatMessages[index];
            item.gameObject.SetActive(true);
            RestoreChatText(row.SenderText, design.SenderText, message.SenderDisplayName, design.SenderText.gameObject.activeSelf);
            RestoreChatText(row.ContentText, design.ContentText, message.Content, design.ContentText.gameObject.activeSelf);
            string timeText;
            try
            {
                timeText = DateTimeOffset.FromUnixTimeMilliseconds(message.ServerTime).ToLocalTime().ToString("HH:mm");
            }
            catch (ArgumentOutOfRangeException)
            {
                timeText = string.Empty;
            }

            RestoreChatText(row.TimeText, design.TimeText, timeText,
                !string.IsNullOrEmpty(timeText) && design.TimeText.gameObject.activeSelf);
            row.Background.gameObject.SetActive(design.Background.gameObject.activeSelf);
            row.Background.color = design.Background.color;
            row.Background.raycastTarget = false;
        }

        private bool TryGetChatRowPrefab(out OnlineRoomChatMessageBoxUI rowPrefab)
        {
            rowPrefab = null;
            if (UI.ChatMessageList != null && UI.ChatMessageList.prefabSource != null &&
                UI.ChatMessageList.prefabSource.prefab != null)
            {
                rowPrefab = UI.ChatMessageList.prefabSource.prefab.GetComponent<OnlineRoomChatMessageBoxUI>();
                if (rowPrefab != null)
                {
                    return true;
                }
            }

            Log.Error("[OnlineRoomUICtrl] 聊天列表 Prefab 契约损坏：LoopVerticalScrollRect.prefabSource.prefab 必须引用 OnlineRoomChatMessage.prefab，跳过刷新。");
            return false;
        }

        private static void RestoreChatText(TMPro.TMP_Text target, TMPro.TMP_Text design, string value, bool visible)
        {
            target.text = value;
            target.color = design.color;
            target.alignment = design.alignment;
            target.raycastTarget = design.raycastTarget;
            target.gameObject.SetActive(visible);
        }

        private void ClearChatList()
        {
            chatMessages.Clear();
            displayedChatRoomId = 0;
            chatListFilled = false;
            latestChat = OnlineRoomChatSnapshot.Empty();
            observedChatSequence = 0;
            chatHistoryObserved = false;
            unreadChatCount = 0;
            if (UI == null || UI.ChatMessageList == null)
            {
                return;
            }

            UI.ChatMessageList.totalCount = 0;
            UI.ChatMessageList.RefillCellsFromEnd(0);
            SetChatExpanded(false);
        }

        /// <summary>首次读取后只统计新消息，避免推送和请求重复计算未读数量。</summary>
        private void ObserveChat(OnlineRoomChatSnapshot snapshot, bool roomChanged)
        {
            if (roomChanged)
            {
                observedChatSequence = 0;
                chatHistoryObserved = false;
                unreadChatCount = 0;
                chatExpanded = false;
            }
            if (chatHistoryObserved && !chatExpanded)
            {
                unreadChatCount += snapshot.Messages.Count(message => message.ChatSequence > observedChatSequence);
            }
            foreach (var message in snapshot.Messages)
            {
                observedChatSequence = Math.Max(observedChatSequence, message.ChatSequence);
            }
            // 首次历史返回以前收到的内容也纳入基线，不把历史补齐标成未读推送。
            chatHistoryObserved |= snapshot.HistoryState == OnlineRoomChatHistoryState.Ready;
        }

        /// <summary>切换聊天面板并清理其输入焦点；收起保留草稿，展开读取当前消息并滚动到底部。</summary>
        private void SetChatExpanded(bool expanded)
        {
            chatExpanded = expanded && latest.HasRoom;
            if (UI == null) return;
            if (chatExpanded)
            {
                unreadChatCount = 0;
            }
            else
            {
                UI.ChatInput.DeactivateInputField();
                var selected = EventSystem.current?.currentSelectedGameObject;
                if (selected != null && selected.transform.IsChildOf(UI.ChatPanelRoot.transform))
                    EventSystem.current.SetSelectedGameObject(null);
            }
            RefreshChatPresentation();
            if (chatExpanded)
            {
                Canvas.ForceUpdateCanvases();
                UI.ChatMessageList.totalCount = chatMessages.Count;
                UI.ChatMessageList.RefillCellsFromEnd(0);
                chatListFilled = true;
            }
        }

        /// <summary>用当前聊天记录更新两条消息预览和未读提示，不额外保存一份聊天记录。</summary>
        private void RefreshChatPresentation()
        {
            if (UI == null) return;
            UI.ChatPanelRoot.SetActive(latest.HasRoom && chatExpanded);
            UI.ChatPreviewRoot.SetActive(latest.HasRoom && !chatExpanded);
            UI.ChatOpenButton.gameObject.SetActive(latest.HasRoom && !chatExpanded);
            UI.ChatUnreadText.gameObject.SetActive(!chatExpanded && unreadChatCount > 0);
            UI.ChatUnreadText.text = unreadChatCount > 99 ? "99+" : unreadChatCount.ToString();
            UI.ChatPreviewText.text = string.Join("\n", chatMessages.Skip(Math.Max(0, chatMessages.Count - 2))
                .Select(message => message.SenderDisplayName + ": " + message.Content));
            if (chatMessages.Count == 0) UI.ChatPreviewText.text = OnlineRoomChatText.State(latestChat);
        }

        private void ShowSnapshotNotice(OnlineRoomSnapshot snapshot)
        {
            bool changed = snapshot.OperationState != lastNoticeOperationState ||
                           snapshot.LastResultCode != lastNoticeResultCode;
            lastNoticeOperationState = snapshot.OperationState;
            lastNoticeResultCode = snapshot.LastResultCode;

            if (!isVisible || !changed)
            {
                return;
            }

            string message = snapshot.OperationState == OnlineRoomOperationState.Idle
                ? OnlineRoomText.Result(snapshot.LastResultCode)
                : OnlineRoomText.Operation(snapshot.OperationState);
            Notify.ShowFloatTips(message);
        }

        /// <summary>刷新房间成员一行中的姓名、身份、连接状态和外观颜色。</summary>
        private void RenderMember(UnityEngine.Transform item, int index)
        {
            if (index < 0 || index >= latest.Members.Count)
            {
                return;
            }

            OnlineRoomMemberBoxUI memberBox = item.GetComponent<OnlineRoomMemberBoxUI>();
            if (memberBox == null)
            {
                Log.Error("[OnlineRoomUICtrl] 房间成员行 Prefab 契约损坏：每个 MemberList 项都必须包含 OnlineRoomMemberBoxUI。");
                return;
            }

            var member = latest.Members[index];
            memberBox.DisplayNameText.text = member.DisplayName;
            memberBox.PlayerIdText.text = Texts.OnlineRoomMemberPlayer(member.PlayerId);
            memberBox.OwnerText.text = member.IsOwner ? Texts.OnlineRoomOwner : string.Empty;
            memberBox.ConnectionText.text = member.ConnectionState == OnlineRoomMemberConnectionState.DisconnectedGrace
                ? Texts.OnlineRoomMemberDisconnected
                : Texts.OnlineRoomMemberOnline;
            memberBox.CharacterImage.color = member.ConnectionState == OnlineRoomMemberConnectionState.DisconnectedGrace
                ? new Color(0.5f, 0.55f, 0.6f, 0.75f)
                : Color.white;
        }

        private void RefreshDynamicLocalizedText(LanguageChangedEvent _)
        {
            if (UI == null)
            {
                return;
            }

            UI.ChatStateText.text = OnlineRoomChatText.State(latestChat);
            RefreshChatPresentation();
            UI.MemberList.RefreshCells();
            UI.PublicRoomListStateText.text = OnlinePublicRoomListText.State(latestPublicRooms);
            UI.PublicRoomList.RefreshCells();
            ApplyModeVisibility();
        }

        private void SetButtons()
        {
            if (UI == null)
            {
                return;
            }

            UI.LeaveButton.interactable = latest.OperationState == OnlineRoomOperationState.Idle;
            RefreshInteractionState();
            // 大厅保留入房与聊天，联机开局暂未开放。
            UI.WorldButton.interactable = false;
            UI.CloseButton.interactable = true;
        }

        private void RefreshInteractionState()
        {
            if (UI == null)
            {
                return;
            }

            bool roomIdle = latest.OperationState == OnlineRoomOperationState.Idle;
            bool disconnectedList = latestPublicRooms.LastResultCode == OnlineRoomResultCode.Disconnected;
            UI.CreateButton.interactable = roomIdle;
            UI.RoomCodeInput.interactable = roomIdle;
            UI.JoinButton.interactable = roomIdle && (privateLobby || !disconnectedList);

            bool refreshing = latestPublicRooms.State == OnlinePublicRoomListState.Refreshing;
            UI.RefreshRoomListButton.interactable = privateLobby ? roomIdle : disconnectedList || !refreshing;
            bool canLoadMore = !privateLobby && !disconnectedList && latestPublicRooms.HasMore &&
                               latestPublicRooms.NextCursorRoomId != 0;
            UI.LoadMoreButton.gameObject.SetActive(canLoadMore);
            UI.LoadMoreButton.interactable = canLoadMore && latestPublicRooms.State == OnlinePublicRoomListState.Idle;
            UI.PublicRoomList.RefreshCells();
        }

        private bool CanJoinPublicRoom(OnlinePublicRoomItem room)
        {
            return latest.OperationState == OnlineRoomOperationState.Idle &&
                   latestPublicRooms.LastResultCode != OnlineRoomResultCode.Disconnected &&
                   room.MemberCount < room.Capacity;
        }

        // 保持现有异步方法的声明顺序，调整后需重新核对旧宿主状态机引用。
        /// <summary>区分当前房间列表请求与已被新请求替换的结果。</summary>
        private int publicRoomListRequestGeneration;

        /// <summary>界面隐藏、进入房间、切换大厅或开始新请求后，忽略旧请求提示。</summary>
        private bool IsCurrentPublicRoomRequest(int generation) => generation == publicRoomListRequestGeneration &&
            isVisible && UI != null && !privateLobby && !latest.HasRoom;

        /// <summary>自动读取由列表状态反馈，按钮请求失败时同时提示当前界面。</summary>
        private void FinishPublicRoomRequest(int generation, OnlineRoomResultCode code, bool showFailureTip, bool refresh)
        {
            if (showFailureTip && IsCurrentPublicRoomRequest(generation) && code != OnlineRoomResultCode.Success &&
                code != OnlineRoomResultCode.OperationInProgress && code != OnlineRoomResultCode.None)
                Notify.ShowFloatTips(refresh ? Texts.OnlineRoomListRefreshFailed : Texts.OnlineRoomListLoadMoreFailed);
        }
    }

    /// <summary>公开房间列表文案，负责把列表状态转换为界面提示。</summary>
    public static class OnlinePublicRoomListText
    {
        public static string State(OnlinePublicRoomListSnapshot snapshot)
        {
            if (snapshot.State == OnlinePublicRoomListState.Refreshing ||
                snapshot.State == OnlinePublicRoomListState.LoadingMore)
            {
                return Texts.OnlineRoomListLoading;
            }

            if (snapshot.LastResultCode == OnlineRoomResultCode.Disconnected)
            {
                return snapshot.LastOperation == OnlinePublicRoomListOperation.Refresh
                    ? Texts.OnlineRoomListRefreshFailed
                    : Texts.OnlineRoomListDisconnected;
            }

            if (snapshot.LastResultCode != OnlineRoomResultCode.None &&
                snapshot.LastResultCode != OnlineRoomResultCode.Success)
            {
                if (snapshot.LastOperation == OnlinePublicRoomListOperation.LoadMore)
                {
                    return Texts.OnlineRoomListLoadMoreFailed;
                }

                return snapshot.Items.Count == 0
                    ? Texts.OnlineRoomListFirstLoadFailed
                    : Texts.OnlineRoomListRefreshFailed;
            }

            return snapshot.Items.Count == 0
                ? Texts.OnlineRoomListEmpty
                : Texts.OnlineRoomListReady(snapshot.Items.Count);
        }
    }

    /// <summary>房间聊天文案，负责把聊天状态转换为界面提示。</summary>
    public static class OnlineRoomChatText
    {
        public static string State(OnlineRoomChatSnapshot snapshot)
        {
            if (snapshot.SendState == OnlineRoomChatSendState.Sending)
            {
                return Texts.OnlineRoomChatSending;
            }
            if (snapshot.HistoryState == OnlineRoomChatHistoryState.Loading)
            {
                return Texts.OnlineRoomChatLoading;
            }
            if (snapshot.Messages.Count == 0 && snapshot.HistoryState == OnlineRoomChatHistoryState.Ready)
            {
                return Texts.OnlineRoomChatEmpty;
            }
            return Result(snapshot.LastResultCode);
        }

        public static string Result(OnlineRoomChatResultCode code)
        {
            switch (code)
            {
                case OnlineRoomChatResultCode.Success: return string.Empty;
                case OnlineRoomChatResultCode.ClientInputInvalid: return Texts.OnlineRoomChatErrorText;
                case OnlineRoomChatResultCode.NotLoggedIn: return Texts.OnlineErrorNotLoggedIn;
                case OnlineRoomChatResultCode.NotInRoom: return Texts.OnlineRoomErrorNotInRoom;
                case OnlineRoomChatResultCode.MembershipPending: return Texts.OnlineRoomChatMembershipPending;
                case OnlineRoomChatResultCode.RateLimited: return Texts.OnlineRoomChatErrorRateLimited;
                case OnlineRoomChatResultCode.OperationConflict: return Texts.OnlineRoomChatErrorOperation;
                case OnlineRoomChatResultCode.ServiceUnavailable: return Texts.OnlineErrorServiceUnavailable;
                case OnlineRoomChatResultCode.Disconnected: return Texts.OnlineErrorDisconnected;
                case OnlineRoomChatResultCode.Timeout: return Texts.OnlineErrorRequestTimeout;
                case OnlineRoomChatResultCode.OperationInProgress: return Texts.OnlineErrorBusy;
                case OnlineRoomChatResultCode.None: return string.Empty;
                default: return Texts.OnlineErrorUnknown;
            }
        }
    }

    /// <summary>联机房间文案，负责把房间状态转换为界面提示。</summary>
    public static class OnlineRoomText
    {
        public static string Result(OnlineRoomResultCode code)
        {
            switch (code)
            {
                case OnlineRoomResultCode.Success: return Texts.OnlineSuccess;
                case OnlineRoomResultCode.ClientInputInvalid:
                case OnlineRoomResultCode.RoomCodeInvalid: return Texts.OnlineRoomErrorCode;
                case OnlineRoomResultCode.RoomNotFound: return Texts.OnlineRoomErrorNotFound;
                case OnlineRoomResultCode.RoomFull: return Texts.OnlineRoomErrorFull;
                case OnlineRoomResultCode.AlreadyInRoom: return Texts.OnlineRoomErrorAlreadyInRoom;
                case OnlineRoomResultCode.NotInRoom: return Texts.OnlineRoomErrorNotInRoom;
                case OnlineRoomResultCode.OperationInvalid: return Texts.OnlineRoomErrorOperation;
                case OnlineRoomResultCode.RateLimited: return Texts.OnlineRoomErrorRateLimited;
                case OnlineRoomResultCode.RoomClosing: return Texts.OnlineRoomErrorClosing;
                case OnlineRoomResultCode.MembershipPending: return Texts.OnlineRoomChatMembershipPending;
                case OnlineRoomResultCode.ServiceUnavailable: return Texts.OnlineErrorServiceUnavailable;
                case OnlineRoomResultCode.NotLoggedIn: return Texts.OnlineErrorNotLoggedIn;
                case OnlineRoomResultCode.Disconnected: return Texts.OnlineErrorDisconnected;
                case OnlineRoomResultCode.Timeout: return Texts.OnlineErrorRequestTimeout;
                case OnlineRoomResultCode.OperationInProgress: return Texts.OnlineErrorBusy;
                case OnlineRoomResultCode.PurposeMismatch: return Texts.OnlineRoomErrorPurpose;
                case OnlineRoomResultCode.VersionMismatch: return Texts.OnlineRoomErrorVersion;
                case OnlineRoomResultCode.None: return string.Empty;
                default: return Texts.OnlineErrorUnknown;
            }
        }

        public static string Operation(OnlineRoomOperationState state)
        {
            switch (state)
            {
                case OnlineRoomOperationState.Creating: return Texts.OnlineRoomCreating;
                case OnlineRoomOperationState.Matching: return Texts.ArcadeOnlineMatching;
                case OnlineRoomOperationState.Joining: return Texts.OnlineRoomJoining;
                case OnlineRoomOperationState.Leaving: return Texts.OnlineRoomLeaving;
                case OnlineRoomOperationState.Restoring: return Texts.OnlineRoomRestoring;
                default: return string.Empty;
            }
        }
    }
}
