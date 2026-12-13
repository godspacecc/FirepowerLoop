using UnityEngine;
using TMPro;
using UnityEngine.UI;
using UnityEngine.InputSystem.OnScreen;

namespace Game
{
    /// <summary>幸存者战斗界面，负责承载本局状态和操作信息。</summary>
    public class SurvivorHudUI : BaseUI
    {
        public Button BtnPause;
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
    }
}
