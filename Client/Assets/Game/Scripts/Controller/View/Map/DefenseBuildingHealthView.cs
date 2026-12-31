using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>使用建筑头顶画布显示施工进度或剩余生命。</summary>
    public sealed class DefenseBuildingHealthView : MonoBehaviour
    {
        [SerializeField, Tooltip("建筑头顶的世界空间画布")]
        private Canvas healthCanvas;
        [SerializeField, Tooltip("显示建筑剩余生命的图像")]
        private Image fill;
        [SerializeField, Tooltip("仅施工时显示的进度条底槽")]
        private Image constructionTrack;

        /// <summary>施工填充颜色，与完工后的血条区分。</summary>
        private static readonly Color ConstructionColor = new(.51f, .86f, .77f);
        /// <summary>保留 Prefab 的血条布局与颜色，用于施工结束时恢复。</summary>
        private Vector3 healthPosition;
        private Vector3 healthScale;
        private Color healthColor;
        private bool showingConstruction;
        private float lastFill = -1f;

        internal bool IsConfigured => healthCanvas != null && healthCanvas.renderMode == RenderMode.WorldSpace &&
            fill != null && fill.transform.IsChildOf(healthCanvas.transform);

        /// <summary>根据建筑状态同步血条显示和剩余生命比例。</summary>
        internal void Sync(int health, int maxHealth, bool hasTakenDamage)
        {
            if (showingConstruction)
            {
                showingConstruction = false;
                transform.localPosition = healthPosition;
                transform.localScale = healthScale;
                fill.color = healthColor;
                if (constructionTrack != null) constructionTrack.gameObject.SetActive(false);
            }
            bool visible = health > 0 && maxHealth > 0 && hasTakenDamage;
            SyncBar(visible ? Mathf.Clamp01((float)health / maxHealth) : 0f, visible);
        }

        /// <summary>进度条跟随施工屋顶，并抵消施工缩放以保持可读。</summary>
        internal void SyncConstruction(float progress, float roofY, float heightRatio)
        {
            if (!showingConstruction)
            {
                showingConstruction = true;
                healthPosition = transform.localPosition;
                healthScale = transform.localScale;
                healthColor = fill.color;
                fill.color = ConstructionColor;
                // 兼容尚未更新到带底槽的已发布建筑 Prefab。
                if (constructionTrack != null) constructionTrack.gameObject.SetActive(true);
            }
            var position = healthPosition;
            position.y = roofY + .24f / transform.parent.localScale.y;
            transform.localPosition = position;
            var scale = healthScale;
            scale.y /= heightRatio;
            transform.localScale = scale;
            SyncBar(progress, true);
        }

        /// <summary>按当前模式的比例更新填充和可见性。</summary>
        private void SyncBar(float ratio, bool visible)
        {
            if (visible && lastFill != ratio)
            {
                HealthFillUtility.Apply(fill, ratio);
                lastFill = ratio;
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
