using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class VerticalScrollAuthoringTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [TestCase("Prefabs/UI/AdventureJournalSheet.prefab", "Journal Entries")]
        [TestCase("Prefabs/UI/AdventureCampSheet.prefab", "Free Prism Resupply")]
        [TestCase("Prefabs/UI/CommerceShell.prefab", "Commerce Products")]
        [TestCase("Prefabs/UI/CommerceShell.prefab", "Item Effect Scroll")]
        [TestCase("Prefabs/UI/CommerceShell.prefab", "Owned Item Targets")]
        public void SharedSheetsHaveUsableVerticalWheelSettings(string path, string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + path);
            Assert.That(prefab, Is.Not.Null, path);
            Check(prefab.GetComponentsInChildren<ScrollRect>(true).Single(scroll => scroll.name == name));
        }

        [Test]
        public void BattleItemsHaveUsableVerticalWheelSettings()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                Check(scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ScrollRect>(true))
                    .Single(scroll => scroll.name == "Battle Item Products"));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void Check(ScrollRect scroll)
        {
            Assert.That(scroll.vertical && !scroll.horizontal, Is.True, scroll.name);
            Assert.That(scroll.viewport, Is.Not.Null, scroll.name);
            Assert.That(scroll.content, Is.Not.Null, scroll.name);
            Assert.That(scroll.scrollSensitivity, Is.GreaterThanOrEqualTo(45f), scroll.name);
        }
    }
}
