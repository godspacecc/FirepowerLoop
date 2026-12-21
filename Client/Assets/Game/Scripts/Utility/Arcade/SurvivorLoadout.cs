using System;
using System.Collections.Generic;

namespace Game
{
    /// <summary>保存本局已装备武器及各自等级。</summary>
    public sealed class SurvivorLoadout
    {
        /// <summary>本局最多可以装备的武器数量。</summary>
        public int Capacity { get; }
        /// <summary>已装备的武器种类数。</summary>
        public int UsedSlots => levels.Count;
        /// <summary>各武器当前等级。</summary>
        private readonly Dictionary<string,int> levels=new Dictionary<string,int>(StringComparer.Ordinal);
        /// <summary>按获得先后排列的武器编号。</summary>
        private readonly List<string> equipped=new List<string>();
        public string[] Weapons=>equipped.ToArray();
        /// <summary>创建武器栏并装备初始武器。</summary>
        public SurvivorLoadout(int capacity,string initialWeapon)
        {
            if(capacity<1 || string.IsNullOrWhiteSpace(initialWeapon))throw new ArgumentException("武器槽或初始武器无效");
            Capacity=capacity;levels.Add(initialWeapon,1);equipped.Add(initialWeapon);
        }
        /// <summary>返回武器等级；未装备时返回0。</summary>
        public int LevelOf(string weapon)=>weapon!=null&&levels.TryGetValue(weapon,out var level)?level:0;
        /// <summary>检查武器是否还可以获得或升级。</summary>
        public bool CanUpgrade(string weapon,int maximumLevel)=>!string.IsNullOrWhiteSpace(weapon)&&maximumLevel>0&&LevelOf(weapon)<maximumLevel&&(LevelOf(weapon)>0||UsedSlots<Capacity);
        /// <summary>获得新武器或提升已有武器等级；条件不满足时不改变武器栏。</summary>
        public bool TryUpgrade(string weapon,int maximumLevel)
        {
            if(!CanUpgrade(weapon,maximumLevel))return false;
            if(LevelOf(weapon)==0)equipped.Add(weapon);levels[weapon]=LevelOf(weapon)+1;return true;
        }
    }
}
