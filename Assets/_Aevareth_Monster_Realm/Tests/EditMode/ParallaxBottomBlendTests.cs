using System.IO;
using System.Linq;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class ParallaxBottomBlendTests
    {
        private static readonly string[] WorldsWithoutACutEdge = { "dawnspire-sanctuary", "venomfen-marsh" };

        private static PlatformerParallax.Layer[] LayersOf(PlatformerParallax parallax) =>
            (PlatformerParallax.Layer[])typeof(PlatformerParallax).GetField("_layers", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(parallax);

        [Test]
        public void EveryMiddleAndForegroundTileWithACutBottomHasExactlyOneMatchingBlend()
        {
            int tiles = 0, blended = 0;
            foreach (string path in PlatformerParallaxBlendAuthoring.CoursePrefabs)
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach (var layer in LayersOf(root.GetComponentInChildren<PlatformerParallax>(true)))
                    {
                        var tile = layer.Transform != null ? layer.Transform.GetComponent<SpriteRenderer>() : null;
                        if (tile == null || tile.sprite == null || (tile.sprite.name != "Middle" && tile.sprite.name != "Foreground")) continue;
                        tiles++;
                        var blendSprite = PlatformerParallaxBlendAuthoring.BlendFor(tile.sprite);
                        var children = tile.transform.Cast<Transform>().Where(child => child.name == PlatformerParallax.BottomBlendName).ToArray();
                        if (blendSprite == null)
                        {
                            Assert.That(children, Is.Empty, path + " " + tile.sprite.name + " has no cut edge and needs no blend.");
                            continue;
                        }
                        blended++;
                        Assert.That(children.Length, Is.EqualTo(1), path + " " + tile.name + " " + tile.sprite.name);
                        var blend = children[0].GetComponent<SpriteRenderer>();
                        Assert.That(blend.sprite, Is.SameAs(blendSprite));
                        Assert.That(blend.sortingLayerID, Is.EqualTo(tile.sortingLayerID)); Assert.That(blend.sortingOrder, Is.EqualTo(tile.sortingOrder));
                        Assert.That(blend.flipX, Is.EqualTo(tile.flipX), "The blend faces the way its tile does.");
                        Assert.That(blend.color, Is.EqualTo(tile.color)); Assert.That(blend.sharedMaterial, Is.SameAs(tile.sharedMaterial));
                        Assert.That(children[0].localScale, Is.EqualTo(Vector3.one));
                        // Top edge of the blend sits OverlapRows above the tile's bottom edge, so the two meet with no gap.
                        float expectedTop = tile.sprite.bounds.min.y + PlatformerParallaxBlendAuthoring.OverlapRows / tile.sprite.pixelsPerUnit;
                        Assert.That(children[0].localPosition.y, Is.EqualTo(expectedTop).Within(.0001f));
                        Assert.That(blend.sprite.pivot.y, Is.EqualTo(blend.sprite.rect.height).Within(.01f), "The blend's pivot is its top edge.");
                        Assert.That(blend.sprite.pixelsPerUnit, Is.EqualTo(tile.sprite.pixelsPerUnit), "Same scale as the tile it continues.");
                    }
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            Assert.That(tiles, Is.EqualTo(PlatformerParallaxBlendAuthoring.CoursePrefabs.Length * 2 * 3), "Two layers, three mirrored tiles per world.");
            Assert.That(blended, Is.EqualTo((PlatformerParallaxBlendAuthoring.CoursePrefabs.Length - WorldsWithoutACutEdge.Length) * 2 * 3),
                "Every new course has both extensions; Dawnspire and Venomfen keep their transparent bottoms.");
        }

        [Test]
        public void BlendsContinueTheirTilesExactlyAtTheSeamAndEndSoftly()
        {
            foreach (string world in new[] { "tideglass-coast", "emberfall-peaks", "zephyr-heights", "stormforge-reach", "frostveil-expanse", "umbral-hollow", "astral-reverie" }
                .Concat(PlatformerWorldSceneAuthoring.AdditionalWorldIds))
            {
                string folder = "Assets/_Aevareth_Monster_Realm/Art/Worlds/Platformer/" + string.Join(" ", world.Split('-').Select(w => char.ToUpper(w[0]) + w.Substring(1))) + "/";
                var sheet = Load(folder + world + "-environment.png");
                foreach (string layer in new[] { "Middle", "Foreground" })
                {
                    var tile = AssetDatabase.LoadAllAssetsAtPath(folder + world + "-environment.png").OfType<Sprite>().Single(s => s.name == layer);
                    var blend = Load(folder + world + "-" + layer.ToLowerInvariant() + "-bottom-blend.png");
                    int x0 = (int)tile.rect.x, bottom = (int)tile.rect.y, width = (int)tile.rect.width;
                    Assert.That(blend.width, Is.EqualTo(width), world + " " + layer + " blend has its tile's width.");
                    // Row 0 of the blend repeats the last good row of the tile (just above its final row).
                    var seam = blend.GetPixels(0, blend.height - 1, width, 1);
                    var good = sheet.GetPixels(x0, bottom + 1, width, 1);
                    float difference = 0f;
                    for (int x = 0; x < width; x++) difference += Mathf.Abs(seam[x].a - good[x].a) + Mathf.Abs(seam[x].r - good[x].r) * good[x].a + Mathf.Abs(seam[x].g - good[x].g) * good[x].a;
                    Assert.That(difference / width, Is.LessThan(.02f), world + " " + layer + " blend meets its tile with no visible seam.");
                    var last = blend.GetPixels(0, 0, width, 1);
                    float meanAlpha = last.Average(pixel => pixel.a), maxAlpha = last.Max(pixel => pixel.a);
                    if (layer == "Foreground" && !PlatformerWorldSceneAuthoring.AdditionalWorldIds.Contains(world))
                        Assert.That(maxAlpha, Is.LessThan(.01f), world + " foreground fades to nothing, so it never covers platforms.");
                    else Assert.That(meanAlpha, Is.GreaterThan(.97f), world + " base stays solid to the bottom of the view.");
                    Object.DestroyImmediate(blend);
                }
                Object.DestroyImmediate(sheet);
            }
        }

        [Test]
        public void WorldsWhoseBottomEdgeIsTransparentKeepTheirArtworkUntouched()
        {
            foreach (string world in WorldsWithoutACutEdge)
            {
                string folder = "Assets/_Aevareth_Monster_Realm/Art/Worlds/Platformer/" + char.ToUpper(world[0]) + world.Substring(1, world.IndexOf('-') - 1) + " " +
                    char.ToUpper(world[world.IndexOf('-') + 1]) + world.Substring(world.IndexOf('-') + 2) + "/";
                Assert.That(File.Exists(folder + world + "-middle-bottom-blend.png"), Is.False, world);
                Assert.That(File.Exists(folder + world + "-foreground-bottom-blend.png"), Is.False, world);
            }
        }

        private static Texture2D Load(string assetPath)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.That(ImageConversion.LoadImage(texture, File.ReadAllBytes(assetPath)), Is.True, assetPath);
            return texture;
        }
    }
}
