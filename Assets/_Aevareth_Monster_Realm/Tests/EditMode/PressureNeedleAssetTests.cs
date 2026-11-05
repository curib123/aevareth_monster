using System.Linq;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class PressureNeedleAssetTests
    {
        [Test] public void SavedSequenceHasTwoSecondChargeOriginalArtAndBoundedParticles()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(PressureNeedleAuthoring.Prefab);
            Assert.That(prefab.AuthoredSequence, Is.Not.Null);
            Assert.That(prefab.Duration, Is.EqualTo(4));
            Assert.That((prefab.ReleaseTime - prefab.PreparationTime) * prefab.Duration, Is.EqualTo(2).Within(.001));
            Assert.That(prefab.ContactTime * prefab.Duration, Is.EqualTo(2.9f).Within(.001));
            Assert.That(AssetDatabase.LoadAllAssetsAtPath(PressureNeedleAuthoring.Sheet).OfType<Sprite>().Count(), Is.EqualTo(16));
            Assert.That(prefab.AuthoredSequence.Particles.Sum(t => t.System.main.maxParticles), Is.LessThanOrEqualTo(96));
            foreach (var track in prefab.AuthoredSequence.Particles)
            {
                Assert.That(track.System.main.playOnAwake, Is.False);
                Assert.That(track.System.GetComponent<ParticleSystemRenderer>().sharedMaterial.shader.isSupported, Is.True);
            }
            Assert.That(prefab.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(prefab.GetComponentsInChildren<Collider2D>(true), Is.Empty);
            Assert.That(prefab.Cue(0).length, Is.EqualTo(2.4).Within(.02));
            foreach (var cue in prefab.Cues) Assert.That(cue, Is.Not.Null);
            Assert.That(prefab.RecoveryCue, Is.Not.Null);
        }
    }
}
