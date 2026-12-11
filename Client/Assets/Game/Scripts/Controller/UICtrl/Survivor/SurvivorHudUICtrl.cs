using QFramework;
using UnityEngine;
namespace Game
{
    /// <summary>幸存者只读HUD，不阻断战斗输入。</summary>
    public sealed partial class SurvivorHudUICtrl : BaseUICtrl
    {
        private SurvivorHudUI UI => (SurvivorHudUI)BaseUI;
        /// <summary>可见期更新与事件订阅由同一开关成对释放。</summary>
        private bool joystickRegistered;
        /// <summary>实时时钟仅在可见期按秒采样、按分钟写文本，不受游戏时间缩放影响。</summary>
        private float nextClockSample;
        private long renderedClockMinute=long.MinValue;
        /// <summary>列表绑定只读取当前装备快照，空槽与已有武器共用同一Box。</summary>
        private string[] weaponKinds=System.Array.Empty<string>();
        public override bool BlocksGame => false;
        public override UILayer Layer() => UILayer.HUD;
        protected override string Path() => "Survivor/SurvivorHud";
        protected override void OnInit()
        {
            goldTextScale=UI.ScoreText.transform.localScale;
            this.RegisterEvent<SurvivorPlayerHurtEvent>(_=>{if(IsShow())UI.HurtEdges.Play();}).UnRegisterWhenGameObjectDestroyed(BaseUI);
            UI.GoldFlightList.AddItemRefreshListener(RefreshGoldFlight);
            UI.WeaponSlots.AddItemRefreshListener((item,index)=>{
                var box=item.GetComponent<SurvivorWeaponSlotBoxUI>();
                RenderWeaponSlot(box,this.GetModel<SurvivorModel>(),index<weaponKinds.Length?weaponKinds[index]:null);
            });
            this.RegisterEvent<MobileInputModeChangedEvent>(_=>{if(IsShow())RefreshJoystick();}).UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<MobileControlLayoutChangedEvent>(_=>{if(IsShow())RefreshJoystick();}).UnRegisterWhenGameObjectDestroyed(BaseUI);
            UI.BtnPause.onClick.AddListener(() => this.GetSystem<HotKeySystem>().TryExecuteAction(HotKeyActionIds.TogglePause));
            this.RegisterEvent<SurvivorChangedEvent>(_ => { if(IsShow()) Refresh(); }).UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<LanguageChangedEvent>(_ => { if(IsShow()){Refresh();RenderLocalClock(System.DateTime.Now,true);} }).UnRegisterWhenGameObjectDestroyed(BaseUI);
        }
        protected override void OnShow()
        {
            if(!joystickRegistered){UIHelper.BlockingUIChanged+=OnBlockingUiChanged;LifeCycle.RegisterUpdate(RefreshVisibleHud);joystickRegistered=true;}
            nextClockSample=Time.realtimeSinceStartup+1f;RenderLocalClock(System.DateTime.Now,true);
            Canvas.ForceUpdateCanvases();RefreshJoystick();Refresh();
        }
        protected override void OnHide()=>ReleaseJoystick();
        protected override void OnUnload()=>ReleaseJoystick();
        /// <summary>隐藏、卸载和遮挡都通过官方松手入口清零虚拟轴。</summary>
        private void ReleaseJoystick()
        {
            if(UI!=null)UI.HurtEdges.Clear();
            ClearGoldPickupFeedback();
            if(joystickRegistered){UIHelper.BlockingUIChanged-=OnBlockingUiChanged;LifeCycle.UnregisterUpdate(RefreshVisibleHud);joystickRegistered=false;}
            if(UI!=null){UI.MoveJoystick.OnPointerUp(null);UI.MoveJoystickRoot.SetActive(false);}
        }
        /// <summary>可见期回调与摇杆共同注册；暂停只冻结游戏计时，不冻结本地时钟。</summary>
        private void RefreshVisibleHud()
        {
            if(UI==null||!IsShow())return;
            RefreshJoystick();
            AdvanceGoldPickups(Time.unscaledDeltaTime);
            var combat=this.GetSystem<SurvivorSystem>().Snapshot;
            UI.HurtEdges.Tick(combat.Active&&!combat.Paused&&!combat.Finished&&!UIHelper.HasUIOpen?Time.unscaledDeltaTime:0);
            if(Time.realtimeSinceStartup<nextClockSample)return;
            nextClockSample=Time.realtimeSinceStartup+1f;
            RenderLocalClock(System.DateTime.Now,false);
        }
        /// <summary>缓存完整日期分钟，支持跨午夜、系统校时与语言切换；同分钟不改文字。</summary>
        internal bool RenderLocalClock(System.DateTime now,bool force)
        {
            long minute=now.Ticks/System.TimeSpan.TicksPerMinute;
            if(!force&&minute==renderedClockMinute)return false;
            renderedClockMinute=minute;
            UI.ClockText.text=Loc.T("ui.survivor.hud.clock",now.ToString("HH:mm",System.Globalization.CultureInfo.InvariantCulture));
            return true;
        }
        private void OnBlockingUiChanged(bool blocked)=>RefreshJoystick();
        /// <summary>使用闯关同一份移动布局设置；仅渲染移动摇杆。</summary>
        private void RefreshJoystick()
        {
            if(UI==null)return;
            // PC通过Esc暂停，触屏模式保留按钮；跟随输入模式切换即时刷新。
            bool mobile=this.GetSystem<MobileInputSystem>().IsMobileInputMode;
            UI.BtnPause.gameObject.SetActive(mobile);
            var state=this.GetSystem<SurvivorSystem>().Snapshot;
            bool visible=IsShow()&&state.Active&&!state.Finished&&!state.Paused&&!UIHelper.HasUIOpen&&mobile;
            if(!visible&&UI.MoveJoystickRoot.activeSelf)UI.MoveJoystick.OnPointerUp(null);
            UI.MoveJoystickRoot.SetActive(visible);
            if(UI.JoystickLayoutArea.rect.width<=0||UI.JoystickLayoutArea.rect.height<=0)return;
            var layout=this.GetModel<MobileControlLayoutModel>().ToData();
            var obstacles=new[]{MobileControlLayoutGeometry.Bounds(UI.JoystickLayoutArea,(RectTransform)UI.BtnPause.transform)};
            MobileControlLayoutGeometry.Render(UI.JoystickLayoutArea,(RectTransform)UI.MoveJoystickRoot.transform,UI.MoveOpacity,layout.Move,obstacles);
        }
        /// <summary>只展示当前快照；每次覆盖文字和条值，不缓存领域状态。</summary>
        private void Refresh()
        {
            var s=this.GetSystem<SurvivorSystem>().Snapshot;
            if(!s.Active || s.Finished){Hide();return;}
            UI.HealthText.text=Loc.T("ui.survivor.hud.health",s.Health,s.MaximumHealth);
            UI.TimeText.text=Loc.T("ui.survivor.time",FormatTime(s.SurvivalSeconds));
            RefreshGoldNumber();
            UI.HealthBar.value=s.MaximumHealth>0?Mathf.Clamp01((float)s.Health/s.MaximumHealth):0;
            UI.ExperienceBar.value=s.RequiredExperience>0?Mathf.Clamp01((float)s.Experience/s.RequiredExperience):0;
            UI.BtnPause.interactable=!s.Paused;
            var weapons=this.GetSystem<SurvivorWeaponSystem>();weaponKinds=weapons.EquippedWeapons;
            UI.WeaponSlots.totalCount=weapons.WeaponSlotCapacity;UI.WeaponSlots.RefreshCells();
        }
        /// <summary>从权威模型完整覆盖槽状态；无人机无弹夹，空槽不沿用上次图标或进度。</summary>
        internal static void RenderWeaponSlot(SurvivorWeaponSlotBoxUI box,SurvivorModel model,string kind)
        {
            bool rifle=kind=="Rifle",drone=kind=="Drone",molotov=kind=="Molotov",slimeBottle=kind=="SlimeBottle";
            bool missile=kind=="RocketSupport";
            box.Icon.gameObject.SetActive(rifle||drone||molotov||slimeBottle||missile);
            box.Icon.color=kind=="SlimeBottle"?new Color(.35f,1f,.2f):Color.white;
            box.Icon.sprite=rifle?box.RifleIcon:drone?box.DroneIcon:molotov||slimeBottle?box.MolotovIcon:missile?box.MissileIcon:null;
            box.AmmoRing.gameObject.SetActive(rifle||molotov||slimeBottle||missile);
            // 投掷冷却复用换弹外圈与颜色，仅消费系统快照，不增加UI计时器。
            if(molotov||slimeBottle||missile)
            {
                box.AmmoRing.fillAmount=missile?model.SupportCooldownProgress(kind):molotov?model.MolotovCooldownProgress:model.SlimeBottleCooldownProgress;
                bool cooling=(missile?model.SupportCooldownTimeRemaining(kind):molotov?model.MolotovCooldownTimeRemaining:model.SlimeBottleCooldownTimeRemaining)>0;
                box.AmmoRing.color=cooling?new Color(.25f,.75f,1f):new Color(1f,.94f,.72f);
                return;
            }
            bool reloading=rifle&&model.RifleReloadTimeRemaining>0;
            float amount=reloading?model.RifleReloadProgress:
                model.RifleMagazineSize>0?Mathf.Clamp01((float)model.RifleAmmo/model.RifleMagazineSize):0f;
            box.AmmoRing.fillAmount=rifle?amount:0f;
            box.AmmoRing.color=reloading?new Color(.25f,.75f,1f):
                amount<.25f?new Color(1f,.55f,.15f):new Color(1f,.94f,.72f);
        }
        /// <summary>使用累计分钟，不在一小时后回绕。</summary>
        internal static string FormatTime(double seconds){long t=(long)System.Math.Max(0,seconds);return $"{t/60:00}:{t%60:00}";}
    }
}
