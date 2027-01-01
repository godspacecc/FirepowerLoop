using QFramework;
using UnityEngine;
namespace Game
{
    /// <summary>幸存者战斗界面控制器，负责刷新本局状态和战斗操作提示。</summary>
    public sealed class SurvivorHudUICtrl : BaseUICtrl
    {
        private SurvivorHudUI UI => (SurvivorHudUI)BaseUI;
        /// <summary>可见期更新与事件订阅由同一开关成对释放。</summary>
        private bool joystickRegistered;
        /// <summary>昼夜游戏时钟按分钟缓存，暂停和测试跳转都读取同一表现时钟。</summary>
        private long renderedClockMinute=long.MinValue;
        // 天气预报只在剩余整秒或语言改变时重绘。
        private int renderedForecastSeconds = -1;
        /// <summary>列表读取当前装备；空槽和已有武器使用相同的卡片布局。</summary>
        private string[] weaponKinds=System.Array.Empty<string>();
        /// <summary>负责金币拾取飞行和余额文字表现。</summary>
        private SurvivorGoldFlightPresenter goldFlightPresenter;
        public override bool BlocksGame => false;
        public override UILayer Layer() => UILayer.HUD;
        protected override string Path() => "Survivor/SurvivorHud";
        protected override void OnInit()
        {
            goldFlightPresenter=new SurvivorGoldFlightPresenter(UI,this.GetModel<SurvivorModel>());
            this.RegisterEvent<SurvivorPlayerHurtEvent>(_=>{if(IsShow())UI.HurtEdges.Play();}).UnRegisterWhenGameObjectDestroyed(BaseUI);
            UI.GoldFlightList.AddItemRefreshListener(goldFlightPresenter.RefreshGoldFlight);
            UI.WeaponSlots.AddItemRefreshListener((item,index)=>{
                var box=item.GetComponent<SurvivorWeaponSlotBoxUI>();
                RenderWeaponSlot(box,this.GetModel<SurvivorModel>(),index<weaponKinds.Length?weaponKinds[index]:null);
            });
            this.RegisterEvent<MobileInputModeChangedEvent>(_=>{if(IsShow())RefreshJoystick();}).UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<MobileControlLayoutChangedEvent>(_=>{if(IsShow())RefreshJoystick();}).UnRegisterWhenGameObjectDestroyed(BaseUI);
            UI.BtnPause.onClick.AddListener(() => this.GetSystem<HotKeySystem>().TryExecuteAction(HotKeyActionIds.TogglePause));
            UI.BtnReload.onClick.AddListener(() => this.GetSystem<HotKeySystem>().TryExecuteAction(HotKeyActionIds.Reload));
            this.RegisterEvent<SurvivorChangedEvent>(_ => { if(IsShow()) Refresh(); }).UnRegisterWhenGameObjectDestroyed(BaseUI);
            this.RegisterEvent<LanguageChangedEvent>(_ => {
                if (!IsShow()) return;
                renderedForecastSeconds = -1;
                Refresh();
                RenderSurvivorClock(this.GetSystem<SurvivorSystem>().DayNightPresentationSeconds,true);
            }).UnRegisterWhenGameObjectDestroyed(BaseUI);
        }
        protected override void OnShow()
        {
            if(!joystickRegistered){UIHelper.BlockingUIChanged+=OnBlockingUiChanged;LifeCycle.RegisterUpdate(RefreshVisibleHud);joystickRegistered=true;}
            renderedClockMinute=long.MinValue;
            renderedForecastSeconds=-1;
            Canvas.ForceUpdateCanvases();RefreshJoystick();Refresh();
        }
        protected override void OnHide()=>ReleaseJoystick();
        protected override void OnUnload()
        {
            ReleaseJoystick();
            goldFlightPresenter=null;
        }
        /// <summary>隐藏、卸载和遮挡都通过官方松手入口清零虚拟轴。</summary>
        private void ReleaseJoystick()
        {
            if(UI!=null)UI.HurtEdges.Clear();
            ClearGoldPickupFeedback();
            if(joystickRegistered){UIHelper.BlockingUIChanged-=OnBlockingUiChanged;LifeCycle.UnregisterUpdate(RefreshVisibleHud);joystickRegistered=false;}
            if(UI!=null){UI.MoveJoystick.OnPointerUp(null);UI.MoveJoystickRoot.SetActive(false);}
        }
        /// <summary>可见期回调与摇杆共同注册；游戏时钟由对局状态事件刷新。</summary>
        private void RefreshVisibleHud()
        {
            if(UI==null||!IsShow())return;
            RefreshJoystick();
            goldFlightPresenter?.Advance(Time.unscaledDeltaTime);
            var combat=this.GetSystem<SurvivorSystem>().Snapshot;
            UI.HurtEdges.Tick(combat.Active&&!combat.Paused&&!combat.Finished&&!UIHelper.HasUIOpen?Time.unscaledDeltaTime:0);
        }
        /// <summary>按昼夜表现时钟映射 24 小时制；正午为白天起点，午夜为深夜中心。</summary>
        internal bool RenderSurvivorClock(double elapsedSeconds,bool force)
        {
            double cycle=SurvivorDayNightRules.CycleSeconds;
            double normalized=elapsedSeconds%cycle;
            if(normalized<0)normalized+=cycle;
            long minute=(long)System.Math.Floor((normalized/cycle*24d*60d)+12d*60d)% (24*60);
            if(!force&&minute==renderedClockMinute)return false;
            renderedClockMinute=minute;
            UI.ClockText.text=Texts.SurvivorHudClock($"{minute/60:00}:{minute%60:00}");
            return true;
        }
        private void OnBlockingUiChanged(bool blocked)=>RefreshJoystick();

        /// <summary>显示战斗系统提供的雷暴倒计时，不自行推进时间。</summary>
        private void RenderWeatherForecast(int seconds)
        {
            if (seconds == renderedForecastSeconds) return;
            renderedForecastSeconds = seconds;
            UI.WeatherForecastText.gameObject.SetActive(seconds > 0);
            if (seconds > 0) UI.WeatherForecastText.text = Loc.T("ui.survivor.weather.storm_in", seconds);
        }
        /// <summary>由拾取反馈调用；只有金币 HUD 正在显示时接收动画。</summary>
        public bool TryPlayGoldPickup(long amount,Vector2 screenPosition)
        {
            return IsShow()&&goldFlightPresenter.TryPlayGoldPickup(amount,screenPosition);
        }
        /// <summary>清除当前金币飞行表现，供界面隐藏和地图结束复用。</summary>
        public void ClearGoldPickupFeedback()=>goldFlightPresenter?.ClearGoldPickupFeedback();
        /// <summary>使用闯关同一份移动布局设置；仅渲染移动摇杆。</summary>
        private void RefreshJoystick()
        {
            if(UI==null)return;
            // PC通过Esc暂停，触屏模式保留按钮；跟随输入模式切换即时刷新。
            bool mobile=this.GetSystem<MobileInputSystem>().IsMobileInputMode;
            UI.BtnPause.gameObject.SetActive(mobile);
            UI.BtnReload.gameObject.SetActive(mobile && this.GetSystem<SurvivorSystem>().Snapshot.Active);
            var state=this.GetSystem<SurvivorSystem>().Snapshot;
            bool visible=IsShow()&&state.Active&&!state.Finished&&!state.Paused&&!UIHelper.HasUIOpen&&mobile;
            if(!visible&&UI.MoveJoystickRoot.activeSelf)UI.MoveJoystick.OnPointerUp(null);
            UI.MoveJoystickRoot.SetActive(visible);
            if(UI.JoystickLayoutArea.rect.width<=0||UI.JoystickLayoutArea.rect.height<=0)return;
            var layout=this.GetModel<MobileControlLayoutModel>().ToData();
            MobileControlLayoutGeometry.RenderButton(UI.JoystickLayoutArea,(RectTransform)UI.BtnPause.transform,layout.Pause);
            MobileControlLayoutGeometry.RenderButton(UI.JoystickLayoutArea,(RectTransform)UI.BtnReload.transform,layout.Reload);
            var obstacles=new[]
            {
                MobileControlLayoutGeometry.Bounds(UI.JoystickLayoutArea,(RectTransform)UI.BtnPause.transform),
                MobileControlLayoutGeometry.Bounds(UI.JoystickLayoutArea,(RectTransform)UI.BtnReload.transform)
            };
            MobileControlLayoutGeometry.Render(UI.JoystickLayoutArea,(RectTransform)UI.MoveJoystickRoot.transform,UI.MoveOpacity,layout.Move,obstacles);
        }
        /// <summary>每次刷新都从当前状态更新文字和进度条，不在界面保存对局数据。</summary>
        private void Refresh()
        {
            var s=this.GetSystem<SurvivorSystem>().Snapshot;
            if(!s.Active || s.Finished){Hide();return;}
            bool isDefense = this.GetSystem<DefenseRunSystem>()?.IsActive == true;
            RenderHealth(UI, isDefense, s.Health, s.MaximumHealth);
            UI.TimeText.text=Texts.SurvivorTime(FormatTime(s.SurvivalSeconds));
            RenderSurvivorClock(this.GetSystem<SurvivorSystem>().DayNightPresentationSeconds,false);
            RenderWeatherForecast(this.GetSystem<SurvivorWeatherSystem>()?.ForecastSeconds ?? 0);
            goldFlightPresenter.RefreshGoldNumber();
            UI.ExperienceBar.value=s.RequiredExperience>0?Mathf.Clamp01((float)s.Experience/s.RequiredExperience):0;
            UI.BtnPause.interactable=!s.Paused;
            UI.BtnReload.interactable=this.GetSystem<SurvivorSystem>().CanRequestReload;
            // 据点在自己的 HUD 中渲染手持武器槽，公共战斗信息仍由此 HUD 刷新。
            UI.WeaponSlots.gameObject.SetActive(!isDefense);
            if(isDefense)return;
            var weapons=this.GetSystem<SurvivorWeaponSystem>();weaponKinds=weapons.EquippedWeapons;
            UI.WeaponSlots.totalCount=weapons.WeaponSlotCapacity;UI.WeaponSlots.RefreshCells();
        }

        /// <summary>两种玩法读取同一份生命值，按模式选用 Prefab 中的血量布局。</summary>
        internal static void RenderHealth(SurvivorHudUI ui, bool isDefense, int health, int maximumHealth)
        {
            ui.HealthBar.gameObject.SetActive(!isDefense);
            ui.HealthText.gameObject.SetActive(!isDefense);
            ui.DefenseHealthBar.gameObject.SetActive(isDefense);
            ui.DefenseHealthText.gameObject.SetActive(isDefense);
            var bar = isDefense ? ui.DefenseHealthBar : ui.HealthBar;
            var label = isDefense ? ui.DefenseHealthText : ui.HealthText;
            bar.value = maximumHealth > 0 ? Mathf.Clamp01((float)health / maximumHealth) : 0f;
            label.text = Texts.SurvivorHudHealth(health, maximumHealth);
        }
        /// <summary>根据当前武器状态刷新槽位；无人机不显示弹匣，空槽会清除旧图标和进度。</summary>
        internal static void RenderWeaponSlot(SurvivorWeaponSlotBoxUI box,SurvivorModel model,string kind)
        {
            bool rifle=kind=="Rifle",drone=kind=="Drone",molotov=kind=="Molotov",slimeBottle=kind=="SlimeBottle";
            bool missile=kind=="RocketSupport";
            box.Icon.gameObject.SetActive(rifle||drone||molotov||slimeBottle||missile);
            box.Icon.color=kind=="SlimeBottle"?new Color(.35f,1f,.2f):Color.white;
            box.Icon.sprite=rifle?box.RifleIcon:drone?box.DroneIcon:molotov||slimeBottle?box.MolotovIcon:missile?box.MissileIcon:null;
            box.AmmoRing.gameObject.SetActive(rifle||molotov||slimeBottle||missile);
            // 投掷物冷却沿用换弹外圈和颜色；界面读取系统提供的剩余时间，不单独计时。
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
