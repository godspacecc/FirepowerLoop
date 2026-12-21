using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>根据生命比例设置生命条图像，不修改角色的实际生命值。</summary>
    public static class HealthFillUtility
    {
        /// <summary>更新生命条；图像没有 Sprite 时改用宽度裁切显示比例。</summary>
        public static void Apply(Image fillImage, float fillAmount)
        {
            if (fillImage == null) return;
            var clamped = Mathf.Clamp01(fillAmount);
            fillImage.fillAmount = clamped;
            if (fillImage.sprite != null) return;
            var rect = fillImage.rectTransform;
            rect.anchorMin = new Vector2(0f, rect.anchorMin.y);
            rect.anchorMax = new Vector2(clamped, rect.anchorMax.y);
            rect.offsetMin = new Vector2(0f, rect.offsetMin.y);
            rect.offsetMax = new Vector2(0f, rect.offsetMax.y);
        }
    }
}
