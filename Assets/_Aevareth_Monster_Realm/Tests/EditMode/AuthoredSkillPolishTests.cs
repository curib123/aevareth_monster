using System.IO;
using System.Linq;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class AuthoredSkillPolishTests
    {
        [TestCaseSource(typeof(SkillPresentationPolishAuthoring), nameof(SkillPresentationPolishAuthoring.SkillIds))]
        public void EightSavedScoresHaveBoundedMotionOriginalBindingsAndSettledEndpoints(string id)
        {
            var owner = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(SkillPresentationPolishAuthoring.PrefabPath(id));
            Assert.That(owner, Is.Not.Null);
            var score = owner.AuthoredSequence;
            Assert.That(score, Is.Not.Null);
            Assert.That(score.AuthoredTargetReaction, Is.True);
            Assert.That(AssetDatabase.GetLabels(owner.gameObject), Does.Contain(SkillPresentationPolishAuthoring.Label));
            Assert.That(owner.Cues.Append(owner.RecoveryCue).All(c => c != null && c.length > 0), Is.True);
            Assert.That(score.Sprites.All(s => s.Image != null && !s.Image.raycastTarget && s.Frames.All(f => f != null)), Is.True);
            Assert.That(score.Particles.All(p => p.System != null && !p.System.main.playOnAwake), Is.True);
            Assert.That(score.Particles.Sum(p => p.System.main.maxParticles), Is.LessThanOrEqualTo(100));
            Assert.That(score.CameraZoom.Evaluate(0), Is.EqualTo(1).Within(.0001));
            Assert.That(score.CameraZoom.Evaluate(1), Is.EqualTo(1).Within(.0001));
            foreach (var curve in new[] { score.CameraPanX, score.CameraPanY, score.CameraTilt, score.CameraShake,
                score.CasterAdvance, score.CasterLean, score.TargetRecoil, score.TargetLift, score.TargetLean })
                Assert.That(curve.Evaluate(1), Is.EqualTo(0).Within(.0001), id + " must settle");
            for (int step = 0; step <= 100; step++)
            {
                float time = step / 100f;
                Assert.That(score.CameraZoom.Evaluate(time), Is.InRange(1, 1.16f));
                Assert.That(score.CameraShake.Evaluate(time), Is.InRange(0, 8.01f));
                Assert.That(score.TargetScaleX.Evaluate(time), Is.InRange(.85f, 1.15f));
                Assert.That(score.TargetScaleY.Evaluate(time), Is.InRange(.85f, 1.15f));
                if (time < owner.ContactTime - .0011f)
                    Assert.That(score.TargetRecoil.Evaluate(time), Is.Zero);
            }
        }

        [Test]
        public void RepeatingExplicitPolishLeavesSavedInspectorTracksAndMetadataByteIdentical()
        {
            string[] paths = SkillPresentationPolishAuthoring.SkillIds.Select(SkillPresentationPolishAuthoring.PrefabPath)
                .SelectMany(p => new[] { p, p + ".meta" }).ToArray();
            var before = paths.ToDictionary(p => p, File.ReadAllBytes);
            SkillPresentationPolishAuthoring.Author();
            foreach (string path in paths)
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(before[path]), path + " must retain designer tuning");
        }

        [TestCaseSource(typeof(SkillPresentationPolishAuthoring), nameof(SkillPresentationPolishAuthoring.RetainedSkillIds))]
        public void IllustratedLayersPreserveCoreFramesHaveBoundedContactAccentsAndLeaveParticleBudgetsIntact(string id)
        {
            var owner = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(SkillPresentationPolishAuthoring.PrefabPath(id));
            SkillPresentationPolishAuthoring.RequireOriginalTrackBindings(owner);
            SkillPresentationPolishAuthoring.RequireIllustratedLayerBindings(owner);
            Assert.That(AssetDatabase.GetLabels(owner.gameObject), Does.Contain(SkillPresentationPolishAuthoring.IllustratedLayersLabel));
            var score = owner.AuthoredSequence;
            string[] originalNames = SkillPresentationPolishAuthoring.OriginalTrackNames(id);
            var original = score.Sprites.Where(t => originalNames.Contains(t.Image.name)).ToArray();
            Assert.That(original.Select(t => t.Image.name), Is.EquivalentTo(originalNames));
            Assert.That(original.SelectMany(t => t.Frames).Select(AssetDatabase.GetAssetPath).Distinct().Count(), Is.EqualTo(1),
                "The illustrated hero frames must remain in their original sheet.");
            string[] names = SkillPresentationPolishAuthoring.IllustratedLayerNames(id);
            var layers = names.Select(name => score.Sprites.Single(t => t.Image.name == name)).ToArray();
            var contour = layers[0];
            var hero = original.Single(t => t.Start == contour.Start && t.End == contour.End && t.Frames.SequenceEqual(contour.Frames));
            Assert.That(contour.Image.transform.GetSiblingIndex(), Is.LessThan(hero.Image.transform.GetSiblingIndex()));
            Assert.That(contour.Image.color.a, Is.InRange(.1f, .45f));
            Assert.That(layers.Skip(1).SelectMany(t => t.Frames).All(f => AssetDatabase.GetAssetPath(f) == SkillPresentationPolishAuthoring.ShapeSheet), Is.True);
            foreach (var layer in layers)
            {
                Assert.That(new SerializedObject(layer.Image).FindProperty("m_Material").objectReferenceValue, Is.Null,
                    "Supplemental UI uses the normal masked UI material.");
                Assert.That(layer.Image.raycastTarget, Is.False);
                Assert.That(layer.Start, Is.InRange(0, 1));
                Assert.That(layer.End, Is.GreaterThan(layer.Start).And.LessThanOrEqualTo(1));
                Assert.That(layer.ColorOverLife.colorKeys.Length, Is.GreaterThanOrEqualTo(2));
                Assert.That(layer.Image.enabled, Is.False, "Saved supplementary images start inactive.");
            }
            foreach (var layer in layers.Skip(1))
            {
                Assert.That(layer.Opacity.Evaluate(1), Is.Zero);
                Assert.That(Mathf.Max(layer.Size.x, layer.Size.y), Is.LessThanOrEqualTo(610));
                if (layer.Start >= owner.ContactTime - .0001f)
                {
                    Assert.That(layer.Opacity.Evaluate(0), Is.GreaterThan(.5f), "Contact must be visible on its first frame.");
                    float peakTime = (layer.End - layer.Start) * owner.Duration * layer.Opacity.keys[1].time;
                    Assert.That(peakTime, Is.InRange(.045f, .10f), "The single accent develops promptly even when its tail is long.");
                }
            }
            int maximum = id == "electric-lightning-dash" ? 64 : id == "water-pressure-needle" ? 96 :
                id == "grass-verdant-surge" || id == "grass-seed-lance" ? 100 : 40;
            Assert.That(score.Particles.Sum(p => p.System.main.maxParticles), Is.LessThanOrEqualTo(maximum));
            foreach (var particle in score.Particles.Where(p => p.Anchor == SkillAuthoredSequence.Anchor.Projectile))
            {
                Assert.That(particle.System.main.simulationSpace, Is.EqualTo(ParticleSystemSimulationSpace.Custom));
                Assert.That(particle.System.main.customSimulationSpace, Is.EqualTo(score.transform));
            }
        }

        [Test]
        public void RepeatingIllustratedLayerAuthoringPreservesInspectorTracksAssetsAndMetadataByteForByte()
        {
            string[] paths = SkillPresentationPolishAuthoring.SkillIds.Select(SkillPresentationPolishAuthoring.PrefabPath)
                .SelectMany(p => new[] { p, p + ".meta" })
                .Concat(new[] { SkillPresentationPolishAuthoring.ShapeSheet, SkillPresentationPolishAuthoring.ShapeSheet + ".meta" }).ToArray();
            var before = paths.ToDictionary(p => p, File.ReadAllBytes);
            SkillPresentationPolishAuthoring.EnhanceIllustratedLayers();
            SkillPresentationPolishAuthoring.RepairIllustratedAccentPeaks();
            foreach (string path in paths)
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(before[path]), "Labelled repeat must preserve " + path);
        }

        [Test]
        public void SharedShapesKeepTextureIdentityAndRetainedSpriteReferences()
        {
            string path = SkillPresentationPolishAuthoring.ShapeSheet;
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite));
            Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Multiple));
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            Assert.That(sprites.Select(s => s.name), Is.EquivalentTo(Enumerable.Range(0, 15).Select(i => "elemental-shapes_" + i)));
            string[] names = { "elemental-shapes_5", "elemental-shapes_9", "elemental-shapes_14" };
            long[] retainedIds = { 9027134516013434627L, 921814317744349580L, 8281692371729531544L };
            for (int i = 0; i < names.Length; i++)
            {
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprites.Single(s => s.name == names[i]), out string guid, out long id);
                Assert.That(guid, Is.EqualTo(SkillPresentationPolishAuthoring.ShapeSheetGuid));
                Assert.That(id, Is.EqualTo(retainedIds[i]));
            }
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(AssetDatabase.LoadAssetAtPath<Texture2D>(path), out string textureGuid, out long textureId);
            Assert.That(textureGuid, Is.EqualTo(SkillPresentationPolishAuthoring.ShapeSheetGuid));
            Assert.That(textureId, Is.EqualTo(2800000L), "Existing world particle materials retain their Texture2D reference.");
            Assert.That(importer.mipmapEnabled, Is.False);
            Assert.That(importer.sRGBTexture, Is.True);
            Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Bilinear));
            Assert.That(importer.wrapMode, Is.EqualTo(TextureWrapMode.Clamp));
        }

        [Test]
        public void PartialIllustratedLayerCollisionFailsWithoutChangingTheInspectedHierarchy()
        {
            var source = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(LeafDartAuthoring.Prefab);
            var instance = Object.Instantiate(source);
            try
            {
                int children = instance.GetComponentsInChildren<Transform>(true).Length;
                string original = JsonUtility.ToJson(instance.AuthoredSequence);
                Assert.Throws<System.InvalidOperationException>(() => SkillPresentationPolishAuthoring.RequireNoIllustratedLayerCollision(instance));
                Assert.That(instance.GetComponentsInChildren<Transform>(true).Length, Is.EqualTo(children));
                Assert.That(JsonUtility.ToJson(instance.AuthoredSequence), Is.EqualTo(original));
            }
            finally { Object.DestroyImmediate(instance.gameObject); }
        }
    }
}
