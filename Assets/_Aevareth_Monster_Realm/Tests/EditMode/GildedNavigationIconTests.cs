using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class GildedNavigationIconTests
    {
        private SceneSetup[] _previous;

        [SetUp] public void SetUp() => _previous = EditorSceneManager.GetSceneManagerSetup();
        [TearDown] public void TearDown()
        {
            if (_previous.Any(s => s.isLoaded && s.isActive)) EditorSceneManager.RestoreSceneManagerSetup(_previous);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [TestCase("Home/Home.unity")]
        [TestCase("World Map/World Map.unity")]
        public void GildedDocksShowCenteredIconsWithoutVisibleCaptions(string scenePath)
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/" + scenePath);
            var docks = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CelestialNavigation>(true))
                .Where(dock => new SerializedObject(dock).FindProperty("_gilded").boolValue).ToArray();
            Assert.That(docks, Is.Not.Empty);
            foreach (var dock in docks)
            {
                var fields = new SerializedObject(dock);
                var buttons = fields.FindProperty("_buttons");
                var labels = fields.FindProperty("_labels");
                var icons = fields.FindProperty("_icons");
                Assert.That(buttons.arraySize, Is.EqualTo(3), dock.name);
                Assert.That(labels.arraySize, Is.EqualTo(3), dock.name);
                Assert.That(icons.arraySize, Is.EqualTo(3), dock.name);
                for (int i = 0; i < 3; i++)
                {
                    var button = buttons.GetArrayElementAtIndex(i).objectReferenceValue as Button;
                    var label = labels.GetArrayElementAtIndex(i).objectReferenceValue as Text;
                    var icon = icons.GetArrayElementAtIndex(i).objectReferenceValue as Image;
                    Assert.That(button, Is.Not.Null, dock.name);
                    Assert.That(label, Is.Not.Null, dock.name);
                    Assert.That(label.enabled, Is.False, dock.name);
                    Assert.That(icon, Is.Not.Null, dock.name);
                    Assert.That(icon.enabled, Is.True, dock.name);
                    var medallion = (RectTransform)icon.transform.parent;
                    Assert.That((medallion.anchorMin.y + medallion.anchorMax.y) * .5f, Is.EqualTo(.5f).Within(.001f), dock.name);
                }
            }
        }
    }
}
