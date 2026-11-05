using System.Linq;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class VineLashAssetTests
    {
        [Test] public void VineLashHasOriginalFramesDirectLungeAndBoundedSavedEffects()
        {
            var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(VineLashAuthoring.Prefab);
            Assert.That(owner.Duration,Is.EqualTo(2.7f));
            Assert.That(owner.ContactTime*owner.Duration,Is.EqualTo(1.84f).Within(.001));
            var score=owner.AuthoredSequence; Assert.That(score,Is.Not.Null);
            Assert.That(score.CasterAdvance.Evaluate(.68f),Is.InRange(.5f,1f));
            Assert.That(score.CasterAdvance.Evaluate(1),Is.Zero);
            var originalNames=SkillPresentationPolishAuthoring.OriginalTrackNames(owner.SkillId);
            var original=score.Sprites.Where(t=>originalNames.Contains(t.Image.name)).ToArray();
            Assert.That(original.Select(t=>t.Image.name),Is.EquivalentTo(originalNames));
            Assert.That(original.SelectMany(t=>t.Frames).Distinct().Count(),Is.EqualTo(16));
            Assert.That(original.All(t=>t.Frames.All(f=>AssetDatabase.GetAssetPath(f)==VineLashAuthoring.Sheet)),Is.True);
            SkillPresentationPolishAuthoring.RequireIllustratedLayerBindings(owner);
            Assert.That(score.Particles.Sum(t=>t.System.main.maxParticles),Is.LessThanOrEqualTo(64));
            Assert.That(score.Particles.All(t=>!t.System.main.playOnAwake),Is.True);
            Assert.That(owner.Cues.All(c=>c!=null),Is.True); Assert.That(owner.RecoveryCue,Is.Not.Null);
            Assert.That(owner.Cue(0).length,Is.EqualTo(1.08f).Within(.01));
            Assert.That(owner.GetComponentsInChildren<Collider>(true),Is.Empty);
        }
    }
}
