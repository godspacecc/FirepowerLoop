using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>据点防守设施状态，保存固定建造点占用和设施实例。</summary>
    public sealed class DefenseFacilityModel : AbstractModel
    {
        internal readonly Dictionary<string, DefenseBuildPointState> BuildPoints = new Dictionary<string, DefenseBuildPointState>();
        internal readonly Dictionary<string, DefenseFacilityState> Facilities = new Dictionary<string, DefenseFacilityState>();

        internal void Clear()
        {
            BuildPoints.Clear();
            Facilities.Clear();
        }

        protected override void OnInit() => Clear();
    }

    /// <summary>固定建造点运行状态。</summary>
    public sealed class DefenseBuildPointState
    {
        public string PointId;
        public string FacilityInstanceId;
        public Vector2 Position;
        /// <summary>已扣费且尚未建成的设施配置标识。</summary>
        public string PendingFacilityId;
        /// <summary>建造剩余对局秒数。</summary>
        public float BuildRemainingSeconds;
    }

    /// <summary>单座设施运行状态。</summary>
    public sealed class DefenseFacilityState
    {
        public string InstanceId;
        public string FacilityId;
        public string PointId;
        public int Level;
        public int Health;
        public int MaxHealth;
        /// <summary>设施曾经掉血，升级恢复生命时仍保留这段受伤记录。</summary>
        public bool HasTakenDamage;
        /// <summary>升级剩余对局秒数，期间继续使用当前等级。</summary>
        public float UpgradeRemainingSeconds;
        public float AttackCooldown;
    }
}
