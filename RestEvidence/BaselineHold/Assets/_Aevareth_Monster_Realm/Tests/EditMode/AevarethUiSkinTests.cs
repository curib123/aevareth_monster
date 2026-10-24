using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Aevareth.UI;

namespace Aevareth.Tests
{
    public sealed class AevarethUiSkinTests
    {
        [Test]
        public void SkinLeavesDisabledCommandAndNavigationUntouched()
        {
            var root = new GameObject("Root", typeof(RectTransform));
            var theme = LoadTheme();
            try
            {
                var go = new GameObject("BattleCaptureButton", typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(root.transform);
                var button = go.GetComponent<Button>();
                var label = new GameObject("Label", typeof(RectTransform), typeof(Text));
                label.transform.SetParent(go.transform);
                label.GetComponent<Text>().text = "CAPTURE";
                button.targetGraphic = go.GetComponent<Image>();
                button.interactable = false;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                int commands = 0;
                button.onClick.AddListener(() => commands++);
                AevarethUiSkin.Apply(root.transform, theme);
                AevarethUiSkin.Apply(root.transform, theme);
                Assert.That(go.GetComponent<Image>().sprite, Is.SameAs(theme.FindSprite("button_secondary")));
                Assert.That(button.interactable, Is.False);
                Assert.That(button.navigation.mode, Is.EqualTo(Navigation.Mode.None));
                Assert.That(commands, Is.Zero);
                button.onClick.Invoke();
                Assert.That(commands, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase("Enemy Front Art")]
        [TestCase("Player Back Art")]
        [TestCase("World Map Environment")]
        [TestCase("Profile Character Portrait")]
        [TestCase("Lanternroot Landscape")]
        public void SkinNeverChangesProtectedArt(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var theme = LoadTheme();
            var texture = new Texture2D(2, 2);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * .5f);
            var image = go.GetComponent<Image>();
            image.sprite = sprite; image.color = Color.magenta;
            image.raycastTarget = false;
            try
            {
                AevarethUiSkin.Apply(go.transform, theme);
                Assert.That(image.sprite, Is.SameAs(sprite));
                Assert.That(image.color, Is.EqualTo(Color.magenta));
                Assert.That(image.raycastTarget, Is.False);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(sprite); Object.DestroyImmediate(texture); }
        }

        [TestCase("Fire", "skill_frame_fire")]
        [TestCase("Grass", "skill_frame_land")]
        [TestCase("Poison", "skill_frame_poison")]
        [TestCase("Psychic", "skill_frame_psychic")]
        public void ElementAssetKeyPreservesLegacyLandName(string element, string expected)
        {
            Assert.That(AevarethUiSkin.ElementFrameId(element), Is.EqualTo(expected));
        }

        [TestCase("FieldReturnToMapButton")]
        [TestCase("DialogueBackButton")]
        [TestCase("CollectionGameBackButton")]
        public void IconOnlyBackRetainsVisibleActionGlyph(string name)
        {
            var theme = LoadTheme();
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            try
            {
                var face = go.GetComponent<Image>();
                var button = go.GetComponent<Button>();
                button.targetGraphic = face;
                button.interactable = false;
                face.raycastTarget = true;
                AevarethUiSkin.Apply(go.transform, theme);
                Assert.That(face.sprite, Is.SameAs(theme.FindSprite("nav_back")));
                Assert.That(face.sprite, Is.Not.Null);
                Assert.That(face.type, Is.EqualTo(Image.Type.Simple));
                Assert.That(face.preserveAspect, Is.True);
                Assert.That(face.raycastTarget, Is.True);
                Assert.That(button.interactable, Is.False);
            }
            finally { Object.DestroyImmediate(go); }
        }

        private static AevarethUiTheme LoadTheme()
        {
            var theme = Resources.Load<AevarethUiTheme>(AevarethUiRuntime.ThemeResource);
            Assert.That(theme, Is.Not.Null, "The committed shared theme must import before skin acceptance.");
            Assert.That(theme.FindSprite("button_secondary"), Is.Not.Null);
            return theme;
        }

        [Test]
        public void FieldStopTemplateIsPreservedBeforeItsPresenterIsAdded()
        {
            var theme = LoadTheme();
            var go = new GameObject("FieldStop_Template", typeof(RectTransform), typeof(Button));
            var ring = new GameObject("Golden Field Landing", typeof(RectTransform), typeof(Image));
            ring.transform.SetParent(go.transform);
            var label = new GameObject("Label", typeof(RectTransform), typeof(Text));
            label.transform.SetParent(go.transform);
            var image = ring.GetComponent<Image>();
            var button = go.GetComponent<Button>();
            image.sprite = theme.FindSprite("state_focus");
            image.color = Color.cyan;
            image.type = Image.Type.Simple;
            button.targetGraphic = image;
            try
            {
                Assert.That(go.GetComponent<FieldNodeView>(), Is.Null);
                AevarethUiSkin.Apply(go.transform, theme);
                Assert.That(image.sprite, Is.SameAs(theme.FindSprite("state_focus")));
                Assert.That(image.color, Is.EqualTo(Color.cyan));
                Assert.That(image.type, Is.EqualTo(Image.Type.Simple));
                Assert.That(go.GetComponent<AevarethButtonFeedback>(), Is.Null);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
