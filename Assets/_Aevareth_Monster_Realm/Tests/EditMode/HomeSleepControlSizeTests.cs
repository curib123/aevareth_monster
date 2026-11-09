using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The Home Sleep/Wake control is large enough to see and to tap on a phone (saved scene inspection).</summary>
    public sealed class HomeSleepControlSizeTests
    {
        private UnityEditor.SceneManagement.SceneSetup[] _previous;

        [SetUp] public void SetUp() => _previous = EditorSceneManager.GetSceneManagerSetup();

        [TearDown] public void TearDown()
        {
            if (_previous.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path))) EditorSceneManager.RestoreSceneManagerSetup(_previous);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }

        [Test] public void SleepControlIsLargeEnoughToReadAndTapAndStaysInsideTheHub()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity");
            var hub = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HomeHubScreen>(true)).Single();
            var fields = new SerializedObject(hub);
            var button = (Button)fields.FindProperty("_sleepButton").objectReferenceValue;
            var label = (Text)fields.FindProperty("_sleepAction").objectReferenceValue;
            var rect = (RectTransform)button.transform;
            // 1080 px reference width: 48 dp is about 144 px, so the whole control is well above a comfortable target.
            Assert.That(rect.rect.width, Is.GreaterThanOrEqualTo(220f), "tap target width");
            Assert.That(rect.rect.height, Is.GreaterThanOrEqualTo(220f), "tap target height");
            var icon = button.transform.Find("Sleep Icon").GetComponent<Image>();
            Assert.That(icon.rectTransform.rect.height, Is.GreaterThanOrEqualTo(150f), "The artwork is large enough to see.");
            Assert.That(icon.rectTransform.rect.width, Is.GreaterThanOrEqualTo(190f));
            Assert.That(icon.sprite.name, Is.EqualTo("nav_art_sleep"), "The existing artwork is kept.");
            Assert.That(label.fontSize, Is.GreaterThanOrEqualTo(36));
            Assert.That(icon.raycastTarget && button.targetGraphic.raycastTarget, Is.True, "The whole control, artwork included, is tappable.");
            Assert.That(button.transform.Find("Sleep Glyph").GetComponent<Text>().enabled, Is.False);
            var container = (RectTransform)((RectTransform)hub.transform).Find("Hub Safe Area/Home Hub");
            float right = container.rect.xMax + rect.anchoredPosition.x + rect.rect.width * .5f;
            Assert.That(right, Is.LessThanOrEqualTo(container.rect.xMax - 16f), "A margin remains at the screen edge.");
            Assert.That(rect.rect.width * 2f, Is.LessThan(container.rect.width), "The control never dominates the screen.");
        }
    }
}
