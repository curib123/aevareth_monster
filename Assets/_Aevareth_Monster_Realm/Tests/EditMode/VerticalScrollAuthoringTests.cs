using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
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
            var scrolls = prefab.GetComponentsInChildren<ScrollRect>(true).Where(scroll => scroll.name == name).ToArray();
            Assert.That(scrolls, Is.Not.Empty);
            foreach (var scroll in scrolls) Check(scroll);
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

        [Test]
        public void CampPrismRowsUseTheCatalogSpritesInPrefabAndWorldMap()
        {
            var catalog=CommerceCatalog.Load();
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Prefabs/UI/AdventureCampSheet.prefab");
            Assert.That(catalog,Is.Not.Null);Assert.That(prefab,Is.Not.Null);
            CheckCampPrisms(prefab.GetComponentsInChildren<Button>(true),catalog);
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/World Map/World Map.unity");
            try
            {
                var host=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<RealmAdventureHost>(true)).Single();
                CheckCampPrisms(host.GetComponentsInChildren<Button>(true),catalog);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void CheckCampPrisms(Button[] buttons,CommerceCatalog catalog)
        {
            foreach(var element in Elements.All)
            {
                var item=catalog.PrismFor(element);
                var button=buttons.Single(candidate=>candidate.name=="Resupply_"+item.Id);
                var art=button.transform.Find("Resupply Prism Artwork")?.GetComponent<Image>();
                Assert.That(art,Is.Not.Null,item.Id);Assert.That(art.sprite,Is.SameAs(item.Icon),item.Id);
                Assert.That(art.preserveAspect&&art.gameObject.activeSelf,Is.True,item.Id);
                Assert.That(button.GetComponentInChildren<PrismIconGraphic>(true).gameObject.activeSelf,Is.False,item.Id);
            }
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
