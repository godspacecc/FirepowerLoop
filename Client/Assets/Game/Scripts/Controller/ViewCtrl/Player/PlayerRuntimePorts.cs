using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// 暴露玩家移动、朝向和战斗反馈能力，隐藏具体 PlayerView。
    /// </summary>
    public interface ICharacterMotorPort
    {
        int UnitId { get; }
        long MapInstanceId { get; }
        bool IsValid { get; }
        bool IsEnabled { get; }
        Vector3 Position { get; }
        Quaternion Rotation { get; }
        float MovementYawDegrees { get; }
        bool IsGrounded { get; }
        void Move(Vector3 motion);
        /// <summary>显示玩家当前在水中或陆地的状态；没有骨骼的角色可以不实现。</summary>
        void SetSwimmingPresentation(bool value) { }
        /// <summary>切换区域时直接更新玩家位置，不播放跨场地移动。</summary>
        void SetArcadeRegionPosition(Vector3 position) => Move(position - Position);
        void RotateTowards(Quaternion rotation, float maxDegreesDelta);
        void FaceDirection(Vector3 direction);
        void SetVisible(bool visible) { }
        /// <summary>切换玩家存活表现；死亡不会隐藏 Humanoid，以便播放死亡动画。</summary>
        void SetAlivePresentation(bool alive) { SetVisible(alive); }
        /// <summary>首次同步只建立当前姿态，不补播加载前的死亡反馈。</summary>
        void SetAlivePresentation(bool alive,bool playTransition) => SetAlivePresentation(alive);
        /// <summary>切换街机武器纯表现；空值或未知 ID 表示隐藏街机专用模型。</summary>
        void SetArcadeWeaponPresentation(string weaponId) { }
        /// <summary>使用配置资源名、枪口火光开关和发射点位置切换街机武器纯表现。</summary>
        void SetArcadeWeaponPresentation(string visualResourceName, bool muzzleFlash,
            Vector3 projectileFirePointLocalPosition) => SetArcadeWeaponPresentation(visualResourceName);
        /// <summary>配置携带稳定武器 ID 时，正式玩家可使用五角色共享的模型与动作目录。</summary>
        void SetArcadeWeaponPresentation(ArcadeWeaponDefinition weapon) =>
            SetArcadeWeaponPresentation(weapon.HeldVisualResourceName, weapon.MuzzleFlash,
                weapon.ProjectileFirePointLocalPosition);
        /// <summary>切换街机专用单位识别表现；不改变玩家碰撞、生命或移动状态。</summary>
        void SetArcadePresentationActive(bool active) { }
        /// <summary>同步实际有效保护的纯视觉状态，不改变保护时长或受伤规则。</summary>
        void SetArcadeProtectionActive(bool active) { }
        /// <summary>显示玩家被牛撞后的姿势；位置和控制禁用时间由游戏规则管理。</summary>
        void SetHerdImpact(FirepowerLoop.Arcade.ArcadeHerdImpactState state,Vector3 direction) { }
        void SetTiliRing(float current, float maximum, bool isSprinting, bool exhausted);
        void ShowActionProgress(float progress01, string iconAddress)
        {
        }
        void HideActionProgress()
        {
        }
        /// <summary>设置玩家头顶的弹药显示。</summary>
        void SetAmmoHud(bool visible,int current,int capacity) { }
        bool TryGetProjectileOrigin(Vector3 direction, out Vector3 origin);
        void FaceWorldHud(Vector3 cameraPosition, Vector3 cameraUp);
        void PlayAttackFeedback();
        void PlayWeaponSwingFeedback();
        /// <summary>单人街机的实际攻击间隔（秒），仅控制挥刀播放；其他实现保留原始反馈。</summary>
        void PlayWeaponSwingFeedback(float attackIntervalSeconds) => PlayWeaponSwingFeedback();
        /// <summary>在当前空手站姿或移动上叠加一次出拳。</summary>
        void PlayDefenseFistPunch(float attackIntervalSeconds) { }
        /// <summary>执行已由武器系统接受的连招段；段号从零开始，时长单位为秒。</summary>
        void PlayMeleeComboStage(int stage, float durationSeconds) => PlayWeaponSwingFeedback(durationSeconds);
        /// <summary>连招结束或被打断时清除挥刀动作，不改变攻击冷却或命中结果。</summary>
        void StopMeleeCombo() { }
        void PlayProjectileFireFeedback()
        {
            PlayBowFireFeedback();
        }

        void PlayBowFireFeedback()
        {
        }

        void PlayHurtFeedback();
        /// <summary>幸存者采用版局部受击，不参与移动与生命规则。</summary>
        void SetSurvivorHitFeedbackActive(bool active) { }
        void PlaySurvivorHurtFeedback(Vector3 push) { }
        /// <summary>显示玩家受到的伤害数值；不改变生命状态。</summary>
        void ShowDamage(int damage) { }
        void TickCombatFeedback(float deltaTime);
    }

    /// <summary>提供打开或关闭本机玩家手电筒的能力，不暴露具体灯光或角色对象。</summary>
    public interface IPlayerFlashlightPort
    {
        bool IsValid { get; }
        void SetActive(bool active);
        void SetWorldDirection(Vector3 direction);
    }

    /// <summary>
    /// 暴露玩家相机更新和只读姿态查询能力，隐藏具体相机控制器。
    /// </summary>
    public interface IPlayerCameraPort
    {
        /// <summary>对话期间临时隐藏本机角色、装备和头顶界面；结束后恢复，不改变碰撞或镜头模式。</summary>
        void SetDialoguePresentationHidden(bool hidden) { }
        /// <summary>设置或清除对话镜头的注视点；不支持对话镜头时会拒绝设置。</summary>
        bool TrySetDialogueFocus(Vector3? npcPosition) => !npcPosition.HasValue;
        /// <summary>设置临时越肩瞄准；较旧的角色接口只支持清除该状态。</summary>
        bool TrySetShoulderAim(bool aiming) => !aiming;
        bool IsValid { get; }
        float TopDownYawDegrees => 0f;
        void SetArcadeMode(bool enabled) { }
        void ApplyProfile();
        void LateUpdate();
        bool TryGetCameraPose(out Vector3 position, out Vector3 up);
        bool SupportsMode(PlayerCameraMode mode, out string error)
        {
            if (mode == PlayerCameraMode.TopDown)
            {
                error = null;
                return true;
            }

            error = "相机端口不支持越肩模式";
            return false;
        }

        void ApplyMode(PlayerCameraMode mode, float shoulderYawDegrees, float shoulderPitchDegrees)
        {
            if (mode == PlayerCameraMode.TopDown) ApplyProfile();
        }

        void LateUpdate(PlayerCameraMode mode, float shoulderYawDegrees, float shoulderPitchDegrees)
        {
            LateUpdate();
        }

        bool TryGetScreenPointRay(Vector2 screenPosition, out Ray ray)
        {
            ray = default;
            return false;
        }

        bool TryGetViewportCenterRay(out Ray ray)
        {
            ray = default;
            return false;
        }
    }

    /// <summary>
    /// 保存当前玩家的位置、朝向和地图编号，供系统读取，不依赖玩家控制器类型。
    /// </summary>
    public readonly struct PlayerPoseSnapshot
    {
        public PlayerPoseSnapshot(
            int unitId,
            long mapInstanceId,
            Vector3 position,
            Quaternion rotation,
            bool isActive)
        {
            UnitId = unitId;
            MapInstanceId = mapInstanceId;
            Position = position;
            Rotation = rotation;
            IsActive = isActive;
        }

        public int UnitId { get; }
        public long MapInstanceId { get; }
        public Vector3 Position { get; }
        public Quaternion Rotation { get; }
        public bool IsActive { get; }
    }

    /// <summary>当前玩家在地图中的只读位置、朝向和状态副本。</summary>
    public readonly struct PlayerMapLocalPoseSnapshot
    {
        public PlayerMapLocalPoseSnapshot(int unitId, long mapInstanceId, Vector3 localPosition, float localYawDegrees, bool isActive)
        {
            UnitId = unitId;
            MapInstanceId = mapInstanceId;
            LocalPosition = localPosition;
            LocalYawDegrees = localYawDegrees;
            IsActive = isActive;
        }

        public int UnitId { get; }
        public long MapInstanceId { get; }
        public Vector3 LocalPosition { get; }
        public float LocalYawDegrees { get; }
        public bool IsActive { get; }
    }

    public interface IPlayerRuntimePortProvider : IUtility
    {
        bool TryGetMotorPort(int unitId, long mapInstanceId, out ICharacterMotorPort port);
        bool TryGetCameraPort(int unitId, long mapInstanceId, out IPlayerCameraPort port);
        bool TryGetFlashlightPort(int unitId, long mapInstanceId, out IPlayerFlashlightPort port)
        {
            port = null;
            return false;
        }
        bool IsPlayerCollider(int unitId, long mapInstanceId, Collider collider);
        bool TryGetCurrentPlayerPose(out PlayerPoseSnapshot snapshot, out string error)
        {
            snapshot = default;
            error = "当前玩家姿态不可用";
            return false;
        }

        bool TryGetCurrentPlayerMapLocalPose(out PlayerMapLocalPoseSnapshot snapshot, out string error)
        {
            snapshot = default;
            error = "当前玩家地图本地姿态不可用";
            return false;
        }
    }
}
