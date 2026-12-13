using UnityEngine;

namespace Game
{
    /// <summary>街机得分提示框，负责显示飞向玩家的得分提示。</summary>
    public class ArcadeScoreFlightBoxUI : BaseBoxUI
    {
        public RectTransform Motion;
        public CanvasGroup Opacity;
    }
}
