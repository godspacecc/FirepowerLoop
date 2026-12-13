using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>消息界面，负责承载消息正文和操作按钮。</summary>
    public sealed class MessageUI : BaseUI
    {
        public TMP_Text TitleText;
        public TMP_Text ContentText;
        public TMP_InputField InputField;
        public TMP_Text InputErrorText;
        public CustomListView ButtonRoot;
        public Button BackgroundButton;

        /// <summary>显示消息弹窗时应用统一颜色。</summary>
        private void Awake()
        {
            MessagePopupTheme.Apply(this);
        }
    }
}
