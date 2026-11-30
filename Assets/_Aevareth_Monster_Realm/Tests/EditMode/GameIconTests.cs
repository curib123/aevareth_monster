using NUnit.Framework;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The launcher icon is the game's own art in every Android slot, framed for the system's icon masks.</summary>
    public sealed class GameIconTests
    {
        private static readonly (PlatformIconKind Kind, int Layers, string Name)[] Kinds =
        {
            (AndroidPlatformIconKind.Adaptive, 2, "adaptive"), (AndroidPlatformIconKind.Round, 1, "round"), (AndroidPlatformIconKind.Legacy, 1, "legacy")
        };

        [Test] public void EveryAndroidIconSlotHoldsAnExactSizeTextureOfTheGameArt()
        {
            foreach (var (kind, layers, name) in Kinds)
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                Assert.That(icons.Length, Is.EqualTo(6), name);
                foreach (var icon in icons)
                {
                    var textures = icon.GetTextures();
                    Assert.That(textures.Length, Is.EqualTo(layers), name + " " + icon.width);
                    foreach (var texture in textures)
                    {
                        Assert.That(texture, Is.Not.Null, name + " " + icon.width + " needs a texture.");
                        Assert.That(new Vector2Int(texture.width, texture.height), Is.EqualTo(new Vector2Int(icon.width, icon.height)), name + " " + texture.name);
                    }
                }
            }
        }

        [Test] public void TheDefaultIconIsTheSameArt()
        {
            var icons = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
            Assert.That(icons, Is.Not.Empty);
            Assert.That(icons[0], Is.Not.Null);
            Assert.That(icons[0].name, Does.StartWith("app-icon-"));
        }

        [Test] public void RoundIconsAreCircularAndTheAdaptiveForegroundIsTransparent()
        {
            foreach (var icon in PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Round))
            {
                var texture = icon.GetTexture();
                var pixels = texture.GetPixels32();
                int last = texture.width - 1;
                Assert.That(pixels[0].a, Is.Zero, "The corner of a round icon is empty.");
                Assert.That(pixels[last].a, Is.Zero);
                Assert.That(pixels[last * texture.width].a, Is.Zero);
                Assert.That(pixels[texture.width / 2 + texture.width / 2 * texture.width].a, Is.EqualTo(255), "The middle is the art.");
            }
            foreach (var icon in PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive))
            {
                var foreground = icon.GetTextures()[1].GetPixels32();
                Assert.That(System.Array.TrueForAll(foreground, pixel => pixel.a == 0), Is.True, "The art lives in the background layer.");
                var background = icon.GetTextures()[0].GetPixels32();
                Assert.That(System.Array.TrueForAll(background, pixel => pixel.a == 255), Is.True, "The background layer fills the whole mask.");
            }
        }

        [Test] public void IconTexturesAreImportedUncompressedAndReadable()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D app-icon-", new[] { "Assets/_Aevareth_Monster_Realm/Art/AppIcon" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith("app-icon-source.png")) continue;
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed), path);
                Assert.That(importer.isReadable, Is.True, path);
                Assert.That(importer.mipmapEnabled, Is.False, path);
                Assert.That(importer.npotScale, Is.EqualTo(TextureImporterNPOTScale.None), path);
            }
        }
    }
}
