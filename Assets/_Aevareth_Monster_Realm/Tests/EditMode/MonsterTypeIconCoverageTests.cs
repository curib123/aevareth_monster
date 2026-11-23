using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterTypeIconCoverageTests
    {
        [Test]
        public void ThirteenElementIconsKeepExactlyFourMonsterClassifications()
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            Assert.That(Enum.GetValues(typeof(MonsterType)).Length, Is.EqualTo(4));
            foreach (string path in new[] { "Prefabs/UI/Components/AevarethGildedMonsterCard.prefab", "Prefabs/UI/Components/AevarethCelestialMonsterCard.prefab", "Prefabs/UI/Shared/MonsterHealthPanel.prefab", "Prefabs/UI/CommerceShell.prefab" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(root + path);
                Assert.That(prefab, Is.Not.Null, path);
                foreach (var component in prefab.GetComponentsInChildren<MonoBehaviour>(true).Where(c => c is MonsterCardPanel || c is MonsterHealthPanel || c is InventoryShopView))
                {
                    var fields = new SerializedObject(component);
                    var types = fields.FindProperty(component is InventoryShopView ? "_monsterTypeIcons" : "_typeIcons");
                    var elements = fields.FindProperty(component is InventoryShopView ? "_monsterElementIcons" : component is MonsterHealthPanel ? "_elements" : "_elementSprites");
                    Assert.That(types.arraySize, Is.EqualTo(4), path);
                    Assert.That(elements.arraySize, Is.EqualTo(Elements.All.Count), path);
                    for (int i = 0; i < types.arraySize; i++) Assert.That(types.GetArrayElementAtIndex(i).objectReferenceValue, Is.Not.Null);
                    for (int i = 0; i < elements.arraySize; i++) Assert.That(elements.GetArrayElementAtIndex(i).objectReferenceValue, Is.Not.Null);
                }
            }
        }
    }
}
