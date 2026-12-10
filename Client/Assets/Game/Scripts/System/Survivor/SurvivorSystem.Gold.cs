namespace Game
{
    public sealed partial class SurvivorSystem
    {
        /// <summary>保持金币结算在经验拾取之后；失败提示仍由战斗系统限频。</summary>
        private void TickGold(float dt)
        {
            EnsurePickupSystemConfigured();
            bool collected=Pickup.TickGold(dt,player,config.PickupRadius+Bonus("Pickup"),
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
