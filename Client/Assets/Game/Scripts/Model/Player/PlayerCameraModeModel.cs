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
        /// <summary>当前镜头模式；进入新地图时会按普通或街机玩法设置默认视角。</summary>
        public PlayerCameraMode Mode { get; internal set; } = PlayerCameraMode.Shoulder;
        /// <summary>越肩和第一人称共用的水平视角，单位为度，只在本次运行中保留。</summary>
        public float ShoulderYawDegrees { get; internal set; }
        public float ShoulderPitchDegrees { get; internal set; } = 15f;
        /// <summary>玩家是否正按住右键瞄准；切换地图或无法操作时会清除。</summary>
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
