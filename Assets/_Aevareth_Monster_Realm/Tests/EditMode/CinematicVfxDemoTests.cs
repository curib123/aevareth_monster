using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class CinematicVfxDemoTests
    {
        [Test]
        public void ElectricPassiveHasAnAuthoredReusableIndicatorPrefab()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/Skills/ElectricPassiveIndicator.prefab");
            Assert.That(root, Is.Not.Null, "The sixth demo is a real passive indicator template.");
            Assert.That(root.GetComponents<MonoBehaviour>().Any(b => b.GetType().Name == "SkillPassivePresentation"), Is.True);
        }
        [Test]
        public void PassiveIndicatorHasExactlyOneSavedPaletteForEachElement()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/Skills/ElectricPassiveIndicator.prefab");
            var presenter = prefab.GetComponent<SkillPassivePresentation>();
            Assert.That(presenter, Is.Not.Null);
            Assert.That(presenter.ElementPresets, Has.Length.EqualTo(Elements.All.Count));
            foreach (MapElement element in Elements.All)
            {
                var matches = presenter.ElementPresets.Where(p => p != null && p.Element == element).ToArray();
                Assert.That(matches, Has.Length.EqualTo(1), element + " must have one serialized visual palette.");
                Assert.That(presenter.FindPreset(element), Is.SameAs(matches[0]));
            }
        }

        [Test]
        public void PublishedGrassShieldKeepsItsStatusArtWhileAttacksKeepTheirCastScore()
        {
            foreach(string id in new[] { "grass-thornspire-barrage", "grass-root-aegis", "grass-thornbind" })
            {
                Assert.That(BattleSkills.IsAvailable(id), Is.True, id);
                var prefab=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                    "Assets/_Aevareth_Monster_Realm/Prefabs/Skills/"+id+".prefab");
                Assert.That(prefab,Is.Not.Null,id);
                var view=prefab.GetComponentInChildren<SkillStatusPresentation>(true);
                Assert.That(prefab.AuthoredSequence, Is.Not.Null, id);
                if (BattleSkills.Find(id).Kind == SkillKind.Shield)
                {
                    Assert.That(view, Is.Not.Null, id);
                    Assert.That(view.Artwork != null || view.Aura != null, Is.True, id);
                }
                else
                {
                    Assert.That(view, Is.Null, id);
                }
            }
        }

        [TestCase("electric-lightning-dash")]
        public void DemonstrationsReplaceOldDrawableOwnersAndHaveAuthoredDepthTracks(string id)
        {
            var owner = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/Skills/" + id + ".prefab");
            Assert.That(owner, Is.Not.Null);
            Assert.That(owner.AuthoredSequence, Is.Not.Null);
            var sequence = new SerializedObject(owner.AuthoredSequence);
            Assert.That(sequence.FindProperty("ElementPreset"), Is.Not.Null, "The reusable elemental foundation must drive this demonstration.");
            Assert.That(sequence.FindProperty("ElementPreset").objectReferenceValue, Is.Not.Null);
            Assert.That(owner.Graphic, Is.Null, "The replaced legacy drawable must not run beside the new score.");
            Assert.That(new SerializedObject(owner).FindProperty("_nativeVfx").objectReferenceValue, Is.Null);
            Assert.That(owner.Cues.All(c => c != null), Is.True);
            Assert.That(owner.RecoveryCue, Is.Not.Null);
            Assert.That(owner.AuthoredSequence.Particles.Length, Is.GreaterThanOrEqualTo(3));
            Assert.That(sequence.FindProperty("Trails").arraySize, Is.GreaterThanOrEqualTo(1));
        }
    }
}
