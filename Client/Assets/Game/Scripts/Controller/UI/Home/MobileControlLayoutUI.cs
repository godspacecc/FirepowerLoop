using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>手机操作布局界面，负责承载布局预览和编辑控件。</summary>
    public class MobileControlLayoutUI : BaseUI
    {
        public Button CancelButton;
        public Button CollapseToolbarButton;
        public RectTransform ControlSafeArea;
        public Button ExpandToolbarButton;
        public TextMeshProUGUI HintText;
        public RectTransform LayoutArea;
        public Button MoveButton;
        public MobileLayoutStickHandle MovePreview;
        public CanvasGroup MovePreviewOpacity;
        public Slider OpacitySlider;
        public TextMeshProUGUI OpacityValue;
        public MobileLayoutStickHandle PausePreview;
        public RectTransform PreviewViewport;
        public Button ResetButton;
        public Button SaveButton;
        public Slider SizeSlider;
        public TextMeshProUGUI SizeValue;
        public GameObject ToolbarRoot;
        public Button TrialButton;
        public TextMeshProUGUI TrialText;
    }
}
