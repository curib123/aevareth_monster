using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerSceneryAssetTests
    {
        [TestCase("verdant-reach-distant", false)]
        [TestCase("verdant-reach-canopy", true)]
        public void SceneryImportsAsMobileSizedSprites(string name, bool transparent)
        {
            string path = "Assets/_Aevareth_Monster_Realm/Art/Worlds/Platformer/Verdant Reach/" + name + ".png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            Assert.That(sprite, Is.Not.Null, "The authored parallax layer must be usable by a SpriteRenderer.");
            Assert.That(sprite.rect.width, Is.EqualTo(sprite.texture.width));
            Assert.That(sprite.rect.height, Is.EqualTo(sprite.texture.height));
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite));
            Assert.That(importer.mipmapEnabled, Is.False);
            Assert.That(importer.maxTextureSize, Is.EqualTo(2048));
            if (transparent)
            {
                Assert.That(importer.DoesSourceTextureHaveAlpha(), Is.True);
                Assert.That(importer.alphaIsTransparency, Is.True);
            }
        }
    }
}
