using System;
#if DOTNET
using UpgradeConfig=ET.ArcadeWeaponUpgradeConfig;
#else
using UpgradeConfig=global::ArcadeWeaponUpgradeConfig;
#endif

namespace FirepowerLoop.Arcade
{
    /// <summary>武器强化持续时间、移动加成和紫级效果的参数。</summary>
#if DOTNET
    [ET.EnableClass]
#endif
    public sealed class ArcadeWeaponUpgradeTuning
    {
        public readonly float MinimumPowerSeconds,PurpleMoveSpeedPercent;
        public readonly string RedPowerupId,PurplePowerupId;
        /// <summary>紫级火箭的数量、散开角度、转向速度和攻击范围。</summary>
        public readonly int PurpleRocketCount;
        public readonly float PurpleRocketSpreadDegrees,PurpleRocketTurnRadians,PurpleRocketRange;
        /// <summary>紫级射线的反射次数、连锁目标数量和连锁范围。</summary>
        public readonly int PurpleRayReflections,PurpleRayChainCount;
        public readonly float PurpleRayChainRange;
        /// <summary>六种武器升到紫级后的特殊效果参数。</summary>
        public ArcadeWeaponEvolutionTuning Evolution { get; private set; }
        public ArcadeWeaponUpgradeTuning(float minimum,float move,string red,string purple,int rocketCount,float rocketSpread,float rocketTurn,float rocketRange,int rayReflections,int rayCount,float rayRange)
        {MinimumPowerSeconds=minimum;PurpleMoveSpeedPercent=move;RedPowerupId=red;PurplePowerupId=purple;PurpleRocketCount=rocketCount;PurpleRocketSpreadDegrees=rocketSpread;PurpleRocketTurnRadians=rocketTurn;PurpleRocketRange=rocketRange;PurpleRayReflections=rayReflections;PurpleRayChainCount=rayCount;PurpleRayChainRange=rayRange;}
        public static ArcadeWeaponUpgradeTuning FromConfig(UpgradeConfig row)=>row==null?null:new ArcadeWeaponUpgradeTuning(row.MinimumPowerSeconds,row.PurpleMoveSpeedPercent,row.RedPowerupId,row.PurplePowerupId,row.PurpleRocketCount,row.PurpleRocketSpreadDegrees,row.PurpleRocketTurnRadians,row.PurpleRocketRange,row.PurpleRayReflections,row.PurpleRayChainCount,row.PurpleRayChainRange){Evolution=new ArcadeWeaponEvolutionTuning(row)};
    }
    /// <summary>计算武器强化等级、剩余时间和紫级移动速度加成。</summary>
    public static class ArcadeWeaponUpgradeRules
    {
        /// <summary>根据强化幅度和剩余时间，返回普通、红级或紫级。</summary>
        public static int Level(float magnitude,float seconds)=>seconds>0&&Finite(seconds)&&Finite(magnitude)?Math.Max(0,Math.Min(2,(int)Math.Round(magnitude)-1)):0;
        public static int RepeatedLevel(int current)=>Math.Min(2,Math.Max(0,current)+1);
        /// <summary>补充强化时间；新时间只会延长，不会缩短当前剩余时间。</summary>
        public static float Refill(float current,float grant)=>Math.Max(Finite(current)?Math.Max(0,current):0,Finite(grant)?Math.Max(0,grant):0);
        public static float PowerSeconds(float current,float grant,ArcadeWeaponUpgradeTuning tuning)=>Refill(current,Refill(grant,tuning.MinimumPowerSeconds));
        public static float MovementMultiplier(int level,ArcadeWeaponUpgradeTuning tuning)=>level>=2?1+tuning.PurpleMoveSpeedPercent:1;
        public static bool Valid(ArcadeWeaponUpgradeTuning t)=>t!=null&&Finite(t.MinimumPowerSeconds)&&t.MinimumPowerSeconds>0&&Finite(t.PurpleMoveSpeedPercent)&&t.PurpleMoveSpeedPercent>=0&&t.PurpleMoveSpeedPercent<=1&&
            !string.IsNullOrWhiteSpace(t.RedPowerupId)&&!string.IsNullOrWhiteSpace(t.PurplePowerupId)&&t.RedPowerupId!=t.PurplePowerupId&&t.PurpleRocketCount==3&&Finite(t.PurpleRocketSpreadDegrees)&&t.PurpleRocketSpreadDegrees>=0&&t.PurpleRocketSpreadDegrees<=90&&
            Finite(t.PurpleRocketTurnRadians)&&t.PurpleRocketTurnRadians>0&&Finite(t.PurpleRocketRange)&&t.PurpleRocketRange>0&&t.PurpleRayReflections==0&&t.PurpleRayChainCount==2&&Finite(t.PurpleRayChainRange)&&t.PurpleRayChainRange>0&&(t.Evolution==null||t.Evolution.Valid);
        /// <summary>把总伤害平均分给多枚弹丸；无法整除的余数依次分给前几枚。</summary>
        public static int SplitVolleyDamage(int total,int count,int index)=>count>0&&index>=0&&index<count?total/count+(index<total%count?1:0):0;
        private static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);


    }

    /// <summary>记录紫级射线命中后短暂显示的电弧位置和剩余时间。</summary>
#if DOTNET
    [ET.EnableClass]
#endif
    public sealed class ArcadeRayArcState
    {
        public const int Kind=30;
        public readonly ArcadeContentAreaSnapshot Snapshot;
        public float RemainingSeconds;
        public ArcadeRayArcState(int id,float x,float z,float endX,float endZ)
        {Snapshot=new ArcadeContentAreaSnapshot(id,Kind,x,z,.07f,false,endX,endZ,true);RemainingSeconds=.18f;}
    }
}
