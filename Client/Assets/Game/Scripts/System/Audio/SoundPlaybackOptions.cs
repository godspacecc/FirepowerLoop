using UnityEngine;

namespace Game
{
    /// <summary>设置单次空间音效的音量、距离衰减和播放时限。</summary>
    public readonly struct SoundPlaybackOptions
    {
        public readonly float Gain, MinDistance, MaximumStartDelay;
        public SoundPlaybackOptions(float gain, float minDistance, float maximumStartDelay)
        {
            Gain = Mathf.Clamp01(gain);
            MinDistance = Mathf.Max(0f, minDistance);
            MaximumStartDelay = Mathf.Max(0f, maximumStartDelay);
        }
    }
}
