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
    }
}
