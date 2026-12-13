using QFramework;

namespace Game
{
    /// <summary>玩家当前使用的相机视角。</summary>
    public enum PlayerCameraMode
    {
        /// <summary>从上方俯看战场。</summary>
        TopDown,
        /// <summary>越肩第三人称镜头；瞄准时采用更明显的肩侧构图。</summary>
        Shoulder,
        /// <summary>眼睛高度的试用镜头；沿用越肩输入，隐藏本机角色表现。</summary>
        FirstPerson
    }

    /// <summary>玩家相机模式模型，负责保存当前进程中的相机模式。</summary>
    public sealed class PlayerCameraModeModel : AbstractModel
    {
        /// <summary>当前镜头模式；新地图首次绑定时由 System 应用普通第三人称或街机俯视规则。</summary>
        public PlayerCameraMode Mode { get; internal set; } = PlayerCameraMode.Shoulder;
        /// <summary>越肩与第一人称共用的水平视线角，单位度；仅当前进程有效。</summary>
        public float ShoulderYawDegrees { get; internal set; }
        public float ShoulderPitchDegrees { get; internal set; } = 15f;
        /// <summary>本次有效右键按压的越肩瞄准状态；由相机 System 裁决，切图和失去输入资格即清除。</summary>
        public bool IsShoulderAiming { get; internal set; }

        protected override void OnInit()
        {
            Mode = PlayerCameraMode.Shoulder;
            ShoulderYawDegrees = 0f;
            ShoulderPitchDegrees = 15f;
            IsShoulderAiming = false;
        }
    }
}
