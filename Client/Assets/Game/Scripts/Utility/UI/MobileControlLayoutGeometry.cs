using UnityEngine;

namespace Game
{
    /// <summary>调整手机操作控件的显示位置，确保按钮和摇杆留在屏幕安全区域内。</summary>
    public static class MobileControlLayoutGeometry
    {
        /// <summary>根据保存的位置和缩放调整信息栏显示范围，不修改已保存设置。</summary>
        public static void RenderHud(RectTransform area, RectTransform target, MobileHudLayoutData data)
        {
            target.localScale = Vector3.one * data.Scale;
            var center = FitButton(area.rect.size, new MobileButtonLayoutData { X = data.X, Y = data.Y },
                target.rect.size * data.Scale);
            target.position = area.TransformPoint(area.rect.min + center) - target.TransformVector(target.rect.center);
        }

        /// <summary>在安全区域内寻找一个不遮挡其他控件的最近位置，只调整显示位置。</summary>
        public static Vector2 FitButton(Vector2 size, MobileButtonLayoutData data, Vector2 footprint, params Rect[] obstacles)
        {
            var half = footprint * .5f + Vector2.one * 8f;
            var min = Vector2.Min(half, size * .5f);
            var max = Vector2.Max(min, size - half);
            var desired = new Vector2(Mathf.Clamp(data.X * size.x, min.x, max.x), Mathf.Clamp(data.Y * size.y, min.y, max.y));
            bool Free(Vector2 point)
            {
                var rect = new Rect(point - half, half * 2f);
                foreach (var obstacle in obstacles) if (obstacle.width > 0 && obstacle.height > 0 && rect.Overlaps(obstacle)) return false;
                return true;
            }
            if (Free(desired)) return desired;
            var best = desired;
            var distance = float.PositiveInfinity;
            for (var x = 0; x <= 40; x++)
            for (var y = 0; y <= 30; y++)
            {
                var candidate = new Vector2(Mathf.Lerp(min.x, max.x, x / 40f), Mathf.Lerp(min.y, max.y, y / 30f));
                var d = (candidate - desired).sqrMagnitude;
                if (d < distance && Free(candidate)) { best = candidate; distance = d; }
            }
            return best;
        }

        /// <summary>按预制体中的按钮大小和父容器位置，计算按钮在安全区中的显示范围。</summary>
        public static void RenderButton(RectTransform area, RectTransform button, MobileButtonLayoutData data, params Rect[] obstacles)
        {
            var center = FitButton(area.rect.size, data, button.rect.size, obstacles);
            button.anchorMin = button.anchorMax = button.pivot = Vector2.one * .5f;
            button.position = area.TransformPoint(area.rect.min + center);
        }

        public const float StickSize = 180f;
        public const float Travel = 75f;

        /// <summary>调整移动摇杆的位置，避免触摸范围遮住固定按钮并保持在屏幕左侧。</summary>
        /// <returns>以安全区域左下角为原点的摇杆显示位置，不修改玩家保存的设置。</returns>
        public static Vector2 Fit(Vector2 size, MobileStickLayoutData data, params Rect[] obstacles)
        {
            var radius = (StickSize * 0.5f + Travel) * data.Scale;
            var min = new Vector2(radius, radius);
            var max = new Vector2(size.x - radius, Mathf.Min(size.y - radius, size.y * 0.45f));
            max.x = Mathf.Min(max.x, size.x * 0.48f - StickSize * data.Scale * 0.5f);
            max = Vector2.Max(min, max);
            var desired = new Vector2(Mathf.Clamp(data.X * size.x, min.x, max.x),
                Mathf.Clamp(data.Y * size.y, min.y, max.y));
            if (IsFree(desired, data.Scale, obstacles)) return desired;

            // 屏幕尺寸变化后重新调整控件显示位置，保留玩家保存的原始位置。
            var best = desired;
            var distance = float.PositiveInfinity;
            for (var x = 0; x <= 20; x++)
            for (var y = 0; y <= 20; y++)
            {
                var candidate = new Vector2(Mathf.Lerp(min.x, max.x, x / 20f), Mathf.Lerp(min.y, max.y, y / 20f));
                var d = (candidate - desired).sqrMagnitude;
                if (d < distance && IsFree(candidate, data.Scale, obstacles)) { best = candidate; distance = d; }
            }
            return best;
        }

        public static bool IsFree(Vector2 center, float scale, params Rect[] obstacles)
        {
            var diameter = StickSize * scale + 16f;
            var touch = new Rect(center - Vector2.one * diameter * 0.5f, Vector2.one * diameter);
            foreach (var obstacle in obstacles) if (touch.Overlaps(obstacle)) return false;
            return true;
        }

        /// <summary>读取控件在安全区中的显示边界。</summary>
        public static Rect Bounds(RectTransform area, RectTransform target)
        {
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            var a = (Vector2)area.InverseTransformPoint(corners[0]) - area.rect.min;
            var b = (Vector2)area.InverseTransformPoint(corners[2]) - area.rect.min;
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        public static void Render(RectTransform area, RectTransform wrapper, CanvasGroup opacity,
            MobileStickLayoutData data, params Rect[] obstacles)
        {
            var center = Fit(area.rect.size, data, obstacles);
            wrapper.anchorMin = wrapper.anchorMax = Vector2.zero;
            wrapper.pivot = Vector2.one * 0.5f;
            wrapper.anchoredPosition = center;
            wrapper.localScale = Vector3.one * data.Scale;
            opacity.alpha = data.Opacity;
        }
    }
}
