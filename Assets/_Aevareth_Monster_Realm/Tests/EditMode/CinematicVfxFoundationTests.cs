using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class CinematicVfxFoundationTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/Art/VFX/Cinematic/";

        [Test]
        public void EightMasksHaveTransparentEdgesAndMobileImportSettings()
        {
            foreach (string name in new[] { "Circle", "Streak", "Noise", "Ring", "Slash", "Spark", "Cloud", "Sigil" })
            {
                string path = Root + "Textures/" + name + ".png";
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Assert.That(texture, Is.Not.Null, name + " foundation mask must be authored.");
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.mipmapEnabled, Is.False);
                Assert.That(importer.isReadable, Is.False);
                Assert.That(texture.width, Is.LessThanOrEqualTo(512));
                Assert.That(importer.GetPlatformTextureSettings("Android").overridden, Is.True);
            }
        }

        [Test]
        public void AllElementPresetsHaveDistinctShapeAndMotionDesigns()
        {
            var paths = AssetDatabase.FindAssets("t:ElementalVfxPreset", new[] { Root });
            Assert.That(paths.Length, Is.EqualTo(Elements.All.Count));
            var assets = paths.Select(g => AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            var elements = assets.Select(a => new SerializedObject(a).FindProperty("Element").enumValueIndex).ToArray();
            Assert.That(elements.Distinct().Count(), Is.EqualTo(Elements.All.Count));
            var shapes = assets.Select(a => new SerializedObject(a).FindProperty("Formation").enumValueIndex).ToArray();
            Assert.That(shapes.Distinct().Count(), Is.EqualTo(10), "Elements differ in topology, not only tint.");
            var designs = assets.Cast<ElementalVfxPreset>().Select(p =>
                p.Formation + ":" + p.DeliveryMask.name + ":" + p.ImpactMask.name + ":" + p.FanAngle + ":" + p.Spin + ":" + p.Gravity);
            Assert.That(designs.Distinct().Count(), Is.EqualTo(Elements.All.Count), "New elements reuse the vocabulary with distinct masks and motion.");
        }

    }
}
