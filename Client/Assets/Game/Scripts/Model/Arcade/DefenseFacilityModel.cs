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
        public float AttackCooldown;
    }
}
