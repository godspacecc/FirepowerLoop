using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>显示据点防守建筑的生命快照，并让头顶血条面向镜头。</summary>
    public sealed class DefenseBuildingHealthView : MonoBehaviour
    {
        [SerializeField, Tooltip("建筑头顶的世界空间画布")]
        private Canvas healthCanvas;
        [SerializeField, Tooltip("显示建筑剩余生命的图像")]
        private Image fill;

        private float lastFill = -1f;

        internal bool IsConfigured => healthCanvas != null && healthCanvas.renderMode == RenderMode.WorldSpace &&
            fill != null && fill.transform.IsChildOf(healthCanvas.transform);

        /// <summary>根据建筑状态同步血条显示和剩余生命比例。</summary>
        internal void Sync(int health, int maxHealth, bool hasTakenDamage)
        {
            bool visible = health > 0 && maxHealth > 0 && hasTakenDamage;
            if (visible)
            {
                float ratio = Mathf.Clamp01((float)health / maxHealth);
                if (lastFill != ratio)
                {
                    HealthFillUtility.Apply(fill, ratio);
                    lastFill = ratio;
                }
            }
            if (healthCanvas.gameObject.activeSelf != visible)
                healthCanvas.gameObject.SetActive(visible);
        }

        /// <summary>在镜头移动后调整可见血条的朝向。</summary>
        internal void FaceCamera(Transform cameraTransform)
        {
            if (!healthCanvas.gameObject.activeSelf) return;
            var direction = transform.position - cameraTransform.position;
            if (direction.sqrMagnitude > 0.0001f)
                healthCanvas.transform.rotation = Quaternion.LookRotation(direction, cameraTransform.up);
        }
    }
}
