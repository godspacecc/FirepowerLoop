using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>据点防守设施状态，保存施工中和完工后的建筑实例。</summary>
    public sealed class DefenseFacilityModel : AbstractModel
    {
        internal readonly Dictionary<string, DefenseFacilityState> Facilities = new Dictionary<string, DefenseFacilityState>();

        internal void Clear() => Facilities.Clear();

        protected override void OnInit() => Clear();
    }

    /// <summary>单座设施运行状态。</summary>
    public sealed class DefenseFacilityState
    {
        public string InstanceId;
        public string FacilityId;
        /// <summary>建筑占地中心的战场平面坐标，施工和完工共用。</summary>
        public Vector2 Position;
        /// <summary>地图预设的朝向，以及是否由地图免费提供初建。</summary>
        public byte QuarterTurns;
        public bool IsMapPreset;
        /// <summary>施工剩余对局秒数，施工中的建筑暂不参与战斗。</summary>
        public float BuildRemainingSeconds;
        public int Level;
        public int Health;
        public int MaxHealth;
        /// <summary>设施曾经掉血，升级恢复生命时仍保留这段受伤记录。</summary>
        public bool HasTakenDamage;
        /// <summary>升级剩余对局秒数，期间继续使用当前等级。</summary>
        public float UpgradeRemainingSeconds;
        /// <summary>已扣费的修复还需经过的对局秒数。</summary>
        internal float RepairRemainingSeconds;
        /// <summary>修复开工时买下的生命恢复量。</summary>
        internal int RepairHealth;
        public float AttackCooldown;
    }
}
