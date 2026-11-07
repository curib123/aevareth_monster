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
        public void ShieldUsesThreeAuthoredOrbitIconsAndBothAurasHavePersistentTemplates()
        {
            foreach (string id in new[] { "fire-kindle", "poison-virulent-bloom", "psychic-psycho-shield" })
            {
                var root = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/Skills/" + id + ".prefab");
                var status = root.GetComponentInChildren<SkillStatusPresentation>(true);
                Assert.That(status, Is.Not.Null);
                var aura = status.GetComponentsInChildren<MonoBehaviour>(true).FirstOrDefault(b => b.GetType().Name == "SkillAuraPresentation");
                Assert.That(aura, Is.Not.Null, "The selected status must replace its old artwork loop.");
                if (id == "psychic-psycho-shield")
                    Assert.That(new SerializedObject(aura).FindProperty("Icons").arraySize, Is.EqualTo(3));
            }
        }

        [TestCase("grass-vine-lash")]
        [TestCase("water-bubble-shot")]
        [TestCase("fire-kindle")]
        [TestCase("poison-virulent-bloom")]
        [TestCase("psychic-psycho-shield")]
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
