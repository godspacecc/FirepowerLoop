using UnityEngine;
using UnityEngine.Audio;

namespace Game
{
    /// <summary>音频根节点绑定，负责关联场景中的音乐和音效组件。</summary>
    public sealed class AudioRootBindings : MonoBehaviour
    {
        public AudioMixer Mixer;
        public AudioMixerGroup MusicGroup;
        public AudioMixerGroup SoundGroup;
        public AudioSource MusicSourceA;
        public AudioSource MusicSourceB;
        public Transform SoundPoolRoot;
        public Transform PlayingSoundRoot;

        public bool IsValid => Mixer != null && MusicGroup != null && SoundGroup != null &&
            MusicSourceA != null && MusicSourceB != null && MusicSourceA != MusicSourceB &&
            SoundPoolRoot != null && PlayingSoundRoot != null;
    }
}
