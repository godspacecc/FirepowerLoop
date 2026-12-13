using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>音频设置页面，负责承载音量和静音设置项。</summary>
    public class SettingAudioPageUI : BaseUI
    {
        public Slider MasterVolumeSlider;
        public TextMeshProUGUI MasterVolumeValue;
        public Slider MusicVolumeSlider;
        public TextMeshProUGUI MusicVolumeValue;
        public RectTransform MuteThumb;
        public Toggle MuteToggle;
        public Image MuteTrack;
        public Button ResetButton;
        public Slider SoundVolumeSlider;
        public TextMeshProUGUI SoundVolumeValue;
        public Button TestSoundButton;
    }
}
