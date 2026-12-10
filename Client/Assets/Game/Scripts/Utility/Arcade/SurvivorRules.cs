using System;

namespace Game
{
    /// <summary>幸存者本局纯状态；由模式Model持有，不读写闯关进度或场景对象。</summary>
    public sealed class SurvivorRunState
    {
        /// <summary>经验曲线来自模式配置，测试可传入小阈值。</summary>
        private readonly int baseExperience, experienceGrowth;
        public int Level { get; private set; }=1;
        public long Experience { get; private set; }
        public int PendingChoices { get; private set; }
        public double ElapsedSeconds { get; private set; }
        public bool Finished { get; private set; }
        public long RequiredExperience => (long)baseExperience+(long)(Level-1)*experienceGrowth;

        /// <summary>创建只处理经验与时间的本局状态。</summary>
        public SurvivorRunState(int baseExperience,int experienceGrowth)
        {
            if(baseExperience<=0 || experienceGrowth<0) throw new ArgumentOutOfRangeException(nameof(baseExperience));
            this.baseExperience=baseExperience; this.experienceGrowth=experienceGrowth;
        }

        /// <summary>使用等差级数及二分处理巨额经验，避免大量连升阻塞主线程。</summary>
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

        /// <summary>暂停、选择强化、结束以及非法时间均不推进生存时间。</summary>
        public void Advance(double seconds,bool paused)
        {
            if(Finished || paused || PendingChoices>0 || seconds<=0 || double.IsNaN(seconds) || double.IsInfinity(seconds)) return;
            double next=ElapsedSeconds+seconds;
            if(!double.IsInfinity(next)) ElapsedSeconds=next;
        }

        /// <summary>一次强化提交成功后消费一个待处理机会。</summary>
        public bool ConsumePendingChoice()
        {
            if(Finished||PendingChoices<=0)return false;
            PendingChoices--;
            return true;
        }

        /// <summary>死亡或主动退出仅结束一次；结果保存事务由模式System负责。</summary>
        public bool Finish()
        {
            if(Finished) return false;
            Finished=true;
            return true;
        }
    }
}
