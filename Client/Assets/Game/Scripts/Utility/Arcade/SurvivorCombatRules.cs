using System;

namespace Game
{
    /// <summary>选择自动瞄准目标，并计算刷怪间隔、数量和经验掉落。</summary>
    public static class SurvivorCombatRules
    {
        /// <summary>从可攻击的敌人中选择射程内最近的一只；距离相同时选择编号较小的敌人。</summary>
        public static long SelectTarget(float playerX,float playerZ,float range,long[] ids,float[] x,float[] z,bool[] attackable)
        {
            if(!Finite(playerX)||!Finite(playerZ)||!Finite(range)||range<=0 || ids==null || x==null || z==null || attackable==null ||
                ids.Length!=x.Length || ids.Length!=z.Length || ids.Length!=attackable.Length) return 0;
            long selected=0; double distance=(double)range*range;
            for(int i=0;i<ids.Length;i++)
            {
                if(ids[i]<=0 || !attackable[i] || !Finite(x[i]) || !Finite(z[i])) continue;
                double dx=(double)x[i]-playerX,dz=(double)z[i]-playerZ, next=dx*dx+dz*dz;
                if(next<distance || next==distance&&(selected==0 || ids[i]<selected))
                {selected=ids[i];distance=next;}
            }
            return selected;
        }

        /// <summary>随存活时间缩短刷怪间隔，但不会低于配置的最短间隔。</summary>
        public static float SpawnInterval(double elapsedSeconds,float initial,float minimum,float accelerationPerMinute)
        {
            if(!Finite(initial)||!Finite(minimum)||!Finite(accelerationPerMinute)||initial<=0||minimum<=0||minimum>initial||accelerationPerMinute<0)
                throw new ArgumentOutOfRangeException(nameof(initial),"刷怪间隔配置无效");
            if(double.IsNaN(elapsedSeconds)||elapsedSeconds<0) elapsedSeconds=0;
            return (float)Math.Max(minimum,initial/(1+elapsedSeconds/60*accelerationPerMinute));
        }

        /// <summary>计算本帧还能生成多少敌人；超出存活上限的数量不会留到后续帧补发。</summary>
        public static int SpawnBudget(int alive,int maximum,int requested)
            =>alive<0 || maximum<=0 || requested<=0 || alive>=maximum?0:Math.Min(maximum-alive,requested);

        /// <summary>根据掉落概率和随机数判断是否掉落经验；概率或随机数无效时返回 false。</summary>
        public static bool ShouldDropExperience(float chance,float sample)
            => Finite(chance) && chance>=0 && chance<=1 && Finite(sample) && sample>=0 && sample<1 && sample<chance;

        private static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
    }
}
