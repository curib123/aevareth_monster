using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class CommerceShellTests
    {
        [Test] public void SavedHelpExplainsContinueJournalVisitsAndSleepRecovery()
        {
            var shell=AssetDatabase.LoadAssetAtPath<GameObject>(Aevareth.Editor.CommerceShellBuilder.PrefabPath);
            string help=shell.GetComponentsInChildren<Text>(true).Single(text=>text.name=="Actual Journey Help").text;
            Assert.That(help,Does.Contain("Press Continue").And.Contain("guided Visits").And.Contain("Sleep at Home").And.Contain("Wake it before battle"));
            Assert.That(help,Does.Not.Contain("recover automatically"));
            Assert.That(help,Does.Not.Contain("Rest at Home").And.Not.Contain("NEARBY"));
        }
        private const string Root = "Assets/_Aevareth_Monster_Realm";

        [Test]
        public void StaticCommercePagesAreAuthoredOnceInTheSharedPrefab()
        {
            var shell = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/UI/CommerceShell.prefab");
            Assert.That(shell.GetComponentsInChildren<InventoryShopView>(true), Has.Length.EqualTo(2));
            Assert.That(shell.GetComponentsInChildren<SharedSettingsView>(true), Has.Length.EqualTo(1));
            foreach (string name in new[] { "Inventory and Shop", "Settings Controls", "Help Content", "Saved Identity" })
                Assert.That(shell.GetComponentsInChildren<RectTransform>(true).Count(rect => rect.name == name), Is.EqualTo(1), name);
            Assert.That(shell.GetComponentsInChildren<RectTransform>(true).Count(rect => rect.name == "Commerce Title Backing"), Is.EqualTo(2));
            foreach (string name in new[] { "Product Monster Element", "Product Monster Type", "Detail Monster Element", "Detail Monster Type" })
            {
                var sockets = shell.GetComponentsInChildren<Image>(true).Where(image => image.name == name).ToArray();
                Assert.That(sockets, Has.Length.EqualTo(name.StartsWith("Detail") ? 3 : 2), name);
                Assert.That(sockets.All(image => image.enabled), Is.True, name);
            }
            Assert.That(shell.GetComponentsInChildren<Slider>(true), Has.Length.EqualTo(3));
            Assert.That(shell.GetComponentsInChildren<Toggle>(true), Has.Length.EqualTo(3));
        }

        [Test]
        public void CommerceShellHasOnePaintedBackdrop()
        {
            var shell=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/UI/CommerceShell.prefab");
            Assert.That(shell.GetComponentsInChildren<Image>(true).Count(image=>image.enabled&&image.sprite==CommerceUiTheme.Load().Terrace),Is.EqualTo(1));
        }

        [Test]
        public void DrawPresentationHasFiveModesAndOneBoundResultState()
        {
            var shell = AssetDatabase.LoadAssetAtPath<GameObject>(Aevareth.Editor.CommerceShellBuilder.PrefabPath);
            var hub = shell.GetComponentsInChildren<WayfarerDrawView>(true).Single();
            var fields = new SerializedObject(hub);
            Assert.That(hub.gameObject.activeSelf, Is.False);
            var modes = fields.FindProperty("_modes");
            Assert.That(modes.arraySize, Is.EqualTo(5));
            Assert.That(Enumerable.Range(0, modes.arraySize).Select(i =>
                ((Button)modes.GetArrayElementAtIndex(i).objectReferenceValue).name), Is.EqualTo(new[]
                {
                    "Draw Mode Item Draws", "Draw Mode Monster Draws", "Draw Mode Mixed Draws",
                    "Draw Mode Free Daily Spin", "Draw Mode Weekly Special Draw"
                }));
            var entry = (Button)fields.FindProperty("_shopEntry").objectReferenceValue;
            var result = (GameObject)fields.FindProperty("_result").objectReferenceValue;
            Assert.That(result.activeSelf, Is.False);
            if (hub.UsesHomeModal)
            {
                Assert.That(entry, Is.Null, "Draw no longer has a Shop entry.");
                var selection = (GameObject)fields.FindProperty("_selection").objectReferenceValue;
                var details = (GameObject)fields.FindProperty("_detailsPanel").objectReferenceValue;
                Assert.That(result.transform.parent, Is.SameAs(selection.transform.parent), "Selection and reward use one card.");
                Assert.That(details.transform.parent, Is.SameAs(selection.transform.parent));
                Assert.That(result.GetComponent<Image>(), Is.Null, "The result does not add a second dimmed overlay.");
                Assert.That(details.GetComponentInChildren<ScrollRect>(true), Is.Not.Null, "Exact monster odds can scroll without moving Back.");
                Assert.That(fields.FindProperty("_previewIcons").arraySize, Is.EqualTo(6));
                Assert.That(fields.FindProperty("_previewBonusIcons").arraySize, Is.EqualTo(6));
                Assert.That(shell.GetComponentsInChildren<Button>(true).Any(button => button.name == "Open Draw Hub"), Is.False);
            }
            else
            {
                Assert.That(entry.GetComponentInParent<InventoryShopView>(true).UsesUnifiedShop, Is.True);
                Assert.That(result.transform.parent, Is.SameAs(hub.transform.parent), "Legacy saves remain bound until the explicit migration runs.");
            }
            foreach (string control in new[] { "_skip", "_done" })
                Assert.That(((Button)fields.FindProperty(control).objectReferenceValue).transform.IsChildOf(result.transform), Is.True);
        }

        [TestCase("Home/Home")]
        [TestCase("World Map/World Map")]
        public void StaticCommerceShellExistsBeforePlayWithSavedBindings(string sceneName)
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(Root + "/Scenes/" + sceneName + ".unity");
                var hosts = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CommerceHost>(true)).ToArray();
                Assert.That(hosts, Has.Length.EqualTo(1));
                var shells = hosts[0].GetComponentsInChildren<RectTransform>(true).Where(rect => rect.name == "Commerce Overlay").ToArray();
                Assert.That(shells, Has.Length.EqualTo(1), "Commerce chrome must be editable in the saved scene, before any open action.");
                Assert.That(shells[0].gameObject.activeSelf, Is.False, "Commerce starts closed.");
                Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(shells[0]),
                    Is.EqualTo(Root + "/Prefabs/UI/CommerceShell.prefab"));
                var serialized = new SerializedObject(hosts[0]);
                foreach (string name in new[] { "_overlay", "_frame", "_header", "_dock", "_coins", "_close", "_avatar", "_bag", "_shop", "_gear", "_adventurerHead", "_inventory", "_drawHub", "_settings", "_identityPanel", "_identityName", "_identityDetails", "_identityHead", "_identityClose", "_firstBondArt", "_firstBondName" })
                {
                    var field = serialized.FindProperty(name);
                    Assert.That(field, Is.Not.Null, name);
                    var target = field.objectReferenceValue as Component;
                    var obj = target != null ? target.gameObject : field.objectReferenceValue as GameObject;
                    Assert.That(obj, Is.Not.Null, name);
                    Assert.That(obj.transform == shells[0] || obj.transform.IsChildOf(shells[0]), Is.True, name);
                }
                Assert.That(shells[0].Find("Commerce Portrait/Shared Commerce Header").GetComponentsInChildren<Button>(true), Has.Length.EqualTo(4));
                Assert.That(shells[0].Find("Commerce Portrait/Shared Three Destination Dock").GetComponentsInChildren<Button>(true), Has.Length.EqualTo(3));
                var draw = hosts[0].GetComponentInChildren<WayfarerDrawView>(true);
                if (draw.UsesHomeModal)
                {
                    var entry = serialized.FindProperty("_homeDrawButton").objectReferenceValue as Button;
                    if (sceneName == "Home/Home")
                    {
                        Assert.That(entry, Is.Not.Null, "The Home icon is authored before play.");
                        Assert.That(entry.name, Is.EqualTo(Aevareth.Editor.CommerceShellBuilder.HomeDrawButtonName));
                        var hub = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HomeHubScreen>(true)).Single();
                        Assert.That(hub.OwnsControl(entry), Is.True, "Tutorials and modal input gates also own Draw.");
                    }
                    else Assert.That(entry, Is.Null, "Draw is a Home destination.");
                }
            }
            finally
            {
                if (setup.Any(item => item.isLoaded && item.isActive)) EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        [Test]
        public void ExplicitReauthoringKeepsManualShellEditsAndExistingObjects()
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(Root + "/Scenes/Home/Home.unity");
                var host = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CommerceHost>(true)).Single();
                var shell = host.transform.Find("Commerce Overlay");
                Assert.That(shell, Is.Not.Null);
                var controls = shell.GetComponentsInChildren<Button>(true);
                controls[0].name = "Manually named commerce control";
                controls[0].GetComponent<RectTransform>().anchoredPosition = new Vector2(17, 29);
                Aevareth.Editor.CommerceShellBuilder.Author(host);
                Aevareth.Editor.CommerceShellBuilder.Author(host);
                Assert.That(shell.GetComponentsInChildren<Button>(true), Is.EqualTo(controls));
                Assert.That(controls[0].name, Is.EqualTo("Manually named commerce control"));
                Assert.That(controls[0].GetComponent<RectTransform>().anchoredPosition, Is.EqualTo(new Vector2(17, 29)));
                Assert.That(host.transform.Cast<Transform>().Count(child => child.name == "Commerce Overlay"), Is.EqualTo(1));
            }
            finally
            {
                if (setup.Any(item => item.isLoaded && item.isActive)) EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
    }
}
