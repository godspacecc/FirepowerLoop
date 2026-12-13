using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Tests
{
    public sealed class MessagePopupThemeTests
    {
        [Test]
        public void ApplyStylesMessagePanelInputAndText()
        {
            var root = PrefabUtility.LoadPrefabContents("Assets/Game/Prefabs/UI/Notify/Message.prefab");
            try
            {
                var message = root.GetComponent<MessageUI>();
                var panel = root.transform.Find("Panel").GetComponent<Image>();
                var placeholder = message.InputField.placeholder as TMP_Text;

                MessagePopupTheme.Apply(message);

                Assert.That(panel.color, Is.EqualTo(MessagePopupTheme.SurfaceRaised));
                Assert.That(message.InputField.targetGraphic.color, Is.EqualTo(MessagePopupTheme.Field));
                Assert.That(message.InputField.caretColor, Is.EqualTo(MessagePopupTheme.TextPrimary));
                Assert.That(message.TitleText.color, Is.EqualTo(MessagePopupTheme.TextPrimary));
                Assert.That(message.ContentText.color, Is.EqualTo(MessagePopupTheme.TextPrimary));
                Assert.That(placeholder.color, Is.EqualTo(MessagePopupTheme.TextMuted));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [Test]
        public void ApplyPreservesMessageBackgroundButtonAppearanceAndInteraction()
        {
            var root = PrefabUtility.LoadPrefabContents("Assets/Game/Prefabs/UI/Notify/Message.prefab");
            try
            {
                var message = root.GetComponent<MessageUI>();
                var background = message.BackgroundButton;
                Assert.That(background, Is.Not.Null, "正式消息 Prefab 必须绑定背景取消按钮。");
                var image = background.targetGraphic as Image;
                Assert.That(image, Is.Not.Null);
                var expectedColor = image.color;
                var expectedStates = background.colors;
                Assert.That(expectedColor, Is.EqualTo(new Color(0f, 0f, 0f, 0.15f)));

                MessagePopupTheme.Apply(message);
                MessagePopupTheme.Apply(message);

                Assert.That(image.color, Is.EqualTo(expectedColor), "消息背景的颜色由 Prefab 保留。");
                Assert.That(background.colors, Is.EqualTo(expectedStates), "消息背景的点击颜色由 Prefab 保留。");
                Assert.That(image.raycastTarget, Is.True);
                Assert.That(background.interactable, Is.True);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
