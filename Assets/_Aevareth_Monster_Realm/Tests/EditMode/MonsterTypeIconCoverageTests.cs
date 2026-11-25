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
    public sealed class MonsterTypeIconCoverageTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [TestCase("Prefabs/UI/Components/AevarethGildedMonsterCard.prefab")]
        [TestCase("Prefabs/UI/Components/AevarethCelestialMonsterCard.prefab")]
        [TestCase("Prefabs/UI/Shared/MonsterHealthPanel.prefab")]
        [TestCase("Prefabs/UI/CommerceShell.prefab")]
        public void SharedPrefabsKeepElementArtWithoutClassificationIcons(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + path);
            Assert.That(prefab, Is.Not.Null, path);
            AssertNoClassificationIcons(prefab);
            foreach (var component in prefab.GetComponentsInChildren<MonoBehaviour>(true)
                .Where(c => c is MonsterCardPanel || c is MonsterHealthPanel || c is InventoryShopView))
            {
                var fields = new SerializedObject(component);
                var elements = fields.FindProperty(component is InventoryShopView ? "_monsterElementIcons" :
                    component is MonsterHealthPanel ? "_elements" : "_elementSprites");
                Assert.That(elements.arraySize, Is.EqualTo(Elements.All.Count), path);
                for (int i = 0; i < elements.arraySize; i++)
                    Assert.That(elements.GetArrayElementAtIndex(i).objectReferenceValue, Is.Not.Null, path);
            }
        }

        [TestCase("Scenes/Home/Home.unity")]
        [TestCase("Scenes/World Map/World Map.unity")]
        [TestCase("Scenes/Battle/Battle.unity")]
        [TestCase("Scenes/Starter Selection/Starter Selection.unity")]
        public void AuthoredScenesDoNotContainClassificationIcons(string path)
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + path);
            try
            {
                foreach (var root in scene.GetRootGameObjects()) AssertNoClassificationIcons(root);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void AssertNoClassificationIcons(GameObject root)
        {
            foreach (var image in root.GetComponentsInChildren<Image>(true))
            {
                Assert.That(image.name, Is.Not.EqualTo("Monster Type Icon")
                    .And.Not.EqualTo("Product Monster Type").And.Not.EqualTo("Detail Monster Type"));
                if (image.sprite != null)
                    Assert.That(AssetDatabase.GetAssetPath(image.sprite), Does.Not.Contain("/MonsterTypes/"));
            }
        }
    }
}
