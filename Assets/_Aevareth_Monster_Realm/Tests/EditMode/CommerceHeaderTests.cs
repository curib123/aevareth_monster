using System.Linq;
using Aevareth.UI;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class CommerceHeaderTests
    {
        [TestCase("Home/Home.unity")]
        [TestCase("World Map/World Map.unity")]
        public void SavedHeadersMatchHomeWithOnlyShopAndSettingsActions(string path)
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/" + path);
            try
            {
                var headers = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CelestialHeader>(true)).ToArray();
                Assert.That(headers, Is.Not.Empty);
                foreach (var header in headers)
                {
                    var fields = new SerializedObject(header);
                    var inventory = fields.FindProperty("_bagButton").objectReferenceValue as Button;
                    var shopField = fields.FindProperty("_shopButton");
                    Assert.That(shopField, Is.Not.Null);
                    var shop = shopField.objectReferenceValue as Button;
                    var settings = fields.FindProperty("_settingsButton").objectReferenceValue as Button;
                    Assert.That(inventory, Is.Not.Null);
                    Assert.That(shop, Is.Not.Null);
                    Assert.That(settings, Is.Not.Null);
                    Assert.That(inventory.gameObject.activeSelf, Is.EqualTo(inventory.transform.parent != header.transform),
                        "Only Home's separate inventory action remains visible.");
                    Assert.That(shop.gameObject.activeSelf, Is.True);
                    Assert.That(settings.gameObject.activeSelf, Is.True);
                    Assert.That(fields.FindProperty("_journalButton").objectReferenceValue, Is.Null);
                    Assert.That(inventory.GetComponentsInChildren<Image>(true).Any(i => i.sprite != null && i.sprite.name == "header_inventory"), Is.True);
                    Assert.That(shop.GetComponentsInChildren<Image>(true).Any(i => i.sprite != null && i.sprite.name == "header_shop"), Is.True);
                    header.RefreshAvatar();
                    var crystal = fields.FindProperty("_crystalBalance").objectReferenceValue as Text;
                    Assert.That(((RectTransform)crystal.transform.parent).anchorMax.x, Is.GreaterThan(.70f),
                        "The wallets use the space freed by the hidden bag.");
                }
                var codex = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                var codexFields = new SerializedObject(codex);
                Assert.That(((Button)codexFields.FindProperty("_close").objectReferenceValue).gameObject.activeSelf, Is.False);
                Assert.That(((Button)codexFields.FindProperty("_detailBack").objectReferenceValue).gameObject.activeSelf, Is.True,
                    "Monster details retain their return control.");
                var atlas = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldSelectionView>(true)).SingleOrDefault();
                if (atlas != null)
                {
                    atlas.GetComponentInParent<WorldMapScreen>().PreviewWorldSelection(RealmAdventureCatalog.Load().Worlds[0]);
                    atlas.ApplyLayout();
                    var fields = new SerializedObject(atlas);
                    var profile = fields.FindProperty("_gildedProfileButton").objectReferenceValue as Button;
                    var shop = fields.FindProperty("_gildedShopButton").objectReferenceValue as Button;
                    Assert.That(profile.navigation.selectOnRight, Is.SameAs(shop));
                    Assert.That(shop.navigation.selectOnLeft, Is.SameAs(profile), "Header navigation skips the hidden bag in both directions.");
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
