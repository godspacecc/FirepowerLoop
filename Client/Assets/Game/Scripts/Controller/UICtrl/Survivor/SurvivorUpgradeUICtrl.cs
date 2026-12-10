using System;
using System.Collections.Generic;
using QFramework;
using UnityEngine;
using UnityEngine.EventSystems;
namespace Game
{
    /// <summary>显示权威三选一快照；选择和暂停规则由幸存者系统裁决。</summary>
    public sealed class SurvivorUpgradeUICtrl : BaseUICtrl
    {
        private SurvivorUpgradeUI UI => (SurvivorUpgradeUI)BaseUI;
        /// <summary>列表刷新前固定当前候选及版本，旧卡片不能提交新一轮选择。</summary>
        private int[] choices = System.Array.Empty<int>();
        private int revision;
        /// <summary>整局剩余预算的同一份展示快照，三个刷新按钮同步显示。</summary>
        private int remainingRefreshes;
        /// <summary>由配置逻辑地址缓存的图标，卡片列表复用时直接读取。</summary>
        private readonly Dictionary<string, Sprite> upgradeIcons = new Dictionary<string, Sprite>();
        /// <summary>界面持有的异步资源句柄，在界面卸载时归还。</summary>
        private readonly List<ResourceLoadHandle> upgradeIconHandles = new List<ResourceLoadHandle>();
        /// <summary>配置表顺序与强化候选编号一致，编号从1开始。</summary>
        private string[] upgradeIconAddresses = Array.Empty<string>();
        /// <summary>动态图标尚未加载时沿用预制体上的原有图标。</summary>
        private Sprite defaultUpgradeIcon;
        /// <summary>阻止界面卸载后到达的异步回调继续写入缓存或刷新界面。</summary>
        private bool unloaded;
        /// <summary>区分同一控制器重新创建界面前后的异步加载批次。</summary>
        private int iconLoadGeneration;
        protected override string Path() => "Survivor/SurvivorUpgrade";
        public override UILayer Layer() => UILayer.Dialog;
        protected override void OnInit()
        {
            // UIHelper 会复用控制器实例；界面重新创建时启动新的资源加载批次。
            unloaded = false;
            var loadGeneration = ++iconLoadGeneration;
            if (this.GetUtility<IRuntimeConfigProvider>().TryGetSurvivor(out var config, out var configError))
            {
                upgradeIconAddresses = new string[config.Upgrades.Count];
                for (var i = 0; i < config.Upgrades.Count; i++) upgradeIconAddresses[i] = config.Upgrades[i].IconAddress;
                LoadUpgradeIcons(loadGeneration);
            }
            else
            {
                Log.Error("[SurvivorUpgradeUICtrl] 幸存者强化图标配置读取失败：" + configError);
            }

            UI.Cards.AddItemRefreshListener((item, index) =>
            {
                var box = item.GetComponent<SurvivorUpgradeBoxUI>();
                if (defaultUpgradeIcon == null) defaultUpgradeIcon = box.UpgradeIcon.sprite;
                var system = this.GetSystem<SurvivorSystem>();
                SurvivorUpgradeBoxCtrl.Bind(box, choices[index], revision, system, Select,index,remainingRefreshes,system.CanRefreshUpgrade(revision,index),RefreshCard,GetUpgradeIcon(choices[index]),defaultUpgradeIcon);
            });
            this.RegisterEvent<SurvivorChangedEvent>(_ => { if (IsShow()) Refresh(); }).UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<LanguageChangedEvent>(_ => { if (IsShow()) Refresh(); }).UnRegisterWhenGameObjectDestroyed(BaseUI);
        }
        protected override void OnShow() => Refresh();
        /// <summary>按当前领域状态重画，结束或无候选时关闭遮罩。</summary>
        private void Refresh()
        {
            var model = this.GetModel<SurvivorModel>();
            var upgradeSnapshot = this.GetSystem<SurvivorUpgradeSystem>().Snapshot;
            choices = upgradeSnapshot.Choices;
            revision = upgradeSnapshot.ChoiceRevision;
            remainingRefreshes = upgradeSnapshot.RemainingRefreshes;
            if (!model.Snapshot.Active || model.Snapshot.Finished || choices.Length == 0) { Hide(); return; }
            UI.Cards.totalCount = choices.Length;
            UI.Cards.RefreshCells();
        }
        /// <summary>版本由系统核验；重复点击失败后重新呈现有效候选。</summary>
        private void Select(int choiceRevision, int id)
        {
            this.GetSystem<SurvivorSystem>().Choose(choiceRevision, id);
            if (IsShow()) Refresh();
        }
        /// <summary>提交单槽刷新，失效或无替代项时只重画当前权威快照。</summary>
        private void RefreshCard(int choiceRevision,int slot)
        {
            this.GetSystem<SurvivorSystem>().RefreshUpgrade(choiceRevision,slot);
            if(IsShow())Refresh();
        }
        /// <summary>每种不同图标地址只加载一次，完成后重画当前可见候选。</summary>
        private void LoadUpgradeIcons(int loadGeneration)
        {
            var requested = new HashSet<string>(StringComparer.Ordinal);
            foreach (var address in upgradeIconAddresses)
            {
                if (string.IsNullOrWhiteSpace(address) || !requested.Add(address)) continue;
                var handle = ResourceLoader.LoadAssetAsync<Sprite>(address, sprite =>
                {
                    if (unloaded || loadGeneration != iconLoadGeneration || sprite == null) return;
                    upgradeIcons[address] = sprite;
                    if (IsShow()) Refresh();
                });
                if (handle.IsValid) upgradeIconHandles.Add(handle);
            }
        }
        /// <summary>按强化编号读取配置图标，未就绪或编号无效时返回空值并使用原图标。</summary>
        private Sprite GetUpgradeIcon(int id)
        {
            var index = id - 1;
            if (index < 0 || index >= upgradeIconAddresses.Length) return null;
            var address = upgradeIconAddresses[index];
            return !string.IsNullOrEmpty(address) && upgradeIcons.TryGetValue(address, out var icon) ? icon : null;
        }
        protected override void OnHide()
        {
            UI.Cards.ClearCells();
            var selected = EventSystem.current?.currentSelectedGameObject;
            if (selected != null && selected.transform.IsChildOf(UI.transform)) EventSystem.current.SetSelectedGameObject(null);
        }
        /// <summary>界面实际销毁时释放持有的资源句柄；仅隐藏时保留缓存以供再次显示。</summary>
        protected override void OnUnload()
        {
            unloaded = true;
            iconLoadGeneration++;
            foreach (var handle in upgradeIconHandles)
                if (handle.IsValid) ResourceLoader.Release(handle);
            upgradeIconHandles.Clear();
            upgradeIcons.Clear();
            upgradeIconAddresses = Array.Empty<string>();
            defaultUpgradeIcon = null;
        }
    }
}
