using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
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
