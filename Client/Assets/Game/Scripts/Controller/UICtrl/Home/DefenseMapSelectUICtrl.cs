using System;
using System.Collections.Generic;
using QFramework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game
{
    /// <summary>展示可选据点地图，并将已确认的地图 ID 交给开局入口。</summary>
    public sealed class DefenseMapSelectUICtrl : BaseUICtrl
    {
        private DefenseMapSelectUI UI => (DefenseMapSelectUI)BaseUI;
        private IReadOnlyList<DefenseMapOption> maps = Array.Empty<DefenseMapOption>();
        private Action<string> onChoose;
        private int selectedIndex;
        private int previewVersion;
        private ResourceLoadHandle previewHandle;

        protected override string Path() => "Home/DefenseMapSelect";
        public override UILayer Layer() => UILayer.Dialog;

        protected override BackgroundConfig GetBackgroundConfig() => new BackgroundConfig
        {
            ColorType = BackgroundColorType.Custom,
            CustomColor = new Color(0.04f, 0.08f, 0.06f),
            Alpha = 0.76f,
            ClickEffect = BackgroundClickEffect.None
        };

        /// <summary>在显示前绑定当前打开请求及可选地图列表。</summary>
        internal void Open(IReadOnlyList<DefenseMapOption> options, Action<string> choose)
        {
            if (options == null || options.Count == 0 || choose == null)
                return;

            maps = options;
            onChoose = choose;
            selectedIndex = 0;
            if (IsShow())
                RefreshPage();
            Show();
        }

        protected override void OnInit()
        {
            UI.BtnBack.onClick.AddListener(PlayButtonClick);
            UI.BtnStart.onClick.AddListener(PlayButtonClick);
            UI.BtnBack.onClick.AddListener(Hide);
            UI.BtnStart.onClick.AddListener(ConfirmSelection);
            UI.Entries.AddItemRefreshListener(RenderEntry);
            this.RegisterEvent<LanguageChangedEvent>(_ =>
            {
                if (IsShow())
                    RefreshText();
            }).UnRegisterWhenGameObjectDestroyed(BaseUI);
        }

        protected override void OnShow() => RefreshPage();

        /// <summary>选图按钮使用与主菜单一致的点击音效。</summary>
        private void PlayButtonClick() => this.GetSystem<AudioSystem>().PlayUiSound(SoundNames.FoundationClick);

        private void RefreshPage()
        {
            RefreshText();
            LayoutRebuilder.ForceRebuildLayoutImmediate(UI.Scroll.content);
            UI.Scroll.StopMovement();
            UI.Scroll.verticalNormalizedPosition = 1f;
            RefreshPreview();
        }

        protected override void OnHide()
        {
            var eventSystem = EventSystem.current;
            var selected = eventSystem?.currentSelectedGameObject;
            if (selected != null && selected.transform.IsChildOf(UI.transform))
                eventSystem.SetSelectedGameObject(null);

            ReleasePreview();
            UI.Entries.ClearCells();
            maps = Array.Empty<DefenseMapOption>();
            onChoose = null;
        }

        protected override void OnUnload()
        {
            ReleasePreview();
            maps = Array.Empty<DefenseMapOption>();
            onChoose = null;
        }

        /// <summary>刷新标题、地图条目及选中地图的文字，语言切换时保留选择。</summary>
        private void RefreshText()
        {
            UI.ModeText.text = Loc.T("ui.game_mode.defense");
            UI.TitleText.text = Loc.T("ui.defense.map.selection_title");
            UI.AvailableTitle.text = Loc.T("ui.defense.map.available_maps");
            UI.CurrentTitle.text = Loc.T("ui.defense.map.current_selection");
            UI.StartLabel.text = Loc.T("ui.defense.map.start");
            UI.BackLabel.text = Loc.T("ui.common.back");
            UI.Entries.totalCount = maps.Count;
            UI.Entries.RefreshCells();
            UI.BtnStart.interactable = maps.Count > 0;
            UI.NameText.text = maps.Count > 0 ? Loc.T(maps[selectedIndex].NameKey) : string.Empty;
            string description = maps.Count > 0 ? maps[selectedIndex].DescriptionKey : null;
            UI.DescriptionText.text = string.IsNullOrWhiteSpace(description) ? string.Empty : Loc.T(description);
        }

        /// <summary>复用条目时覆盖名称、状态和本次点击绑定。</summary>
        private void RenderEntry(Transform item, int index)
        {
            var row = item.GetComponent<DefenseMapEntryBoxUI>();
            row.NameText.text = Loc.T(maps[index].NameKey);
            row.SelectionMark.SetActive(index == selectedIndex);
            row.BtnSelect.onClick.RemoveAllListeners();
            row.BtnSelect.onClick.AddListener(PlayButtonClick);
            row.BtnSelect.onClick.AddListener(() => SelectMap(index));
        }

        private void SelectMap(int index)
        {
            if (index == selectedIndex || index < 0 || index >= maps.Count)
                return;

            selectedIndex = index;
            RefreshText();
            RefreshPreview();
        }

        private void ConfirmSelection()
        {
            if (onChoose == null || maps.Count == 0)
                return;

            string mapId = maps[selectedIndex].MapId;
            Action<string> choose = onChoose;
            Hide();
            choose(mapId);
        }

        /// <summary>选图页只持有当前地图预览，回调不得覆盖后来选中的地图。</summary>
        private void RefreshPreview()
        {
            ReleasePreview();
            if (maps.Count == 0 || string.IsNullOrWhiteSpace(maps[selectedIndex].PreviewAddress))
                return;

            int request = previewVersion;
            previewHandle = ResourceLoader.LoadAssetAsync<Sprite>(maps[selectedIndex].PreviewAddress, sprite =>
            {
                if (request != previewVersion || BaseUI == null || sprite == null)
                    return;

                UI.PreviewImage.sprite = sprite;
                UI.PreviewImage.enabled = true;
            });
        }

        private void ReleasePreview()
        {
            previewVersion++;
            if (BaseUI != null)
            {
                UI.PreviewImage.sprite = null;
                UI.PreviewImage.enabled = false;
            }
            if (previewHandle.IsValid)
                ResourceLoader.Release(previewHandle);
            previewHandle = default;
        }
    }
}
