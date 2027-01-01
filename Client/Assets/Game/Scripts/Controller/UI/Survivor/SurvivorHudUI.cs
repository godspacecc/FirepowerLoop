using UnityEngine;
using TMPro;
using UnityEngine.UI;
using UnityEngine.InputSystem.OnScreen;

namespace Game
{
    public class SurvivorHudUI : BaseUI
    {
        public Button BtnPause;
        public Button BtnReload;
        public Slider ExperienceBar;
        public Slider HealthBar;
        public TextMeshProUGUI HealthText;
        public RectTransform JoystickLayoutArea;
        public OnScreenStick MoveJoystick;
        public GameObject MoveJoystickRoot;
        public CanvasGroup MoveOpacity;
        public TextMeshProUGUI ScoreText;
        public TextMeshProUGUI TimeText;
        public CustomListView WeaponSlots;
        public TextMeshProUGUI ClockText;
        public CustomListView GoldFlightList;
        public SurvivorHurtEdgeView HurtEdges;
        public TextMeshProUGUI WeatherForecastText;
        public Slider DefenseHealthBar;
        public TextMeshProUGUI DefenseHealthText;
    }
}
