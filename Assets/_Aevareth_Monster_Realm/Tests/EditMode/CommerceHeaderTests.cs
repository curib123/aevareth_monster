using System.Linq;
using Aevareth.UI;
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
        public void SavedHeadersHaveInventoryShopAndSettingsWithoutJournal(string path)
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
                    Assert.That(fields.FindProperty("_journalButton").objectReferenceValue, Is.Null);
                    Assert.That(inventory.GetComponentsInChildren<Image>(true).Any(i => i.sprite != null && i.sprite.name == "header_inventory"), Is.True);
                    Assert.That(shop.GetComponentsInChildren<Image>(true).Any(i => i.sprite != null && i.sprite.name == "header_shop"), Is.True);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
