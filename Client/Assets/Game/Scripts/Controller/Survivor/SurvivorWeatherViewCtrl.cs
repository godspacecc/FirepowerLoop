using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>通过场地拥有的天气预制体呈现雨、预警和落雷。</summary>
    public sealed class SurvivorWeatherViewCtrl : MonoBehaviour
    {
        [SerializeField] private ParticleSystem rain;
        [SerializeField] private LineRenderer warning;
        [SerializeField] private LineRenderer bolt;
        [SerializeField] private Light lightning;
        [SerializeField] private MeshRenderer groundFog;
        private static readonly int FogStrengthId = Shader.PropertyToID("_FogStrength");
        private static readonly int FogTimeId = Shader.PropertyToID("_FogTime");
        private MaterialPropertyBlock fogProperties;
        private float fogStrength;
        private AudioSystem audioSystem;
        private AudioPlaybackHandle rainSound, thunderSound;
        private float rainLevel;
        private int reportedStrike;
        private float displayedRadius;

        /// <summary>核对正式预制体的序列化部件和材质。</summary>
        internal bool HasBindings => rain != null && warning != null && bolt != null && lightning != null &&
            GoodMaterial(rain.GetComponent<ParticleSystemRenderer>()) && GoodMaterial(warning) && GoodMaterial(bolt) &&
            GoodMaterial(groundFog);

        private static bool GoodMaterial(Renderer renderer) =>
            renderer != null && renderer.sharedMaterial != null && renderer.sharedMaterial.shader != null;

        /// <summary>用锁定坐标渲染落雷，天气表现与实战时钟一起暂停。</summary>
        internal void Render(SurvivorWeatherModel state, Vector2 player, float radius, double elapsed, float seconds)
        {
            bool foggy = state.Phase == SurvivorWeatherPhase.Fog;
            RenderFog(foggy, elapsed, seconds);
            var playerWorld = transform.TransformPoint(new Vector3(player.x, 0f, player.y));
            rain.transform.localPosition = new Vector3(player.x, 8f, player.y);
            float target = state.Phase == SurvivorWeatherPhase.Storm ? 1f :
                state.Phase == SurvivorWeatherPhase.Clear || foggy ? 0f : .38f;
            rainLevel = Mathf.MoveTowards(rainLevel, target, seconds * .5f);
            var emission = rain.emission;
            emission.rateOverTimeMultiplier = rainLevel * 260f;
            if (rainLevel > 0f)
            {
                if (!rain.isPlaying) rain.Play();
                audioSystem ??= Game.Interface.GetSystem<AudioSystem>();
                if (!audioSystem.IsSoundActive(rainSound))
                    rainSound = audioSystem.PlayLoopAt("SurvivorWeatherRain", playerWorld, 40f, 5,
                        new SoundPlaybackOptions(rainLevel * .42f, 9f, 0f));
                audioSystem.SetSoundPosition(rainSound, playerWorld);
                audioSystem.SetSoundGain(rainSound, rainLevel * .42f);
            }
            else if (rain.isPlaying)
            {
                rain.Stop();
                audioSystem?.Stop(rainSound);
                rainSound = AudioPlaybackHandle.Empty;
            }

            var strike = new Vector3(state.StrikeCenter.x, .1f, state.StrikeCenter.y);
            warning.enabled = state.StrikePending;
            if (warning.enabled)
            {
                warning.transform.localPosition = strike;
                if (!Mathf.Approximately(displayedRadius, radius))
                {
                    displayedRadius = radius;
                    for (int i = 0; i < warning.positionCount; i++)
                    {
                        float angle = i * (2f * Mathf.PI / warning.positionCount);
                        warning.SetPosition(i, new Vector3(Mathf.Cos(angle)*radius, 0f, Mathf.Sin(angle)*radius));
                    }
                }
            }

            float impactAge = (float)(elapsed - state.StrikeAt);
            bool impacted = !state.StrikePending && state.IssuedStrikes > 0 && impactAge >= 0f;
            bolt.enabled = impacted && impactAge < .15f;
            lightning.enabled = impacted && impactAge < .23f;
            bolt.transform.localPosition = strike;
            lightning.transform.localPosition = strike + new Vector3(0, 1.2f, 0);
            if (impacted && reportedStrike != state.IssuedStrikes)
            {
                reportedStrike = state.IssuedStrikes;
                audioSystem ??= Game.Interface.GetSystem<AudioSystem>();
                thunderSound = audioSystem.PlaySoundAt("SurvivorWeatherThunder", transform.TransformPoint(strike),
                    45f, 15, new SoundPlaybackOptions(.72f, 10f, .25f));
            }
        }

        /// <summary>用实战时间驱动低处雾带，深度测试保留单位和玩法提示的轮廓。</summary>
        private void RenderFog(bool visible, double elapsed, float seconds)
        {
            fogStrength = Mathf.MoveTowards(fogStrength, visible ? 1f : 0f, seconds * .25f);
            groundFog.enabled = fogStrength > 0f;
            if (!groundFog.enabled) return;
            fogProperties ??= new MaterialPropertyBlock();
            fogProperties.SetFloat(FogStrengthId, fogStrength);
            fogProperties.SetFloat(FogTimeId, (float)elapsed);
            groundFog.SetPropertyBlock(fogProperties);
        }

        /// <summary>暂停期间停止粒子推进和正在播放的天气声音。</summary>
        internal void Suspend()
        {
            if (rain.isPlaying) rain.Pause();
            audioSystem?.Stop(rainSound);
            audioSystem?.Stop(thunderSound);
            rainSound = thunderSound = AudioPlaybackHandle.Empty;
        }

        /// <summary>结算和场地释放时清除残留预警、雨和闪光。</summary>
        internal void Clear()
        {
            Suspend();
            rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            warning.enabled = bolt.enabled = lightning.enabled = false;
            groundFog.enabled = false;
            fogStrength = 0f;
            rainLevel = 0f;
            reportedStrike = 0;
        }
    }
}
