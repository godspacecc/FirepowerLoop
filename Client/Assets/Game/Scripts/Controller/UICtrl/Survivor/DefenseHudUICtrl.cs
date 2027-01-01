using System;
using System.Collections;
using System.Collections.Generic;
using QFramework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game
{
    /// <summary>管理据点防守 HUD 的选址、设施操作和补给入口。</summary>
    public sealed class DefenseHudUICtrl : BaseUICtrl
    {
        private const string Barricade = "barricade";
        private const string Turret = "turret";
        private const string BaseTarget = "base";
        /// <summary>创造面板选中的模型共用 HUD 地面选址输入。</summary>
        private const string CreateTarget = "mapbuild.item";

        private DefenseHudUI UI => (DefenseHudUI)BaseUI;
        private DefenseRunModel Run => this.GetModel<DefenseRunModel>();
        private DefenseFacilitySystem Facilities => this.GetSystem<DefenseFacilitySystem>();
        private DefenseGroundWeaponSystem GroundWeapons => this.GetSystem<DefenseGroundWeaponSystem>();
        private string swapTarget;
        private int lastSwapFrame = -1;
        private DefenseRunSystem RunSystem => this.GetSystem<DefenseRunSystem>();
        private SurvivorSceneFlowSystem SceneFlow => this.GetSystem<SurvivorSceneFlowSystem>();
        private MapBuildSystem MapBuild => this.GetSystem<MapBuildSystem>();
        private DefenseConfigCatalogDefinition config;
        /// <summary>当前建造列表的目标状态、展开高度和过渡协程。</summary>
        private bool buildMenuOpen;
        private MapCreateSelection createSelection;
        private float buildMenuHeight;
        /// <summary>从 HUD 预制体取建造项的行间距，过滤条目时沿用原排布。</summary>
        private float buildMenuRowStep;
        private Coroutine buildMenuTransition;
        /// <summary>由玩家选中的建筑种类，存在时点击地面提交施工。</summary>
        private string placement;
        /// <summary>等待确认的拆除目标，确保不会误拆后来靠近的设施。</summary>
        private string pendingDemolition;
        /// <summary>只有在地面按下且在地面抬起的同一次输入才提交建造。</summary>
        private bool pressedOnGround;
        private bool touchPlacement;
        private Vector2 pointerDownPosition;
        /// <summary>仅从可瞄准的战场地面按下左键，才允许持续攻击。</summary>
        private bool attackStartedOnGround;
        private readonly List<RaycastResult> pointerHits = new List<RaycastResult>();
        private PointerEventData pointerEvent;

        /// <summary>保存任务栏动画的开始时刻和当前可见条目。</summary>
        private readonly Dictionary<string, float> missionShownAt = new();
        private readonly Dictionary<string, float> missionCompletedAt = new();
        private readonly List<RunMissionSnapshot> visibleMissions = new();
        private Coroutine missionMotion;
        private const float MissionSlideSeconds = 0.28f;
        private const float MissionCompletionSeconds = 1.75f;

        protected override string Path() => "Survivor/DefenseHud";
        public override UILayer Layer() => UILayer.HUD;
        public override bool BlocksGame => false;

        protected override void OnInit()
        {
            UI.BtnBuildMenu.onClick.AddListener(PlayButtonClick);
            UI.BtnFixedBuildingMenu?.onClick.AddListener(PlayButtonClick);
            UI.BtnBarricade.onClick.AddListener(PlayButtonClick);
            UI.BtnTurret.onClick.AddListener(PlayButtonClick);
            UI.BtnRebuildBase.onClick.AddListener(PlayButtonClick);
            UI.BtnEvacuate.onClick.AddListener(PlayButtonClick);
            UI.BtnRefillAmmo.onClick.AddListener(PlayButtonClick);
            UI.BtnResearch.onClick.AddListener(PlayButtonClick);
            UI.BtnUpgrade.onClick.AddListener(PlayButtonClick);
            UI.BtnDemolish.onClick.AddListener(PlayButtonClick);
            UI.BtnCancelDemolition.onClick.AddListener(PlayButtonClick);
            UI.BtnConfirmDemolition.onClick.AddListener(PlayButtonClick);
            UI.BtnCraft.onClick.AddListener(PlayButtonClick);
            UI.BtnUse.onClick.AddListener(PlayButtonClick);
            UI.BtnBuildWorkshop.onClick.AddListener(PlayButtonClick);
            UI.BtnOpenWorkshop.onClick.AddListener(PlayButtonClick);

            buildMenuHeight = ((RectTransform)UI.BuildViewport.transform).rect.height;
            buildMenuRowStep = ((RectTransform)UI.BtnBarricade.transform).anchoredPosition.y -
                ((RectTransform)UI.BtnTurret.transform).anchoredPosition.y;
            UI.BtnBuildMenu.onClick.AddListener(ToggleBuildMenu);
            UI.BtnFixedBuildingMenu?.onClick.AddListener(OpenCreatePanel);
            UI.BtnBarricade.onClick.AddListener(() => SelectPlacement(Barricade));
            UI.BtnTurret.onClick.AddListener(() => SelectPlacement(Turret));
            UI.BtnRebuildBase.onClick.AddListener(() => SelectPlacement(BaseTarget));
            UI.BtnEvacuate.onClick.AddListener(() => Act(Evacuate));
            UI.BtnSwapWeapon.onClick.AddListener(PickUpNearbyWeapon);
            UI.BtnWeaponSlot1.onClick.AddListener(() => SelectWeaponSlot(0));
            UI.BtnWeaponSlot2.onClick.AddListener(() => SelectWeaponSlot(1));
            UI.BtnFistSlot.onClick.AddListener(() => SelectFists(GroundWeapons.TrySelectFists));
            UI.BtnRefillAmmo.onClick.AddListener(() => Act(this.GetSystem<SurvivorSystem>().TryRequestBaseAmmoRefill));
            UI.BtnResearch.onClick.AddListener(() => Act(ResearchNearbyFacility));
            UI.BtnUpgrade.onClick.AddListener(() => Act(() => Facilities.TryUpgrade(FindFacility()?.InstanceId)));
            UI.BtnRepair.onClick.AddListener(() => Act(RepairNearbyBuilding));
            UI.BtnDemolish.onClick.AddListener(RequestDemolition);
            UI.BtnCancelDemolition.onClick.AddListener(CancelAction);
            UI.BtnConfirmDemolition.onClick.AddListener(ConfirmDemolition);
            UI.BtnCraft.onClick.AddListener(() => SelectPlacement(DefenseFacilitySystem.MedicalStationId));
            UI.BtnUse.onClick.AddListener(() => Act(() => Facilities.TryTreatPlayer(
                FindFacility(DefenseFacilitySystem.MedicalStationId)?.InstanceId)));
            UI.BtnBuildWorkshop.onClick.AddListener(() => SelectPlacement(DefenseWorkshopSystem.FacilityId));
            UI.BtnOpenWorkshop.onClick.AddListener(OpenWorkshop);
            UI.BtnBackpack.onClick.AddListener(OpenBackpack);
            UI.MissionList?.AddItemRefreshListener(BindMissionBar);
            this.RegisterEvent<RunMissionsChangedEvent>(_ => RefreshMissionBars()).UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<SurvivorChangedEvent>(_ =>
            {
                if (!IsShow()) return;
                if (attackStartedOnGround && this.GetModel<SurvivorModel>().Paused) attackStartedOnGround = false;
                UpdatePlacement();
                ReadWeaponHotkeys();
                Refresh();
            }).UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<LanguageChangedEvent>(_ =>
            {
                RefreshIfVisible();
                RefreshMissionBars();
            }).UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<AppStateChangedEvent>(_ =>
            {
                if (IsShow() && !CanAct)
                {
                    attackStartedOnGround = false;
                    ClearPlacement();
                }
                RefreshIfVisible();
            }).UnRegisterWhenGameObjectDestroyed(BaseUI);
        }

        /// <summary>普通 HUD 按钮的点击反馈，武器拾取和切换由各自的玩法音效反馈。</summary>
        private void PlayButtonClick() => this.GetSystem<AudioSystem>().PlayUiSound(SoundNames.FoundationClick);

        protected override void OnShow()
        {
            var provider = this.GetUtility<IRuntimeConfigProvider>();
            if (!provider.TryGetDefenseMap(Run.MapId, out _, out config, out _))
                provider.TryGetDefense(out config, out _);
            SetBuildMenuOpen(false, animate: false);
            UIHelper.BlockingUIChanged += OnBlockingUIChanged;
            Refresh();
            RefreshMissionBars();
        }

        protected override void OnHide()
        {
            UIHelper.BlockingUIChanged -= OnBlockingUIChanged;
            SetBuildMenuOpen(false, animate: false);
            UIHelper.HideUI<MapCreateUICtrl>();
            UIHelper.HideUI<DefenseBackpackUICtrl>();
            ClearPlacement();
            config = null;
            pendingDemolition = null;
            attackStartedOnGround = false;
            pointerEvent = null;
            ClearMissionBars();
        }

        /// <summary>将任务状态投影到任务栏，根据完成提示时限过滤条目。</summary>
        private void RefreshMissionBars()
        {
            if (!IsShow() || UI.MissionList == null) return;
            if (RunSystem.Phase != DefenseRunPhase.Playing)
            {
                ClearMissionBars();
                return;
            }
            var missions = this.GetSystem<RunMissionSystem>();
            if (missions == null) return;
            float now = Time.unscaledTime;
            visibleMissions.Clear();
            bool animating = false;
            foreach (var mission in missions.Missions)
            {
                if (!mission.Published) continue;
                string id = mission.Definition.Id;
                if (!missionShownAt.ContainsKey(id)) missionShownAt.Add(id, now);
                if (mission.Completed)
                {
                    if (!missionCompletedAt.TryGetValue(id, out float completedAt))
                        missionCompletedAt.Add(id, completedAt = now);
                    if (now >= completedAt + MissionCompletionSeconds + MissionSlideSeconds) continue;
                }
                visibleMissions.Add(mission);
                animating |= mission.Completed || now < missionShownAt[id] + MissionSlideSeconds;
            }
            UI.MissionList.totalCount = visibleMissions.Count;
            UI.MissionList.RefreshCells();
            if (animating && missionMotion == null) missionMotion = UI.StartCoroutine(AnimateMissionBars());
        }

        private void BindMissionBar(Transform cell, int index)
        {
            var box = cell.GetComponent<RunMissionBarBoxUI>();
            var mission = visibleMissions[index];
            string id = mission.Definition.Id;
            box.TitleText.text = Loc.T(mission.Definition.TitleKey);
            box.StatusText.text = Loc.T(mission.Completed ? "ui.run_mission.completed" : "ui.run_mission.new");
            box.Accent.color = mission.Completed ? new Color32(170, 207, 150, 255) : new Color32(212, 191, 131, 255);
            box.OpenButton.onClick.RemoveAllListeners();
            box.OpenButton.onClick.AddListener(() =>
            {
                if (CanAct && RunSystem.Phase == DefenseRunPhase.Playing)
                {
                    PlayButtonClick();
                    UIHelper.GetOrCreateUI<RunMissionPanelUICtrl>().Open(id);
                }
            });
            UpdateMissionBarMotion(box, mission);
        }

        private void UpdateMissionBarMotion(RunMissionBarBoxUI box, RunMissionSnapshot mission)
        {
            string id = mission.Definition.Id;
            float now = Time.unscaledTime;
            float amount = Mathf.Clamp01((now - missionShownAt[id]) / MissionSlideSeconds);
            if (mission.Completed)
                amount = Mathf.Min(amount, 1f - Mathf.Clamp01((now - missionCompletedAt[id] - MissionCompletionSeconds) / MissionSlideSeconds));
            box.Motion.alpha = amount;
            box.Motion.blocksRaycasts = amount > 0.1f;
            ((RectTransform)box.Motion.transform).anchoredPosition = new Vector2(-28f * (1f - amount), 0f);
        }

        private IEnumerator AnimateMissionBars()
        {
            while (true)
            {
                yield return null;
                var list = UI.MissionList;
                float now = Time.unscaledTime;
                bool keepAnimating = false;
                bool expired = false;
                for (int index = 0; index < visibleMissions.Count; index++)
                {
                    var mission = visibleMissions[index];
                    string id = mission.Definition.Id;
                    UpdateMissionBarMotion(list.transform.GetChild(index).GetComponent<RunMissionBarBoxUI>(), mission);
                    if (mission.Completed)
                        expired |= now >= missionCompletedAt[id] + MissionCompletionSeconds + MissionSlideSeconds;
                    keepAnimating |= mission.Completed || now < missionShownAt[id] + MissionSlideSeconds;
                }
                if (expired) RefreshMissionBars();
                if (!keepAnimating) break;
            }
            missionMotion = null;
        }

        private void ClearMissionBars()
        {
            if (missionMotion != null) UI.StopCoroutine(missionMotion);
            missionMotion = null;
            visibleMissions.Clear();
            missionShownAt.Clear();
            missionCompletedAt.Clear();
            UI.MissionList?.ClearCells();
            UIHelper.HideUI<RunMissionPanelUICtrl>();
        }

        /// <summary>打开暂停等阻塞界面时退出选址并清除按下状态。</summary>
        private void OnBlockingUIChanged(bool blocking)
        {
            if (blocking)
            {
                attackStartedOnGround = false;
                ClearPlacement();
            }
            RefreshIfVisible();
        }

        /// <summary>在武器帧读取鼠标瞄准，界面和选址优先处理左键。</summary>
        internal Vector2? ReadPrimaryAim(out bool attackHeld)
        {
            attackHeld = false;
            var mouse = Mouse.current;
            if (!CanAct || placement != null || pendingDemolition != null || mouse == null || !Application.isFocused)
            {
                attackStartedOnGround = false;
                return null;
            }

            var screen = mouse.position.ReadValue();
            if (!new Rect(0f, 0f, Screen.width, Screen.height).Contains(screen) || IsOverUI(screen) ||
                !SceneFlow.TryProjectDefenseGround(screen, out var position))
            {
                attackStartedOnGround = false;
                return null;
            }

            attackStartedOnGround = mouse.leftButton.isPressed &&
                (attackStartedOnGround || mouse.leftButton.wasPressedThisFrame);
            attackHeld = attackStartedOnGround;
            return position;
        }

        /// <summary>仅在战斗可操作时接受请求。</summary>
        private bool CanAct => IsShow() && !UIHelper.HasUIOpen &&
            this.GetModel<AppStateModel>().CurrentState.Value == AppState.Playing &&
            Run.Phase == DefenseRunPhase.Playing;

        private void Act(Func<bool> action)
        {
            if (CanAct) action();
            RefreshIfVisible();
        }

        /// <summary>图鉴保存失败时保留本局，使玩家能够再次撤离。</summary>
        private bool Evacuate()
        {
            if (this.GetSystem<SurvivorSystem>().TryEvacuateDefense(out var error)) return true;
            if (!string.IsNullOrEmpty(error))
            {
                Log.Warning($"[DefenseHudUICtrl] {error}");
                Notify.ShowFloatTips(Loc.T("ui.defense.codex.save_failed"));
            }
            return false;
        }

        private void SelectPlacement(string facilityId)
        {
            if (!CanAct || !CanSelectPlacement(facilityId)) return;
            SetBuildMenuOpen(false, animate: true);
            if (facilityId != CreateTarget) createSelection = default;
            pendingDemolition = null;
            placement = facilityId;
            pressedOnGround = false;
            touchPlacement = false;
            RefreshIfVisible();
        }

        /// <summary>切换右侧建造列表，选址继续由原有入口处理。</summary>
        private void ToggleBuildMenu()
        {
            if (!CanAct || config == null) return;
            SetBuildMenuOpen(!buildMenuOpen, animate: true);
        }

        /// <summary>只有可操作的制作模式允许打开独立创造面板。</summary>
        private void OpenCreatePanel()
        {
            if (!CanAct || MapBuild?.Enabled != true) return;
            SetBuildMenuOpen(false, animate: true);
            ClearPlacement();
            UIHelper.ShowUI<MapCreateUICtrl>();
        }

        /// <summary>确认创造面板参数后，回到现有 HUD 的地面选址。</summary>
        internal void BeginCreatePlacement(MapCreateSelection selection)
        {
            if (!CanAct || MapBuild?.Enabled != true || !selection.IsValid) return;
            createSelection = selection;
            SelectPlacement(CreateTarget);
        }

        private void RefreshCreateButton()
        {
            if (UI.BtnFixedBuildingMenu == null) return;
            bool enabled = CanAct && MapBuild?.Enabled == true;
            UI.BtnFixedBuildingMenu.gameObject.SetActive(enabled);
            UI.FixedBuildingMenuText.text = Loc.T("ui.map_create.title");
        }

        /// <summary>展开时向下显示各行，收起时立即停止接收列表输入。</summary>
        private void SetBuildMenuOpen(bool open, bool animate)
        {
            buildMenuOpen = open;
            if (buildMenuTransition != null)
            {
                UI.StopCoroutine(buildMenuTransition);
                buildMenuTransition = null;
            }

            var viewport = UI.BuildViewport;
            var rect = (RectTransform)viewport.transform;
            viewport.interactable = viewport.blocksRaycasts = open;
            var events = EventSystem.current;
            var selected = events != null ? events.currentSelectedGameObject : null;
            if (!open && selected != null && selected.transform.IsChildOf(rect))
                events.SetSelectedGameObject(null);

            RefreshBuildMenuLabel();
            float target = open ? buildMenuHeight : 0f;
            if (!animate || Mathf.Approximately(rect.rect.height, target))
            {
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, target);
                viewport.gameObject.SetActive(open);
                return;
            }

            viewport.gameObject.SetActive(true);
            buildMenuTransition = UI.StartCoroutine(AnimateBuildMenu(rect, target));
        }

        /// <summary>从按钮下方裁切列表，保持行高和文字位置稳定。</summary>
        private IEnumerator AnimateBuildMenu(RectTransform rect, float target)
        {
            const float duration = .18f;
            float start = rect.rect.height;
            float remaining = duration * Mathf.Abs(target - start) / Mathf.Max(start, buildMenuHeight);
            for (float elapsed = 0f; elapsed < remaining; elapsed += Time.unscaledDeltaTime)
            {
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Lerp(start, target, elapsed / remaining));
                yield return null;
            }

            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, target);
            rect.gameObject.SetActive(buildMenuOpen);
            buildMenuTransition = null;
        }

        /// <summary>按当前语言和列表状态更新建造按钮。</summary>
        private void RefreshBuildMenuLabel()
            => UI.BuildMenuText.text = Loc.T("ui.defense.build") + (buildMenuOpen ? " ▴" : " ▾");

        private bool CanSelectPlacement(string facilityId)
        {
            if (facilityId == CreateTarget) return MapBuild?.Enabled == true && createSelection.IsValid;
            if (config == null) return false;
            if (facilityId == BaseTarget) return RunSystem.CanRebuildBase;
            return Facilities.TryGetBuildOption(facilityId, out var definition) &&
                TryReadCost(definition.BuildCost, out var supplyId, out var cost) &&
                this.GetSystem<DefenseSupplySystem>().Count(supplyId) >= cost;
        }

        /// <summary>在既有战斗刷新循环中读取鼠标或触屏，合法的地面点击直接提交。</summary>
        private void UpdatePlacement()
        {
            if (placement == null) return;
            if (!CanAct || !CanSelectPlacement(placement))
            {
                ClearPlacement();
                return;
            }

            var touch = Touchscreen.current?.primaryTouch;
            var mouse = Mouse.current;
            bool touchInput = touch != null && (touch.press.isPressed || touch.press.wasReleasedThisFrame);
            if (!touchInput && mouse == null)
            {
                SceneFlow.HideDefensePlacement();
                pressedOnGround = false;
                return;
            }

            var screen = touchInput ? touch.position.ReadValue() : mouse.position.ReadValue();
            var button = touchInput ? touch.press : mouse.leftButton;
            Vector2 position = default;
            bool overGround = !IsOverUI(screen) && SceneFlow.TryProjectDefenseGround(screen, out position);
            if (button.wasPressedThisFrame)
            {
                pressedOnGround = overGround;
                touchPlacement = touchInput;
                pointerDownPosition = screen;
            }
            if (pressedOnGround && (screen - pointerDownPosition).sqrMagnitude > 256f) pressedOnGround = false;
            bool submit = button.wasReleasedThisFrame && pressedOnGround && touchPlacement == touchInput;
            if (button.wasReleasedThisFrame || touchPlacement != touchInput) pressedOnGround = false;
            if (!overGround)
            {
                SceneFlow.HideDefensePlacement();
                return;
            }

            var halfExtents = placement switch
            {
                BaseTarget => DefenseFacilitySystem.BaseHalfExtents,
                CreateTarget => createSelection.Item.HalfExtents,
                _ => DefenseFacilitySystem.GetHalfExtents(placement)
            };
            bool allowed = placement == CreateTarget
                ? MapBuild.CanPlace(createSelection, position) : Facilities.CanPlaceAt(position, halfExtents);
            SceneFlow.ShowDefensePlacement(position, halfExtents, allowed);
            if (submit && allowed && TryPlaceAt(position)) ClearPlacement();
        }

        private bool IsOverUI(Vector2 screen)
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null) return false;
            pointerEvent ??= new PointerEventData(eventSystem);
            pointerEvent.position = screen;
            pointerHits.Clear();
            eventSystem.RaycastAll(pointerEvent, pointerHits);
            foreach (var hit in pointerHits)
                if (hit.module is GraphicRaycaster) return true;
            return false;
        }

        /// <summary>将坐标交给对应系统重新校验和提交。</summary>
        private bool TryPlaceAt(Vector2 position)
            => placement switch
            {
                BaseTarget => RunSystem.TryRebuildBaseAt(position),
                CreateTarget => MapBuild.TryPlace(createSelection, position),
                _ => Facilities.TryBuildAt(placement, position)
            };

        private void CancelAction()
        {
            pendingDemolition = null;
            ClearPlacement();
            RefreshIfVisible();
        }

        private void ClearPlacement()
        {
            if (placement == null) return;
            placement = null;
            createSelection = default;
            pressedOnGround = false;
            SceneFlow.HideDefensePlacement();
        }

        private void RequestDemolition()
        {
            if (!CanAct || config == null) return;
            var target = GetSelectedTarget();
            if (TryGetDemolitionRefund(target, out _)) pendingDemolition = target;
            RefreshIfVisible();
        }

        private void ConfirmDemolition()
        {
            var target = pendingDemolition;
            pendingDemolition = null;
            Act(() =>
            {
                if (string.IsNullOrEmpty(target) || target != GetSelectedTarget()) return false;
                bool removed = target == BaseTarget ? RunSystem.TryDemolishBase() : Facilities.TryDemolish(target);
                if (removed) SceneFlow.RefreshDefenseDemolition();
                return removed;
            });
        }

        private bool TryGetDemolitionRefund(string target, out int refund)
        {
            refund = 0;
            if (string.IsNullOrEmpty(target)) return false;
            return target == BaseTarget ? RunSystem.TryGetBaseDemolitionRefund(out refund)
                : Facilities.TryGetDemolitionRefund(target, out refund);
        }

        private string GetSelectedTarget() => FindFacility()?.InstanceId ?? (IsNearBase() ? BaseTarget : null);

        /// <summary>将当前附近建筑的修复请求交给对应的规则系统。</summary>
        private bool RepairNearbyBuilding()
        {
            var target = GetSelectedTarget();
            return placement == null && pendingDemolition == null &&
                (target == BaseTarget ? RunSystem.TryRepairBase() : Facilities.TryRepair(target));
        }

        private bool IsNearBase()
            => (Run.BaseHealth > 0 || Run.BaseBuildRemainingSeconds > 0f) &&
                (this.GetSystem<SurvivorPlayerSystem>().Position - Run.BasePosition).sqrMagnitude <=
                    DefenseFacilitySystem.InteractionDistanceSquared;

        /// <summary>选择最近的设施，主据点更近时由面板显示主据点操作。</summary>
        private DefenseFacilityState FindFacility(string completedFacilityId = null)
        {
            DefenseFacilityState result = null;
            var position = this.GetSystem<SurvivorPlayerSystem>().Position;
            float best = completedFacilityId == null && IsNearBase() ? (position - Run.BasePosition).sqrMagnitude
                : DefenseFacilitySystem.InteractionDistanceSquared;
            foreach (var facility in this.GetModel<DefenseFacilityModel>().Facilities.Values)
            {
                if (completedFacilityId != null && (facility.FacilityId != completedFacilityId ||
                    facility.Health <= 0 || facility.BuildRemainingSeconds > 0f)) continue;
                float distance = (facility.Position - position).sqrMagnitude;
                if (distance > best) continue;
                best = distance;
                result = facility;
            }
            return result;
        }

        /// <summary>靠近完工工坊时，从战斗 HUD 打开对应工坊实例。</summary>
        private void OpenWorkshop()
        {
            if (!CanAct || placement != null) return;
            var facility = FindFacility(DefenseWorkshopSystem.FacilityId);
            if (facility != null && this.GetSystem<DefenseWorkshopSystem>().CanUse(facility.InstanceId))
                UIHelper.GetOrCreateUI<DefenseWorkshopUICtrl>().Open(facility.InstanceId);
        }

        /// <summary>只在据点 HUD 可操作，且当前没有选址或确认操作时打开背包。</summary>
        private void OpenBackpack()
        {
            if (!CanAct || placement != null || pendingDemolition != null || !GroundWeapons.CanOpenBackpack)
                return;
            PlayButtonClick();
            UIHelper.ShowUI<DefenseBackpackUICtrl>();
        }

        private bool ResearchNearbyFacility()
        {
            var facility = FindFacility();
            var next = GetNextLevel(facility);
            var research = this.GetSystem<DefenseResearchSystem>();
            return !string.IsNullOrEmpty(next.ResearchId) && facility.UpgradeRemainingSeconds <= 0f &&
                !research.CanUpgrade(next) && research.GetNextResearch(facility.FacilityId).Id == next.ResearchId &&
                research.TryResearchNext(facility.FacilityId);
        }

        private void RefreshIfVisible()
        {
            if (IsShow()) Refresh();
        }

        /// <summary>向对局提交界面上显示的武器并同步地面表现。</summary>
        private void PickUpNearbyWeapon()
        {
            Act(() =>
            {
                if (lastSwapFrame == Time.frameCount || placement != null || pendingDemolition != null ||
                    !GroundWeapons.TryPickup(swapTarget)) return false;
                lastSwapFrame = Time.frameCount;
                SceneFlow.RefreshDefenseWorld();
                return true;
            });
        }

        /// <summary>数字键选择携带槽，X 收起或拔出武器，E 拾取当前提示的地面武器。</summary>
        private void ReadWeaponHotkeys()
        {
            var keyboard = Keyboard.current;
            if (!CanAct || placement != null || pendingDemolition != null || keyboard == null ||
                !Application.isFocused) return;
            if (keyboard.digit1Key.wasPressedThisFrame) SelectWeaponSlot(0);
            else if (keyboard.digit2Key.wasPressedThisFrame) SelectWeaponSlot(1);
            else if (keyboard.xKey.wasPressedThisFrame) SelectFists(GroundWeapons.TryToggleFists);
            else if (keyboard.eKey.wasPressedThisFrame && swapTarget != null) PickUpNearbyWeapon();
        }

        /// <summary>拳头点击和快捷键共用据点 HUD 的战斗输入门禁。</summary>
        private void SelectFists(System.Func<bool> action)
        {
            if (placement == null && pendingDemolition == null) Act(action);
        }

        private void SelectWeaponSlot(int slot)
        {
            if (placement == null && pendingDemolition == null)
                Act(() => GroundWeapons.TrySelectSlot(slot));
        }

        /// <summary>显示地面武器会进快捷槽还是背包，并在容量不足时禁用拾取。</summary>
        private void RefreshGroundWeapon()
        {
            swapTarget = null;
            bool showPrompt = false;
            if (CanAct && placement == null && pendingDemolition == null && GroundWeapons.TryGetNearby(out var pickup))
            {
                showPrompt = true;
                bool hasQuickSlot = GroundWeapons.HasEmptySlot;
                bool canPickUp = hasQuickSlot || GroundWeapons.HasBackpackRoom;
                if (canPickUp) swapTarget = pickup.Id;
                string weaponName = Loc.T(GroundWeapons.DisplayKey(pickup.WeaponId));
                string label = hasQuickSlot
                    ? Texts.DefensePickupWeapon(weaponName)
                    : canPickUp ? Loc.T("ui.defense.backpack.store", weaponName) : Loc.T("ui.defense.backpack.full");
                bool showKey = canPickUp && !this.GetSystem<MobileInputSystem>().IsMobileInputMode;
                UI.SwapWeaponText.text = showKey ? "E  " + label : label;
            }
            UI.BtnSwapWeapon.gameObject.SetActive(showPrompt);
            UI.BtnSwapWeapon.interactable = swapTarget != null;
        }

        private void Refresh()
        {
            RefreshCreateButton();
            RefreshGroundWeapon();
            RefreshWeaponSlots();
            UI.BtnBackpack.interactable = CanAct && placement == null && pendingDemolition == null &&
                GroundWeapons.CanOpenBackpack;
            var wave = this.GetModel<DefenseWaveModel>();
            var state = wave.Phase switch
            {
                DefenseWavePhase.Rest => Loc.T("ui.defense.rest", Mathf.CeilToInt(wave.PhaseRemainingSeconds)),
                DefenseWavePhase.Completed => Loc.T("ui.defense.waves_completed"),
                _ => Loc.T("ui.defense.assault")
            };
            UI.WaveText.text = Loc.T("ui.defense.wave", wave.WaveIndex, state);
            int materials = this.GetSystem<DefenseSupplySystem>().Count(DefenseSupplySystem.BuildingMaterialId);
            UI.SupplyText.text = Loc.T("ui.defense.materials", materials);

            bool available = CanAct && config != null;
            RefreshBuildOptions(available);
            RefreshEvacuation(available);
            RefreshRifleAmmo(available);
            RefreshFacility(FindFacility(), IsNearBase(), available, materials);

            var station = FindFacility(DefenseFacilitySystem.MedicalStationId);
            int treatmentCost = Facilities.TreatmentCost;
            bool showTreatment = station != null && placement == null && treatmentCost > 0;
            var workshop = FindFacility(DefenseWorkshopSystem.FacilityId);
            bool showWorkshop = placement == null && workshop != null;
            UI.BtnOpenWorkshop.gameObject.SetActive(showWorkshop);
            UI.BtnOpenWorkshop.interactable = available && showWorkshop &&
                this.GetSystem<DefenseWorkshopSystem>().CanUse(workshop.InstanceId);
            UI.BtnUse.gameObject.SetActive(showTreatment);
            UI.BtnUse.transform.parent.gameObject.SetActive(showTreatment || showWorkshop);
            if (!showTreatment) return;

            LabelCost(UI.UseText, "ui.defense.treat", treatmentCost);
            var player = this.GetSystem<SurvivorPlayerSystem>();
            UI.BtnUse.interactable = available && materials >= treatmentCost &&
                player.Health > 0 && player.Health < player.MaximumHealth;
        }

        /// <summary>根据本局携带的武器刷新两个固定槽位。</summary>
        private void RefreshWeaponSlots()
        {
            string rifle = this.GetSystem<SurvivorWeaponSystem>().PrimaryWeapon.Id;
            bool canSelect = CanAct && placement == null && pendingDemolition == null;
            int activeSlot = GroundWeapons.ActiveSlot;
            RenderWeaponSlotSelection(UI.BtnFistSlot, activeSlot == DefenseGroundWeaponSystem.FistSlot, canSelect);
            var first = GroundWeapons.InstanceInSlot(0);
            var second = GroundWeapons.InstanceInSlot(1);
            RenderWeaponSlot(UI.BtnWeaponSlot1, UI.WeaponSlot1Icon, SlotSprite(first?.Id), activeSlot == 0, canSelect && first?.IsBroken == false);
            RenderWeaponSlot(UI.BtnWeaponSlot2, UI.WeaponSlot2Icon, SlotSprite(second?.Id), activeSlot == 1, canSelect && second?.IsBroken == false);
            RenderWeaponDurability(first, UI.WeaponSlot1DurabilityText, UI.WeaponSlot1DurabilityFill);
            RenderWeaponDurability(second, UI.WeaponSlot2DurabilityText, UI.WeaponSlot2DurabilityFill);

            Sprite SlotSprite(string weaponId) => weaponId switch
            {
                null => null,
                "weapon.short-sword" => UI.ShortSwordSlotSprite,
                "weapon.greatsword" => UI.GreatswordSlotSprite,
                "weapon.bow" => UI.BowSlotSprite,
                "weapon.crossbow" => UI.CrossbowSlotSprite,
                _ when weaponId == rifle => UI.RifleSlotSprite,
                _ => null
            };
        }

        /// <summary>用同一套数字、损坏文字和进度渲染快捷槽与背包。</summary>
        internal static void RenderWeaponDurability(DefenseWeaponInstance weapon, TMP_Text label, Image fill)
        {
            if (label == null || fill == null) return;
            label.text = WeaponDurabilityText(weapon);
            label.color = weapon?.IsBroken == true ? new Color32(255, 157, 145, 255) : Color.white;
            float fraction = weapon == null ? 0f : (float)weapon.Durability / weapon.MaxDurability;
            fill.rectTransform.anchorMax = new Vector2(fraction, 1f);
            fill.transform.parent.gameObject.SetActive(weapon != null);
        }

        internal static string WeaponDurabilityText(DefenseWeaponInstance weapon) => weapon == null ? string.Empty :
            weapon.IsBroken ? Loc.T("ui.defense.weapon.broken") : $"{weapon.Durability} / {weapon.MaxDurability}";

        /// <summary>空槽隐藏整个圆格和快捷键，手持槽用金色描边。</summary>
        internal static void RenderWeaponSlot(Button button, Image icon, Sprite sprite, bool active, bool canSelect)
        {
            icon.sprite = sprite;
            RenderWeaponSlotSelection(button, active, canSelect);
            button.gameObject.SetActive(sprite != null);
        }

        /// <summary>三个槽共用同一套当前选中描边。</summary>
        private static void RenderWeaponSlotSelection(Button button, bool active, bool canSelect)
        {
            button.targetGraphic.color = active ? new Color32(229, 197, 126, 255) : new Color32(119, 131, 127, 255);
            button.interactable = canSelect && !active;
        }

        /// <summary>同步步枪弹量，靠近可用主据点时显示补给按钮。</summary>
        private void RefreshRifleAmmo(bool available)
        {
            var magazine = this.GetSystem<SurvivorMagazineSystem>();
            var ammo = magazine.Snapshot;
            var weapons = this.GetSystem<SurvivorWeaponSystem>();
            bool rifle = weapons.HasRifleEquipped;
            UI.RifleAmmoText.text = rifle ? Loc.T("ui.defense.rifle_ammo", ammo.Rounds, ammo.ReserveRounds)
                : weapons.IsDefenseUnarmed ? string.Empty : Loc.T(GroundWeapons.DisplayKey(weapons.EquippedPrimary.Id));
            bool empty = rifle && ammo.Rounds == 0 && ammo.ReserveRounds == 0;
            UI.RifleAmmoHintText.gameObject.SetActive(empty && Run.Phase == DefenseRunPhase.Playing);
            if (empty) UI.RifleAmmoHintText.text = Loc.T("ui.defense.rifle_ammo_empty");

            bool canReachBase = rifle && RunSystem.CanUseCompletedBase && placement == null && pendingDemolition == null;
            UI.BtnRefillAmmo.gameObject.SetActive(canReachBase);
            UI.BtnRefillAmmo.interactable = available && canReachBase && magazine.CanRefill;
            UI.RefillAmmoText.text = Loc.T("ui.defense.refill_ammo");
        }

        /// <summary>靠近可撤离的主据点时显示撤离按钮。</summary>
        private void RefreshEvacuation(bool available)
        {
            bool canEvacuate = RunSystem.CanEvacuate;
            UI.BtnEvacuate.gameObject.SetActive(canEvacuate);
            UI.BtnEvacuate.interactable = available && canEvacuate;
            UI.EvacuateText.text = Loc.T("ui.defense.evacuate");
        }

        /// <summary>建造入口随战斗阶段与库存更新，主据点拆除后在任何合法位置均可选址。</summary>
        private void RefreshBuildOptions(bool available)
        {
            UI.BtnBuildMenu.interactable = available;
            if (!available && buildMenuOpen) SetBuildMenuOpen(false, animate: false);
            RefreshBuildMenuLabel();
            RefreshBuildOption(UI.BtnBarricade, UI.BarricadeText, UI.BarricadeCostText, Barricade, available);
            RefreshBuildOption(UI.BtnTurret, UI.TurretText, UI.TurretCostText, Turret, available);
            RefreshBuildOption(UI.BtnCraft, UI.CraftText, UI.CraftCostText, DefenseFacilitySystem.MedicalStationId, available);
            RefreshBuildOption(UI.BtnBuildWorkshop, UI.WorkshopBuildText, UI.WorkshopBuildCostText,
                DefenseWorkshopSystem.FacilityId, available);
            bool showRebuild = Run.BaseHealth == 0 && Run.BaseBuildRemainingSeconds <= 0f && config != null;
            UI.BtnRebuildBase.gameObject.SetActive(showRebuild);
            UI.BtnRebuildBase.interactable = available && showRebuild && RunSystem.CanRebuildBase;
            if (showRebuild)
            {
                UI.RebuildBaseText.text = Loc.T("ui.defense.base_name");
                UI.RebuildBaseCostText.text = Loc.T("ui.defense.build_material_cost", config.Rule.BaseBuildCost);
            }
            RefreshBuildMenuRows();
        }

        /// <summary>连续排列开放项，并让裁切区域随可见行数变化。</summary>
        private void RefreshBuildMenuRows()
        {
            int row = 0;
            PositionBuildRow(UI.BtnBarricade, ref row);
            PositionBuildRow(UI.BtnTurret, ref row);
            PositionBuildRow(UI.BtnCraft, ref row);
            PositionBuildRow(UI.BtnBuildWorkshop, ref row);
            PositionBuildRow(UI.BtnRebuildBase, ref row);
            float height = row == 0 ? 0f : (row - 1) * buildMenuRowStep +
                ((RectTransform)UI.BtnBarricade.transform).rect.height;
            if (Mathf.Approximately(buildMenuHeight, height)) return;
            buildMenuHeight = height;
            if (buildMenuOpen) SetBuildMenuOpen(true, animate: false);
        }

        private void PositionBuildRow(Button button, ref int row)
        {
            if (!button.gameObject.activeSelf) return;
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -row * buildMenuRowStep);
            row++;
        }

        /// <summary>显示建筑名称及材料费用，库存不足时保留费用供玩家查看。</summary>
        private void RefreshBuildOption(Button button, TextMeshProUGUI label, TextMeshProUGUI costLabel,
            string facilityId, bool available)
        {
            bool allowed = Facilities.TryGetBuildOption(facilityId, out var definition);
            button.gameObject.SetActive(!string.IsNullOrEmpty(definition.Id));
            button.interactable = available && allowed && CanSelectPlacement(facilityId);
            label.text = Loc.T("ui.defense." + facilityId);
            int cost = Cost(definition.BuildCost);
            costLabel.text = cost > 0 ? Loc.T("ui.defense.build_material_cost", cost) : string.Empty;
        }

        /// <summary>渲染选址提示、当前建筑工作或原有拆除确认。</summary>
        private void RefreshFacility(DefenseFacilityState facility, bool nearBase, bool available, int materials)
        {
            UI.FacilityPanel.SetActive(placement != null || facility != null || nearBase);
            UI.BtnResearch.gameObject.SetActive(false);
            UI.BtnUpgrade.gameObject.SetActive(false);
            UI.BtnRepair.gameObject.SetActive(false);
            UI.BtnDemolish.gameObject.SetActive(false);
            UI.BtnConfirmDemolition.gameObject.SetActive(false);
            UI.BtnCancelDemolition.gameObject.SetActive(false);

            if (placement != null)
            {
                string placementLabel = placement == CreateTarget
                    ? Loc.T(createSelection.Item.Definition.DisplayKey) : FacilityLabel(placement);
                UI.PointText.text = Loc.T("ui.defense.placement_hint", placementLabel);
                UI.CancelDemolitionText.text = Texts.CommonCancel;
                UI.BtnCancelDemolition.gameObject.SetActive(true);
                return;
            }

            if (facility == null)
                UI.PointText.text = nearBase ? BaseStatus(Run) : string.Empty;
            else
                UI.PointText.text = FacilityLabel(facility.FacilityId, facility.BuildRemainingSeconds > 0f
                    ? Loc.T("ui.defense.building", Mathf.CeilToInt(facility.BuildRemainingSeconds))
                    : Loc.T("ui.defense.point_occupied", facility.Level, facility.Health, facility.MaxHealth));

            string target = facility?.InstanceId ?? (nearBase ? BaseTarget : null);
            string label = FacilityLabel(facility?.FacilityId ?? BaseTarget);
            if (RefreshDemolition(target, label, available)) return;
            bool repairing = RefreshRepair(target, facility, available, materials);
            if (repairing || facility == null || facility.Health <= 0) return;

            var research = this.GetSystem<DefenseResearchSystem>();
            var nextLevel = GetNextLevel(facility);
            float remaining = facility.UpgradeRemainingSeconds;
            bool canResearch = remaining <= 0f && !string.IsNullOrEmpty(nextLevel.ResearchId) && !research.CanUpgrade(nextLevel);
            var nextResearch = canResearch ? research.GetNextResearch(facility.FacilityId) : default;
            int researchCost = Cost(nextResearch.Cost);
            RefreshWorkButton(UI.BtnResearch, UI.ResearchText, canResearch && nextResearch.Id == nextLevel.ResearchId,
                nextResearch.DisplayKey, researchCost, available && materials >= researchCost &&
                this.GetModel<DefenseResearchModel>().PendingResearchId == null,
                "ui.defense.researching", research.RemainingSeconds(nextResearch.Id));

            bool upgradeUnlocked = nextLevel.UpgradeSeconds > 0 && research.CanUpgrade(nextLevel);
            int upgradeCost = Cost(nextLevel.UpgradeCost);
            RefreshWorkButton(UI.BtnUpgrade, UI.UpgradeText, remaining > 0f || upgradeUnlocked, "ui.defense.upgrade",
                upgradeCost, available && upgradeUnlocked && materials >= upgradeCost, "ui.defense.upgrading", remaining);
        }

        /// <summary>显示附近建筑的修复报价，开工后用同一入口呈现剩余时间。</summary>
        private bool RefreshRepair(string target, DefenseFacilityState facility, bool available, int materials)
        {
            if (target == null) return false;
            float remaining = target == BaseTarget ? Run.BaseRepairRemainingSeconds : facility.RepairRemainingSeconds;
            if (remaining > 0f)
            {
                UI.RepairText.text = Loc.T("ui.defense.repairing", Mathf.Ceil(remaining * 10f) / 10f);
                UI.BtnRepair.interactable = false;
                UI.BtnRepair.gameObject.SetActive(true);
                return true;
            }

            bool canRepair = target == BaseTarget
                ? RunSystem.TryGetBaseRepairQuote(out int cost, out float seconds)
                : Facilities.TryGetRepairQuote(target, out cost, out seconds);
            if (!canRepair) return false;
            UI.PointText.text = Loc.T("ui.defense.repair_estimate", UI.PointText.text, Mathf.Ceil(seconds * 10f) / 10f);
            UI.RepairText.text = Loc.T("ui.defense.repair_cost", cost);
            UI.BtnRepair.interactable = available && materials >= cost;
            UI.BtnRepair.gameObject.SetActive(true);
            return false;
        }

        private bool RefreshDemolition(string target, string label, bool available)
        {
            bool canDemolish = TryGetDemolitionRefund(target, out var refund);
            bool confirming = available && canDemolish && pendingDemolition == target;
            if (!confirming) pendingDemolition = null;
            UI.BtnDemolish.gameObject.SetActive(canDemolish && !confirming);
            UI.BtnDemolish.interactable = available;
            if (canDemolish) UI.DemolishText.text = Loc.T("ui.defense.demolish_refund", refund);
            UI.BtnConfirmDemolition.gameObject.SetActive(confirming);
            UI.BtnCancelDemolition.gameObject.SetActive(confirming);
            if (confirming)
            {
                UI.PointText.text = Loc.T("ui.defense.demolish_prompt", label, refund);
                UI.ConfirmDemolitionText.text = Loc.T("ui.defense.demolish_confirm");
                UI.CancelDemolitionText.text = Texts.CommonCancel;
            }
            return confirming;
        }

        private static string BaseStatus(DefenseRunModel run)
        {
            if (run.BaseBuildRemainingSeconds > 0f)
                return Loc.T("ui.defense.base_rebuilding", Mathf.CeilToInt(run.BaseBuildRemainingSeconds));
            return run.BaseHealth > 0 || run.Phase == DefenseRunPhase.Failed
                ? Loc.T("ui.defense.base", run.BaseHealth, run.BaseMaxHealth) : Loc.T("ui.defense.base_vacant");
        }

        private DefenseFacilityLevelDefinition GetNextLevel(DefenseFacilityState facility)
        {
            if (config != null && facility != null && facility.Health > 0)
                foreach (var item in config.FacilityLevels)
                    if (item.FacilityId == facility.FacilityId && item.Level == facility.Level + 1) return item;
            return default;
        }

        private static string FacilityLabel(string facilityId, string status = null)
        {
            var name = facilityId switch
            {
                Barricade => Loc.T("ui.defense.barricade"),
                Turret => Loc.T("ui.defense.turret"),
                DefenseFacilitySystem.MedicalStationId => Loc.T("ui.defense.medical_station"),
                DefenseWorkshopSystem.FacilityId => Loc.T("ui.defense.workshop"),
                BaseTarget => Loc.T("ui.defense.base_name"),
                _ => null
            };
            if (string.IsNullOrEmpty(status)) return name;
            return name == null ? status : $"{name} · {status}";
        }

        private static bool TryReadCost(string value, out string supplyId, out int count)
        {
            var parts = value?.Split(':');
            supplyId = parts?.Length == 2 ? parts[0] : null;
            count = 0;
            return !string.IsNullOrEmpty(supplyId) && int.TryParse(parts[1], out count) && count > 0;
        }

        private static int Cost(string value) => TryReadCost(value, out _, out var count) ? count : 0;

        private static void LabelCost(TextMeshProUGUI label, string key, int cost)
        {
            var name = Loc.T(key);
            label.text = cost > 0 ? Loc.T("ui.defense.cost", name, cost) : name;
        }

        private static void RefreshWorkButton(Button button, TextMeshProUGUI label, bool visible,
            string idleKey, int cost, bool canStart, string workKey, float remainingSeconds)
        {
            button.gameObject.SetActive(visible);
            if (!visible) return;
            bool working = remainingSeconds > 0f;
            button.interactable = canStart && !working;
            if (working) label.text = Loc.T(workKey, Mathf.CeilToInt(remainingSeconds));
            else LabelCost(label, idleKey, cost);
        }
    }
}
