using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class NavigationArtworkTests
    {
        [TestCase("Home/Home.unity")]
        [TestCase("World Map/World Map.unity")]
        public void SavedNavigationAndSettingsUseFantasyIconsWithoutCircleLayers(string path)
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/" + path);
            try
            {
                var roots = scene.GetRootGameObjects();
                var docks = roots.SelectMany(root => root.GetComponentsInChildren<CelestialNavigation>(true)).ToArray();
                Assert.That(docks, Is.Not.Empty);
                string[] names = { "nav_art_home", "nav_art_adventure", "nav_art_codex" };
                foreach (var dock in docks)
                {
                    var icons = new SerializedObject(dock).FindProperty("_icons");
                    Assert.That(icons.arraySize, Is.EqualTo(3));
                    for (int i = 0; i < 3; i++)
                    {
                        var icon = icons.GetArrayElementAtIndex(i).objectReferenceValue as Image;
                        Assert.That(icon.sprite.name, Is.EqualTo(names[i]));
                        var circle = icon.transform.parent.GetComponent<Image>();
                        Assert.That(circle == null || !circle.enabled, Is.True);
                        Assert.That(icon.color, Is.EqualTo(Color.white));
                    }
                }
                foreach (var header in roots.SelectMany(root => root.GetComponentsInChildren<CelestialHeader>(true)))
                {
                    var button = (Button)new SerializedObject(header).FindProperty("_settingsButton").objectReferenceValue;
                    Assert.That(button.GetComponentsInChildren<Image>(true).Any(image => image.sprite != null && image.sprite.name == "nav_art_settings"), Is.True);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void SharedCommerceAndCourseNavigationHaveNoCircleArtwork()
        {
            var shell = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/UI/CommerceShell.prefab");
            var circles = shell.GetComponentsInChildren<Image>(true).Where(image => image.name == "Destination Medallion").ToArray();
            Assert.That(circles, Has.Length.EqualTo(3));
            foreach (var circle in circles)
                Assert.That(circle.enabled, Is.False);
            var dock = shell.transform.Find("Commerce Portrait/Shared Three Destination Dock");
            string[] destinations = { "Home", "Adventure", "Codex" };
            string[] expected = { "nav_art_home", "nav_art_adventure", "nav_art_codex" };
            for (int i = 0; i < destinations.Length; i++)
                Assert.That(dock.Find("Commerce Dock " + destinations[i] + "/Destination Icon").GetComponent<Image>().sprite.name, Is.EqualTo(expected[i]));
            Assert.That(shell.GetComponentsInChildren<Image>(true).Any(image => image.sprite != null && image.sprite.name == "nav_art_settings"), Is.True);
            var course = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var view = new SerializedObject(course.GetComponent<PlatformerAdventureView>());
            string[] fields = { "_homeButton", "_worldsButton", "_codexButton" };
            for (int i = 0; i < fields.Length; i++)
            {
                var button = (Button)view.FindProperty(fields[i]).objectReferenceValue;
                Assert.That(button, Is.Not.Null);
                var hitTarget = button.GetComponent<Image>();
                Assert.That(hitTarget.sprite, Is.Null);
                Assert.That(hitTarget.color.a, Is.Zero);
                Assert.That(hitTarget.raycastTarget, Is.True);
                var icon = button.transform.Find("Icon").GetComponent<Image>();
                Assert.That(icon.sprite.name, Is.EqualTo(expected[i]));
                Assert.That(icon.raycastTarget, Is.False);
                Assert.That(button.targetGraphic, Is.SameAs(hitTarget));
            }
        }

        [Test]
        public void HomeRewardsIconIsDistinctFromCurrencyArtwork()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity");
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PeriodicRewardsView>(true)).Single();
                var icon = view.Launcher.transform.Find("Rewards Icon").GetComponent<Image>();
                var expected = AssetDatabase.LoadAssetAtPath<Sprite>(Aevareth.Editor.HomeIconOnlyControlsAuthoring.RewardsIconPath);
                var theme = CommerceUiTheme.Load();
                Assert.That(expected, Is.Not.Null);
                Assert.That(icon.sprite, Is.SameAs(expected), "ApplyRewardsArtwork must be saved before shipping the complete icon set.");
                Assert.That(icon.sprite, Is.Not.SameAs(theme.Coin));
                Assert.That(icon.sprite, Is.Not.SameAs(theme.Crystal));
                Assert.That(new SerializedObject(view).FindProperty("_coinSprite").objectReferenceValue, Is.SameAs(theme.Coin));
                Assert.That(view.Launcher.targetGraphic, Is.SameAs(icon));
                Assert.That(icon.raycastTarget, Is.True);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void HomeSleepControlUsesIconAndKeepsItsStateLabel()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity");
            try
            {
                var hub = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HomeHubScreen>(true)).Single();
                var fields = new SerializedObject(hub);
                var button = (Button)fields.FindProperty("_sleepButton").objectReferenceValue;
                var label = (Text)fields.FindProperty("_sleepAction").objectReferenceValue;
                Assert.That(button.transform.Find("Sleep Icon").GetComponent<Image>().sprite.name, Is.EqualTo("nav_art_sleep"));
                Assert.That(button.transform.Find("Sleep Glyph").GetComponent<Text>().enabled, Is.False);
                Assert.That(label, Is.Not.Null);
                Assert.That(button.targetGraphic.raycastTarget, Is.True);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
