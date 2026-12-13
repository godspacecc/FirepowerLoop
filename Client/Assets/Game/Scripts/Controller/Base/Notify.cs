using System;
using System.Collections.Generic;

namespace Game
{
    /// <summary>界面提示工具，负责显示浮动提示和消息窗口。</summary>
    public static class Notify
    {
    /// <summary>显示已翻译的提示；指定去重标识后，同类提示在等待或显示期间只出现一次。</summary>
        /// <param name="tips">要显示的提示内容。</param>
        /// <param name="lifetimeSeconds">提示显示时长，单位为秒。</param>
        /// <param name="uniqueKey">可选的提示唯一标识。</param>
        /// <param name="replaceExisting">同一标识已有提示时是否替换。</param>
        public static void ShowFloatTips(string tips, float lifetimeSeconds = FloatUICtrl.DefaultTipLifetimeSeconds, string uniqueKey = null,
            bool replaceExisting = false)
        {
            if (string.IsNullOrWhiteSpace(tips))
            {
                return;
            }

            UIHelper.ShowUI<FloatUICtrl>().SetTips(tips, lifetimeSeconds, uniqueKey, replaceExisting);
        }

        /// <summary>显示带标题、正文和按钮的消息窗口。</summary>
        /// <param name="title">窗口标题。</param>
        /// <param name="content">窗口正文。</param>
        /// <param name="buttons">窗口按钮，可以为空。</param>
        /// <param name="closeOnBackground">点击窗口外区域时是否关闭窗口。</param>
        public static void ShowMessage(
            string title,
            string content,
            List<MessageButtonConfig> buttons = null,
            bool closeOnBackground = false)
        {
            UIHelper.ShowUI<MessageUICtrl>().SetConfig(new MessageConfig
            {
                Title = title,
                Content = content,
                Buttons = buttons,
                CloseOnBackground = closeOnBackground
            });
        }

        public static void ShowInput(
            string title,
            string defaultText,
            int characterLimit,
            Func<string, string> validateAndSubmit)
        {
            UIHelper.ShowUI<MessageUICtrl>().SetConfig(new MessageConfig
            {
                Title = title,
                ShowInput = true,
                InputDefaultText = defaultText,
                InputCharacterLimit = characterLimit,
                InputSubmit = validateAndSubmit,
                CloseOnBackground = false,
                Buttons = new List<MessageButtonConfig>
                {
                    new MessageButtonConfig
                    {
                        ButtonText = Texts.CommonConfirm,
                        Role = MessageButtonRole.Confirm
                    },
                    new MessageButtonConfig
                    {
                        ButtonText = Texts.CommonCancel,
                        Role = MessageButtonRole.Cancel
                    }
                }
            });
        }
    }

    /// <summary>消息窗口按钮的用途。</summary>
    public enum MessageButtonRole
    {
        /// <summary>普通按钮。</summary>
        Default,
        /// <summary>确认操作的按钮。</summary>
        Confirm,
        /// <summary>取消操作的按钮。</summary>
        Cancel
    }

    /// <summary>消息按钮设置，负责保存按钮文案、用途和点击操作。</summary>
    public sealed class MessageButtonConfig
    {
        /// <summary>按钮上显示的文案。</summary>
        public string ButtonText;
        /// <summary>按钮的用途。</summary>
        public MessageButtonRole Role;
        /// <summary>点击按钮时执行的操作。</summary>
        public Action OnClick;
        /// <summary>按钮当前是否可点击。</summary>
        public bool Interactable = true;
    }

    /// <summary>消息窗口设置，负责保存标题、正文和按钮列表。</summary>
    public sealed class MessageConfig
    {
        public string Title;
        public string Content;
        public List<MessageButtonConfig> Buttons;
        public bool CloseOnBackground;
        public bool ShowInput;
        public string InputDefaultText;
        public int InputCharacterLimit;
        // 返回值必须是已本地化、可直接展示给玩家的校验消息；空字符串表示提交成功。
        public Func<string, string> InputSubmit;
    }
}
