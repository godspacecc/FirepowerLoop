using System;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;
namespace Game
{
    /// <summary>幸存者强化卡片控制器，负责刷新卡片内容并处理选择操作。</summary>
    public static class SurvivorUpgradeBoxCtrl
    {
        /// <summary>整卡选择与独立刷新分别绑定；复用时覆盖全部装饰、计数、可用状态与回调。</summary>
        public static void Bind(SurvivorUpgradeBoxUI view,int id,int revision,SurvivorSystem system,Action<int,int> choose,int slot,int remaining,bool canRefresh,Action<int,int> refresh)
        {
            Bind(view,id,revision,system,choose,slot,remaining,canRefresh,refresh,null,null);
        }
        /// <summary>绑定配置图标；兼容未传图标的旧调用并保持预制体图标。</summary>
        public static void Bind(SurvivorUpgradeBoxUI view,int id,int revision,SurvivorSystem system,Action<int,int> choose,int slot,int remaining,bool canRefresh,Action<int,int> refresh,Sprite upgradeIcon,Sprite fallbackIcon)
        {
            if(upgradeIcon!=null)view.UpgradeIcon.sprite=upgradeIcon;
            else if(fallbackIcon!=null)view.UpgradeIcon.sprite=fallbackIcon;
            BindDetails(view,id,revision,system,choose);
            view.FireBadge.SetActive(false);view.FrostBadge.SetActive(false);view.PierceBadge.SetActive(false);
            var accent=new Color(.82f,.66f,.35f);int level=0;string category="player";
            if(system.TryGetModifierUpgrade(id,out var modifier,out level))
            {
                bool hasStatus=system.TryGetModifierStatusEffect(id,out var application,out int statusLevel);
                string kind=hasStatus?application.DisplayKind:modifier.ModifierKind;category=kind=="Multishot"?"multishot":"modifier";
                string badge=hasStatus?application.BadgeKind:kind;
                view.FireBadge.SetActive(badge=="Fire");view.FrostBadge.SetActive(badge=="Frost");view.PierceBadge.SetActive(badge=="Pierce");
                if(hasStatus&&ColorUtility.TryParseHtmlString("#"+application.AccentColor,out var configuredAccent))accent=configuredAccent;
                else if(kind=="Fire")accent=new Color(.94f,.46f,.22f);else if(kind=="Frost")accent=new Color(.42f,.76f,.85f);
                if(hasStatus)
                {
                    string F(float v)=>v.ToString("0.##");
                    string Number(int at)=>FormatStatusMagnitude(application,at);
                    string amount=level==0?Number(1):Texts.SurvivorCardsNextStat(Number(level),Number(level+1));
                    string stat=Loc.T(application.CardStatKey,amount);
                    string route=string.IsNullOrEmpty(application.CardRouteKey)?string.Empty:Loc.T(application.CardRouteKey);
                    view.DetailText.text="<line-height=43>"+Loc.T(application.CardTriggerKey,F(application.DurationAtLevel(statusLevel+1)))+"\n<size=26><color=#"+ColorUtility.ToHtmlStringRGB(accent)+">"+stat+"</color></size>\n<size=17><color=#91A6A8>"+Loc.T(application.CardNoteKey)+"</color></size>\n<size=16><color=#7D9196>"+route+"</color></size></line-height>";
                }
                else if(kind=="Pierce"||kind=="Multishot")
                {
                    string amount=level==0?modifier.EffectCount(1).ToString():Texts.SurvivorCardsNextStat(modifier.EffectCount(level),modifier.EffectCount(level+1));
                    string stat=Loc.T("ui.survivor.cards."+kind+".stat",amount);
                    string route=kind=="Multishot"?Texts.SurvivorCardsCompatible:Texts.SurvivorCardsRouteRifletip;
                    view.DetailText.text="<line-height=43>"+Loc.T("ui.survivor.cards."+kind+".trigger")+"\n<size=26><color=#"+ColorUtility.ToHtmlStringRGB(accent)+">"+stat+"</color></size>\n<size=17><color=#91A6A8>"+Loc.T("ui.survivor.cards."+kind+".note")+"</color></size>\n<size=16><color=#7D9196>"+route+"</color></size></line-height>";
                }
            }
            else if(system.TryGetWeaponUpgrade(id,out _,out level,out _,out _))category="weapon";
            else
            {
                system.TryGetUpgradeDetails(id,out level,out _,out _,out _);
                if(system.TryGetRifleUpgradeDetails(id,out _,out _,out _))category="magazine";
                else if(system.TryGetRecoveryUpgradeDetails(id,out _,out _,out _,out _))category="recovery";
            }
            view.CategoryText.text=Loc.T("ui.survivor.cards.category."+category);
            view.LevelText.text=level==0?Texts.SurvivorCardsFirst:Texts.SurvivorCardsLevel(level,level+1);
            view.Accent.color=new Color(accent.r,accent.g,accent.b,.72f);
            view.RefreshCountText.text=remaining.ToString();view.RefreshCountText.color=canRefresh?new Color(.94f,.89f,.78f):new Color(.39f,.47f,.49f);
            foreach(var shape in view.BtnRefresh.GetComponentsInChildren<SurvivorUpgradeShape>())
                if(shape.name=="IconStroke"||shape.name=="RefreshArrow")shape.color=canRefresh?new Color(.94f,.89f,.78f):new Color(.39f,.47f,.49f);
            view.BtnRefresh.interactable=canRefresh;view.BtnRefresh.RemoveAllOnClickEvents();view.BtnRefresh.OnClickEvent(OnCardAction,refresh,revision,slot);
        }
        /// <summary>以稳定强化编号读取本地化文本，捕获当轮版本防止旧回调重复选择。</summary>
        private static void BindDetails(SurvivorUpgradeBoxUI view, int id, int revision, SurvivorSystem system, Action<int, int> choose)
        {
            if(system.TryGetModifierUpgrade(id,out var modifier,out int modifierLevel))
            {
                int nextLevel=modifierLevel+1;
                string F(float value)=>value.ToString("0.##");
                if(system.TryGetModifierStatusEffect(id,out var application,out modifierLevel))
                {
                    view.TitleText.text=Loc.T(application.TitleKey);
                    view.DetailText.text=Loc.T(application.DetailKey,F(application.DurationAtLevel(modifierLevel+1)),FormatStatusMagnitude(application,modifierLevel),FormatStatusMagnitude(application,modifierLevel+1));
                }
                else
                {
                    string effect=modifier.ModifierKind;view.TitleText.text=Loc.T("ui.survivor.modifier."+effect);
                    view.DetailText.text=effect=="Multishot"?Texts.SurvivorModifierMultishotDetail(modifierLevel,nextLevel,1+modifier.EffectCount(modifierLevel),1+modifier.EffectCount(nextLevel)):
                    effect=="Pierce"?Texts.SurvivorModifierPierceDetail(modifierLevel,nextLevel,modifier.EffectCount(modifierLevel),modifier.EffectCount(nextLevel)):
                    effect=="Explosion"?Texts.SurvivorModifierExplosionDetail(modifierLevel,nextLevel,F(modifier.EffectRadius(modifierLevel)),F(modifier.EffectRadius(nextLevel)),F(modifier.EffectDamage(modifierLevel)*100),F(modifier.EffectDamage(nextLevel)*100)):
                    Texts.SurvivorModifierSplitDetail(modifierLevel,nextLevel,modifier.EffectCount(modifierLevel),modifier.EffectCount(nextLevel),F(modifier.EffectDamage(modifierLevel)*100),F(modifier.EffectDamage(nextLevel)*100));
                }
                view.BtnSelect.interactable=true;view.BtnSelect.RemoveAllOnClickEvents();view.BtnSelect.OnClickEvent(OnCardAction,choose,revision,id);return;
            }
            if(system.TryGetWeaponUpgrade(id,out var kind,out int weaponLevel,out var before,out var after))
            {
                string name=Loc.T("ui.survivor.weapon."+kind);
                view.TitleText.text=kind=="Drone"?Texts.SurvivorCardsSupport:name;
                view.DetailText.text=weaponLevel==0?Texts.SurvivorWeaponAcquireDetail(after.Damage,after.FireIntervalSeconds.ToString("0.00")):
                    Texts.SurvivorWeaponUpgradeDetail(weaponLevel,weaponLevel+1,before.Damage,after.Damage,before.FireIntervalSeconds.ToString("0.00"),after.FireIntervalSeconds.ToString("0.00"));
                // 投掷武器展示火区每秒伤害和半径，避免误读成单颗子弹伤害或射速成长。
                if(kind=="Drone" && system.TryGetDroneFlameUpgradeDamage(id,out var currentDps,out var nextDps))
                    view.DetailText.text=Texts.SurvivorWeaponDroneFlameUpgradeDetail(currentDps.ToString("0.##"),nextDps.ToString("0.##"));
                if(kind=="Molotov")
                    view.DetailText.text=weaponLevel==0?Texts.SurvivorWeaponMolotovAcquireDetail(after.FireIntervalSeconds.ToString("0.#"),after.AreaDurationSeconds.ToString("0.#"),after.Damage,after.AreaRadius.ToString("0.##")):
                        Texts.SurvivorWeaponMolotovUpgradeDetail(before.Damage,after.Damage,before.AreaRadius.ToString("0.##"),after.AreaRadius.ToString("0.##"));
                if(kind=="RocketSupport")
                {
                    view.DetailText.text=weaponLevel==0?Texts.SurvivorWeaponRocketsupportAcquireDetail(after.Damage,after.FireIntervalSeconds.ToString("0.#")):
                        Texts.SurvivorWeaponRocketsupportUpgradeDetail(before.Damage,after.Damage,before.AreaRadius.ToString("0.##"),after.AreaRadius.ToString("0.##"));
                }
                if(kind=="SlimeBottle")
                {
                    system.TryGetSlimeUpgradeStrength(id,out var slow,out var nextSlow);
                    view.DetailText.text=weaponLevel==0?Texts.SurvivorWeaponSlimebottleAcquireDetail(after.FireIntervalSeconds.ToString("0.#"),after.AreaDurationSeconds.ToString("0.#"),after.AreaRadius.ToString("0.##"),(nextSlow*100).ToString("0.#")):
                        Texts.SurvivorWeaponSlimebottleUpgradeDetail(before.AreaRadius.ToString("0.##"),after.AreaRadius.ToString("0.##"),(slow*100).ToString("0.#"),(nextSlow*100).ToString("0.#"));
                }
                view.BtnSelect.interactable=true;view.BtnSelect.RemoveAllOnClickEvents();view.BtnSelect.OnClickEvent(OnCardAction,choose,revision,id);return;
            }
            system.TryGetUpgradeKind(id,out var stableKind);
            view.TitleText.text = Loc.T("ui.survivor.upgrade." + stableKind + ".title");
            bool valid=system.TryGetUpgradeDetails(id,out int level,out double current,out double next,out bool percentage);
            string Format(double value)=>percentage?(value*100).ToString("0.#")+"%":value.ToString("0.##");
            view.DetailText.text=valid?Texts.SurvivorUpgradeProgress(level,level+1,Format(current),Format(next)):string.Empty;
            if(valid&&(stableKind=="DroneFlame"||stableKind=="GlobalPickup"))view.DetailText.text=Loc.T("ui.survivor.upgrade."+stableKind+".detail");
            // 拾取显示实际半径和本次增量，避免把累计加成误读成最终距离。
            if(valid&&system.TryGetPickupUpgradeDetails(id,out var radius,out var nextRadius))
                view.DetailText.text=Texts.SurvivorUpgradePickupDetail(Format(radius),Format(nextRadius),Format(nextRadius-radius));
            if(valid&&system.TryGetMoveSpeedUpgradeDetails(id,out var speed,out var nextSpeed))
                view.DetailText.text=Texts.SurvivorUpgradeMoveSpeedDetail(speed.ToString("0.##"),nextSpeed.ToString("0.##"),(nextSpeed-speed).ToString("0.##"));
            // 使用原有卡片展示新强化的实际发数/秒数，不增加战斗HUD。
            if(valid&&system.TryGetRifleUpgradeDetails(id,out bool magazine,out var rifleCurrent,out var rifleNext))
                view.DetailText.text=magazine?Texts.SurvivorUpgradeMagazineDetail(Format(rifleCurrent),Format(rifleNext),Format(Math.Abs(rifleNext-rifleCurrent))):
                    Texts.SurvivorUpgradeReloadDetail(Format(rifleCurrent),Format(rifleNext),Format(Math.Abs(rifleNext-rifleCurrent)));
            // 恢复条件和每秒恢复量由战斗系统提供；界面继续使用原来的卡片布局。
            if(valid&&system.TryGetRecoveryUpgradeDetails(id,out var recoveryKind,out var delay,out var recoveryCurrent,out var recoveryNext))
                view.DetailText.text=Loc.T("ui.survivor.upgrade."+recoveryKind+".detail",delay.ToString("0.#"),recoveryCurrent.ToString("0.#"),recoveryNext.ToString("0.#"));
            view.BtnSelect.interactable = valid;
            view.BtnSelect.RemoveAllOnClickEvents();
            view.BtnSelect.OnClickEvent(OnCardAction,choose,revision,id);
        }

        /// <summary>调用卡片当前绑定的选择或刷新操作。</summary>
        private static void OnCardAction(object[] args)
        {
            var action=args.GetArg<Action<int,int>>(0);
            action?.Invoke(args.GetArg<int>(1),args.GetArg<int>(2));
        }

        /// <summary>百分比行为按百分数展示，其余效果显示配置中的实际数值。</summary>
        private static string FormatStatusMagnitude(SurvivorEffectApplicationDefinition application,int level)
        {
            float value=application.MagnitudeAtLevel(level);
            if(application.Effect.Operation=="MovementSlow"||application.Effect.Operation=="MaxHealthPerStack"||
                application.Effect.Operation=="MoveSpeedPerStack"||application.MagnitudeMode=="DamageFraction")value*=100;
            return value.ToString("0.##");
        }
    }
}
