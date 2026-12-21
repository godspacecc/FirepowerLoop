using UnityEngine;

namespace Game
{
    /// <summary>保存第三人称、瞄准、交谈和第一人称镜头的距离、角度与跟随设置。</summary>
    [CreateAssetMenu(fileName = "ShoulderCameraProfile", menuName = "FirepowerLoop/Shoulder Camera Profile")]
    public sealed class ShoulderCameraProfile : ScriptableObject
    {
        public float TargetHeight = 1.6f;
        /// <summary>交谈时镜头看向 NPC 的高度，单位为米。</summary>
        public float DialogueTargetHeight = 1.45f;
        /// <summary>交谈时镜头离 NPC 的距离和左右偏移，单位为米。</summary>
        public float DialogueDistance = 2.6f;
        public float DialogueShoulderOffset = 0.65f;
        /// <summary>交谈镜头的垂直视野角，单位为度。</summary>
        public float DialogueFieldOfView = 45f;
        /// <summary>第一人称镜头相对玩家脚下的高度，单位为米。</summary>
        public float FirstPersonEyeHeight = 1.6f;
        /// <summary>第一人称镜头的垂直视野角，单位为度。</summary>
        public float FirstPersonFieldOfView = 70f;
        /// <summary>第一人称镜头最近可显示物体的距离，单位为米。</summary>
        public float FirstPersonNearClipPlane = 0.05f;
        /// <summary>普通第三人称镜头的左右偏移和跟随距离，单位为米。</summary>
        public float ShoulderOffset = 0.25f;
        public float FollowDistance = 3.5f;
        /// <summary>普通第三人称镜头的垂直视野角，单位为度。</summary>
        public float FieldOfView = 60f;
        /// <summary>瞄准时镜头的左右偏移和跟随距离，单位为米。</summary>
        public float AimShoulderOffset = 0.55f;
        public float AimFollowDistance = 2.2f;
        public float AimFieldOfView = 45f;
        /// <summary>普通镜头和瞄准镜头之间切换所需的时间，单位为秒；0 表示立即切换。</summary>
        public float AimTransitionSeconds = 0.18f;
        public float DefaultPitchDegrees = 15f;
        public float MinPitchDegrees = -20f;
        public float MaxPitchDegrees = 60f;
        public float LookSensitivity = 0.12f;
        public float NearClipPlane = 0.1f;
        public float FarClipPlane = 80f;
        public float ObstructionRadius = 0.2f;
        /// <summary>镜头被墙挡住时允许缩短到的最小跟随距离，单位为米。</summary>
        public float MinimumDistance = 0.5f;
        /// <summary>镜头沿前后、上下和左右方向跟随玩家的平滑时间，单位为秒；0 表示立即跟随。</summary>
        public Vector3 FollowDamping = new Vector3(0.1f, 0.12f, 0.12f);
        /// <summary>用于检查镜头是否被遮挡的物理层。</summary>
        public LayerMask ObstructionLayers = -1;
        /// <summary>镜头离开遮挡后恢复原距离所需的平滑时间，单位为秒。</summary>
        public float ObstructionRecoveryTime = 0.2f;
    }
}
