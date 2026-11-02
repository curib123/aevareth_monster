using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillSequenceTests
    {
        [Test] public void EverySkillReferencesASeparateRecoveryCueAndTheLightweightRuneLibrary()
        {
            var recovery = typeof(BattleSkillPresentation).GetProperty("RecoveryCue");
            Assert.That(recovery, Is.Not.Null, "Cast recovery needs a synchronized sound phase.");
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(ElementalSkillAssetBuilder.CatalogPath);
            foreach (var skill in BattleSkills.All)
            {
                var prefab = catalog.Find(skill.Id);
                var cue = recovery.GetValue(prefab) as AudioClip;
                Assert.That(cue, Is.Not.Null, skill.Id);
                Assert.That(cue, Is.Not.SameAs(prefab.Cue(2)), "Recovery must have its own tail.");
            }
            var runes = Resources.Load<ScriptableObject>("Aevareth/SkillRunes");
            Assert.That(runes, Is.Not.Null, "Training needs every new rune without rewriting active scenes.");
            Assert.That(AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(runes)).Any(p => p.EndsWith(".wav") || p.EndsWith(".prefab")),
                Is.False, "The training library must not pull battle effects/audio into Home or World Map.");
        }
        [Test] public void AuthoredPhasesAreOrderedAndRejectNonFinitePresentationStrengths()
        {
            var root = new GameObject("Sequence", typeof(RectTransform), typeof(BattleSkillPresentation));
            try
            {
                var presentation = root.GetComponent<BattleSkillPresentation>();
                presentation.ConfigureSequence(null, .1f, .4f, .7f, .85f, .5f, .1f);
                Assert.That(presentation.CanonicalTime(.4f), Is.EqualTo(.27f).Within(.0001));
                Assert.That(presentation.CanonicalTime(.7f), Is.EqualTo(.53f).Within(.0001));
                Assert.That(presentation.CanonicalTime(.69f), Is.LessThan(.53f));
                Assert.That(presentation.LocalTime(.53f), Is.EqualTo(.7f).Within(.0001));
                Assert.Throws<ArgumentOutOfRangeException>(() => presentation.ConfigureSequence(null, .1f, .4f, .3f, .8f, 1, .1f));
                Assert.Throws<ArgumentOutOfRangeException>(() => presentation.ConfigureSequence(null, .1f, .4f, .7f, .85f, float.NaN, .1f));
            }
            finally { Object.DestroyImmediate(root); }
        }
        [Test] public void ArenaEffectsAreBoundedReducedWithMotionPreferenceAndClearAfterRecoveryOrDisable()
        {
            var root = new GameObject("Anticipation", typeof(RectTransform), typeof(ArenaAnticipationGraphic));
            try
            {
                var screen = root.GetComponent<ArenaAnticipationGraphic>();
                screen.Sample(MapElement.Fire, .26f, 1f, false);
                Assert.That(screen.Opacity, Is.InRange(.1f, .18f));
                Assert.That(screen.raycastTarget, Is.False);
                screen.Sample(MapElement.Fire, .26f, 1f, true);
                Assert.That(screen.Opacity, Is.InRange(0f, .035f));
                screen.Sample(MapElement.Fire, .53f, 1f, false);
                Assert.That(screen.Opacity, Is.Zero);
                screen.Sample(MapElement.Fire, .62f, 1f, false);
                Assert.That(screen.Opacity, Is.GreaterThan(0f), "The arena reacts after contact.");
                Assert.That(screen.Opacity, Is.LessThanOrEqualTo(.18f), "The environmental response remains subdued.");
                screen.Sample(MapElement.Fire, .62f, 1f, true);
                Assert.That(screen.Opacity, Is.Zero, "Reduced motion omits the expanding rings.");
                screen.Sample(MapElement.Fire, .9f, 1f, false);
                Assert.That(screen.Opacity, Is.Zero, "The arena settles before the cast ends.");
                screen.Sample(MapElement.Fire, .26f, 1f, false);
                root.SetActive(false);
                Assert.That(screen.Opacity, Is.Zero);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test] public void EveryElementImpactReactionStaysWithinBattleStage()
        {
            var root = new GameObject("Arena reaction", typeof(RectTransform), typeof(ArenaAnticipationGraphic));
            var mesh = new Mesh();
            try
            {
                var rect = (RectTransform)root.transform;
                rect.sizeDelta = new Vector2(1080, 1920);
                var effect = root.GetComponent<ArenaAnticipationGraphic>();
                var populate = typeof(ArenaAnticipationGraphic).GetMethod("OnPopulateMesh", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                    null, new[] { typeof(VertexHelper) }, null);
                foreach (MapElement element in Elements.All)
                {
                    effect.Sample(element, .7f, .18f, false);
                    using (var vertices = new VertexHelper())
                    {
                        populate.Invoke(effect, new object[] { vertices });
                        Assert.That(vertices.currentVertCount, Is.InRange(1, 192), element.ToString());
                        vertices.FillMesh(mesh);
                    }
                    foreach (Vector3 vertex in mesh.vertices)
                    {
                        Vector2 logical = (Vector2)vertex - rect.rect.min;
                        Assert.That(logical.x, Is.InRange(30f, 1050f), element.ToString());
                        Assert.That(logical.y, Is.InRange(830f, 1600f), element.ToString());
                    }
                }
            }
            finally { Object.DestroyImmediate(mesh); Object.DestroyImmediate(root); }
        }
    }
}
