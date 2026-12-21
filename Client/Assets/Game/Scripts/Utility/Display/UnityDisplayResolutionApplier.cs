using UnityEngine;

namespace Game
{
    /// <summary>
    /// 把保存的分辨率和显示模式设置应用到 Unity 屏幕。
    /// </summary>
    public sealed class UnityDisplayResolutionApplier : IDisplayResolutionApplier
    {
        public void Apply(DisplayResolutionPreset preset, FullScreenMode windowMode)
        {
            if (preset == null || !ShouldApplyForPlatform(Application.platform))
            {
                return;
            }

            var sanitizedMode = DisplaySettingsModel.SanitizeWindowMode(windowMode);
            var desktop = Screen.currentResolution;
            var resolved = ResolveSize(preset, sanitizedMode, desktop.width, desktop.height);
            Screen.SetResolution(resolved.x, resolved.y, sanitizedMode);
        }

        /// <summary>手机使用设备横屏分辨率，不读取电脑窗口的分辨率设置。</summary>
        internal static bool ShouldApplyForPlatform(RuntimePlatform platform)
        {
            return platform != RuntimePlatform.Android;
        }

        internal static Vector2Int ResolveSize(
            DisplayResolutionPreset preset,
            FullScreenMode windowMode,
            int desktopWidth,
            int desktopHeight)
        {
            var sanitizedMode = DisplaySettingsModel.SanitizeWindowMode(windowMode);
            if (sanitizedMode == FullScreenMode.FullScreenWindow &&
                desktopWidth > 0 &&
                desktopHeight > 0)
            {
                return new Vector2Int(desktopWidth, desktopHeight);
            }

            return new Vector2Int(preset.Width, preset.Height);
        }
    }
}
