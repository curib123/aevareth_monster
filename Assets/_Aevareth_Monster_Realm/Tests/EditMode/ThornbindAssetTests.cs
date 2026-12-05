using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class ThornbindAssetTests
    {
        [Test] public void ThornbindKeepsItsDamageAndGroundBriarsWithoutPersistentArtwork()
        {
            var skill=BattleSkills.Find(ThornbindAuthoring.Id);
            Assert.That(skill.PowerPercent,Is.EqualTo(75)); Assert.That(skill.Status,Is.EqualTo(StatusKind.Weaken));
            var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(ThornbindAuthoring.Prefab);
            Assert.That(owner.Duration,Is.EqualTo(2.8f)); Assert.That(owner.ContactTime*owner.Duration,Is.EqualTo(1.96f).Within(.001));
            Assert.That(owner.AuthoredSequence.Particles.Sum(p=>p.System.main.maxParticles),Is.LessThanOrEqualTo(40));
            var briars = owner.AuthoredSequence.Sprites.Single(track => track.Image.name == "Creeping ground briars");
            Assert.That(briars.Anchor, Is.EqualTo(SkillAuthoredSequence.Anchor.TargetGround));
            Assert.That(briars.Frames.Length, Is.EqualTo(4));
            Assert.That(briars.Frames.All(frame => AssetDatabase.GetAssetPath(frame) == ThornbindAuthoring.Sheet), Is.True);
            Assert.That(owner.GetComponentInChildren<SkillStatusPresentation>(true), Is.Null);
            Assert.That(owner.GetComponentInChildren<SkillPersistentArtwork>(true), Is.Null);
            Assert.That(AssetDatabase.LoadAllAssetsAtPath(ThornbindAuthoring.Sheet).OfType<Sprite>().Count(),Is.EqualTo(16));
        }
        [Test] public void ThornbindCastingTracksClearAfterTheBattleContact()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(ThornbindAuthoring.Prefab);
            var instance = Object.Instantiate(prefab);
            try
            {
                var score = instance.AuthoredSequence;
                var briars = score.Sprites.Single(track => track.Image.name == "Creeping ground briars");
                score.Sample(Vector2.zero, new Vector2(240, 160), .34f, instance.Duration, instance.ReleaseTime,
                    instance.ContactTime, false, false);
                Assert.That(briars.Image.enabled, Is.True);
                score.Sample(Vector2.zero, new Vector2(240, 160), 1f, instance.Duration, instance.ReleaseTime,
                    instance.ContactTime, false, false);
                score.ResetEffect();
                Assert.That(score.Sprites.All(track => !track.Image.enabled), Is.True);
                Assert.That(score.Particles.Concat(score.ImpactParticles).All(track => track.System.particleCount == 0), Is.True);
            }
            finally { Object.DestroyImmediate(instance.gameObject); }
        }
    }
}
