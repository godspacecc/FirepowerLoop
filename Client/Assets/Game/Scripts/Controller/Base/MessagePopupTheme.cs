using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>消息弹窗样式，负责设置面板、输入框和文字的颜色。</summary>
    public static class MessagePopupTheme
    {
        /// <summary>消息面板颜色。</summary>
        public static readonly Color SurfaceRaised = Hex("#19252DF7");
        /// <summary>输入框颜色。</summary>
        public static readonly Color Field = Hex("#202D35FF");
        /// <summary>主要文字颜色。</summary>
        public static readonly Color TextPrimary = Hex("#F1F6F3FF");
        /// <summary>说明文字颜色。</summary>
        public static readonly Color TextSecondary = Hex("#B7C7C1FF");
        /// <summary>提示文字颜色。</summary>
        public static readonly Color TextMuted = Hex("#849791FF");

        /// <summary>为消息弹窗设置面板、输入框和文字颜色。</summary>
        public static void Apply(MessageUI message)
        {
            if (message == null)
            {
                return;
            }

            ApplySurfaces(message.gameObject);
            ApplyFields(message.gameObject);
            ApplyText(message.gameObject);
        }

        /// <summary>设置面板颜色。</summary>
        private static void ApplySurfaces(GameObject root)
        {
            foreach (Image image in root.GetComponentsInChildren<Image>(true))
            {
                if (image.GetComponent<Button>() != null ||
                    image.GetComponent<TMP_InputField>() != null ||
                    image.GetComponent<Slider>() != null ||
                    image.GetComponent<Toggle>() != null)
                {
                    continue;
                }

                string name = image.gameObject.name;
                if (name.IndexOf("Panel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Dialog", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    image.color = SurfaceRaised;
                }
            }
        }

        /// <summary>设置输入框颜色。</summary>
        private static void ApplyFields(GameObject root)
        {
            foreach (TMP_InputField field in root.GetComponentsInChildren<TMP_InputField>(true))
            {
                if (field.targetGraphic != null)
                {
                    field.targetGraphic.color = Field;
                }

                ColorBlock colors = field.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = Hex("#D8E8E3FF");
                colors.selectedColor = Hex("#C5E5DCFF");
                colors.pressedColor = Hex("#A8C9C0FF");
                colors.disabledColor = Hex("#68736FFF");
                colors.fadeDuration = 0.12f;
                field.colors = colors;
                field.selectionColor = Hex("#4FB8A780");
                field.caretColor = TextPrimary;
            }
        }

        /// <summary>按文字用途设置颜色。</summary>
        private static void ApplyText(GameObject root)
        {
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                string name = text.gameObject.name;
                if (name.IndexOf("Placeholder", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Hint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Status", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Version", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    text.color = TextMuted;
                }
                else if (name.IndexOf("Label", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         name.IndexOf("Desc", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    text.color = TextSecondary;
                }
                else
                {
                    text.color = TextPrimary;
                }
            }
        }

        /// <summary>将颜色代码转成 Unity 颜色。</summary>
        private static Color Hex(string value)
        {
            return ColorUtility.TryParseHtmlString(value, out Color color) ? color : Color.magenta;
        }
    }
}
