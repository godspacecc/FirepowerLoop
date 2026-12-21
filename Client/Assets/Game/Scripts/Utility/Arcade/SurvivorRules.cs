using System;

namespace Game
{
    /// <summary>保存一场幸存者对局的等级、经验、强化机会和存活时间。</summary>
    public sealed class SurvivorRunState
    {
        /// <summary>计算升级所需经验的起始值和每级增长值。</summary>
        private readonly int baseExperience, experienceGrowth;
        public int Level { get; private set; }=1;
        public long Experience { get; private set; }
        public int PendingChoices { get; private set; }
        public double ElapsedSeconds { get; private set; }
        public bool Finished { get; private set; }
        public long RequiredExperience => (long)baseExperience+(long)(Level-1)*experienceGrowth;

        /// <summary>创建一场对局的状态，并设置升级经验规则。</summary>
        public SurvivorRunState(int baseExperience,int experienceGrowth)
        {
            if(baseExperience<=0 || experienceGrowth<0) throw new ArgumentOutOfRangeException(nameof(baseExperience));
            this.baseExperience=baseExperience; this.experienceGrowth=experienceGrowth;
        }

        /// <summary>加入经验并计算升级次数；一次处理大量经验，避免逐级重复计算。</summary>
        public void AddExperience(long amount)
        {
            if(Finished || amount<=0) return;
            long available=amount>long.MaxValue-Experience?long.MaxValue:Experience+amount;
            int low=0,high=int.MaxValue-Level;
            decimal first=RequiredExperience;
            while(low<high)
            {
                int count=low+(int)(((long)high-low+1)/2);
                decimal cost=(decimal)count*first+(decimal)experienceGrowth*count*(count-1)/2;
                if(cost<=available) low=count; else high=count-1;
            }
            long consumed=(long)((decimal)low*first+(decimal)experienceGrowth*low*(low-1)/2);
            Experience=available-consumed; Level+=low; PendingChoices+=low;
        }

        /// <summary>对局未暂停、未结束且没有待选强化时，增加存活时间。</summary>
        public void Advance(double seconds,bool paused)
        {
            if(Finished || paused || PendingChoices>0 || seconds<=0 || double.IsNaN(seconds) || double.IsInfinity(seconds)) return;
            double next=ElapsedSeconds+seconds;
            if(!double.IsInfinity(next)) ElapsedSeconds=next;
        }

        /// <summary>确认一次强化选择，并消耗一个待处理的强化机会。</summary>
        public bool ConsumePendingChoice()
        {
            if(Finished||PendingChoices<=0)return false;
            PendingChoices--;
            return true;
        }

        /// <summary>结束本场对局；重复调用不会重复结束。</summary>
        public bool Finish()
        {
            if(Finished) return false;
            Finished=true;
            return true;
        }
    }
}
