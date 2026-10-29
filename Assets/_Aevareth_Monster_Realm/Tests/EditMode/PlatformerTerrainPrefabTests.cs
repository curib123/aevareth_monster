using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using System.Linq;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerTerrainPrefabTests
    {
        [Test]
        public void VerdantPlatformHasAuthoredArtworkAndSolidCollision()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantPlatform.prefab");
            Assert.That(prefab, Is.Not.Null);
            var renderer = prefab.GetComponent<SpriteRenderer>();
            var collider = prefab.GetComponent<BoxCollider2D>();
            Assert.That(renderer, Is.Not.Null);
            Assert.That(renderer.sprite, Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(renderer.sprite), Does.EndWith("verdant-reach-platform.png"));
            string artPath = AssetDatabase.GetAssetPath(renderer.sprite);
            var importer = (TextureImporter)AssetImporter.GetAtPath(artPath);
            Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single));
            Assert.That(AssetDatabase.LoadAllAssetsAtPath(artPath).OfType<Sprite>().Count(), Is.EqualTo(1));
            Assert.That(collider, Is.Not.Null);
            Assert.That(collider.isTrigger, Is.False);
            Assert.That(collider.size.x, Is.GreaterThan(collider.size.y * 2f));
        }
    }
}
