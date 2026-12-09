namespace Game
{
    public sealed partial class SurvivorSystem
    {
        /// <summary>死亡提交仍由战斗系统发起，金币掉落由拾取模块判定。</summary>
        private void TryDropGold(ArcadeEnemyRuntime enemy)
        {
            EnsurePickupRuntimeConfigured();
            pickupRuntime.TryDropGold(enemy.Position,EnchantBirthHealth(enemy),enemy.Damage,missionMode,ref identity);
        }

        /// <summary>保持金币结算在经验拾取之后；失败提示仍由战斗系统限频。</summary>
        private void TickGold(float dt)
        {
            if(missionMode)return;
            EnsurePickupRuntimeConfigured();
            bool collected=pickupRuntime.TickGold(dt,player,config.PickupRadius+Bonus("Pickup"),missionMode,
                Economy,view,out var error);
            if(error!=null)
            {
                if(LastError!=error)Notify.ShowFloatTips(error);
                LastError=error;
            }
            else if(collected)LastError=null;
        }
    }
}
