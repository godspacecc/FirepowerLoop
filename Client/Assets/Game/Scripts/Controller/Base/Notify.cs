using System;
using System.Collections.Generic;

namespace Game
{
    /// <summary>界面提示工具，负责显示浮动提示和消息窗口。</summary>
    public static class Notify
    {
        /// <summary>提交已本地化提示；指定稳定身份时，同类等待或显示中的提示最多一条，普通提示保持原行为。</summary>
        public static void ShowFloatTips(string tips, float lifetimeSeconds = FloatUICtrl.DefaultTipLifetimeSeconds, string uniqueKey = null,
            bool replaceExisting = false)
        {
            if (string.IsNullOrWhiteSpace(tips))
            {
                return;
            }

            UIHelper.ShowUI<FloatUICtrl>().SetTips(tips, lifetimeSeconds, uniqueKey, replaceExisting);
        }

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

    public enum MessageButtonRole
    {
        Default,
        Confirm,
        Cancel
    }

    /// <summary>消息按钮设置，负责保存按钮文案、用途和点击操作。</summary>
    public sealed class MessageButtonConfig
    {
        public string ButtonText;
    /// <summary>消息窗口按钮的用途。</summary>
        public MessageButtonRole Role;
        public Action OnClick;
        /// <summary>普通按钮。</summary>
        public bool Interactable = true;
        /// <summary>确认操作的按钮。</summary>
    }
        /// <summary>取消操作的按钮。</summary>

    /// <summary>消息窗口设置，负责保存标题、正文和按钮列表。</summary>
    public sealed class MessageConfig
    {
    /// <summary>消息窗口中一个按钮的文案和操作。</summary>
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
