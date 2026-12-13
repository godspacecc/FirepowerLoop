using System;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>武器姿态设置数据，负责保存本地武器姿态配置。</summary>
    [Serializable]
    public sealed class WeaponPoseSettingsData
    {
        public int version = 1;
        public List<WeaponPoseSetting> poses = new List<WeaponPoseSetting>();
        public WeaponPoseSettingsData Clone() => JsonUtility.FromJson<WeaponPoseSettingsData>(JsonUtility.ToJson(this));
    }

    /// <summary>武器姿态设置，负责保存单个姿态的本地调整值。</summary>
    [Serializable]
    public sealed class WeaponPoseSetting
    {
        public string weaponId;
        /// <summary>动作定义资产名是持久化身份，重命名资产前需迁移本机配置。</summary>
        public string animationId = string.Empty;
        public bool positionEnabled;
        public Vector3 position;
        public bool rotationEnabled;
        /// <summary>相对主手挂点的欧拉角，单位为度。</summary>
        public Vector3 eulerAngles;
        public bool scaleEnabled;
        public Vector3 scale = Vector3.one;
        public void Apply(ref Vector3 p, ref Quaternion r, ref Vector3 s)
        {
            if (positionEnabled) p = position;
            if (rotationEnabled) r = Quaternion.Euler(eulerAngles);
            if (scaleEnabled) s = scale;
        }
    }

    /// <summary>武器姿态设置模型，负责保存当前会话中的姿态调整。</summary>
    public sealed class WeaponPoseSettingsModel : AbstractModel
    {
        internal WeaponPoseSettingsData Data = new WeaponPoseSettingsData();
        public bool HasUnsavedChanges { get; internal set; }
        public int Revision { get; internal set; }
        protected override void OnInit() { }
    }
}
