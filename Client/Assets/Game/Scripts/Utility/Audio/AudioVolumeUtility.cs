using UnityEngine;

namespace Game
{
    /// <summary>
    /// 计算播放音量，并将静音、主音量和分类音量设置合并后限制在有效范围内。
    /// </summary>
    public static class AudioVolumeUtility
    {
        public const float MutedDb = -80f;

        public static float LinearToDb(float value)
        {
            value = Mathf.Clamp01(value);
            return value <= 0f ? MutedDb : Mathf.Log10(value) * 20f;
        }
    }
}
