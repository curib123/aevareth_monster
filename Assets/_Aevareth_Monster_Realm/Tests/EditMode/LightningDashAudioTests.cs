using System;
using System.Linq;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Lightning Dash owns five original cues, no longer the generic element-wide clips, each fitting its authored window.</summary>
    public sealed class LightningDashAudioTests
    {
        private static BattleSkillPresentation Prefab() => AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(LightningDashAudioAuthoring.PrefabPath);

        [Test] public void PrefabPlaysItsOwnFivePhaseCuesNotTheGenericGrassClips()
        {
            var owner = Prefab();
            for (int i = 0; i < LightningDashAudioAuthoring.Phases.Length; i++)
                Assert.That(AssetDatabase.GetAssetPath(owner.Cue(i)), Is.EqualTo(LightningDashAudioAuthoring.Path(LightningDashAudioAuthoring.Phases[i])), "phase " + i);
            Assert.That(AssetDatabase.GetAssetPath(owner.RecoveryCue), Is.EqualTo(LightningDashAudioAuthoring.Path("recovery")));
            Assert.That(AssetDatabase.GetAssetPath(owner.Cue(0)), Does.Not.Contain("Cinematic"));
        }

        [Test] public void CuesFitTheirCastWindowsAndAreUnclipped()
        {
            var owner = Prefab();
            float d = owner.Duration;
            Assert.That(owner.Cue(0).length, Is.LessThanOrEqualTo(owner.ReleaseTime * d + .02f), "charge ends as the dash releases");
            Assert.That(owner.Cue(1).length, Is.LessThanOrEqualTo((owner.ContactTime - owner.ReleaseTime) * d + .02f), "release ends at contact");
            Assert.That(owner.Cue(2).length, Is.LessThanOrEqualTo((owner.RecoveryTime - owner.ContactTime) * d + .5f), "impact rings into the recovery");
            Assert.That(owner.RecoveryCue.length, Is.LessThanOrEqualTo((1f - owner.RecoveryTime) * d + .1f));
            foreach (var clip in Enumerable.Range(0, 4).Select(owner.Cue).Concat(new[] { owner.RecoveryCue }))
            {
                Assert.That(clip.LoadAudioData(), Is.True);
                var data = new float[clip.samples * clip.channels]; clip.GetData(data, 0);
                Assert.That(20 * Math.Log10(data.Max(Mathf.Abs)), Is.InRange(-12.0, -2.9), clip.name + " peak");
                Assert.That(Math.Abs(data[data.Length - 1]), Is.LessThan(.01f), clip.name);
                Assert.That(clip.channels, Is.EqualTo(1));
            }
        }
    }
}
