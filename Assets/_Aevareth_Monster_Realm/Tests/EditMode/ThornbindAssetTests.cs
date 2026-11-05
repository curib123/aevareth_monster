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
        [Test] public void ThornbindKeepsItsDamageAndDebuffWithOriginalBriarAssets()
        {
            var skill=BattleSkills.Find(ThornbindAuthoring.Id);
            Assert.That(skill.PowerPercent,Is.EqualTo(75)); Assert.That(skill.Status,Is.EqualTo(StatusKind.Weaken));
            var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(ThornbindAuthoring.Prefab);
            Assert.That(owner.Duration,Is.EqualTo(2.8f)); Assert.That(owner.ContactTime*owner.Duration,Is.EqualTo(1.96f).Within(.001));
            Assert.That(owner.AuthoredSequence.Particles.Sum(p=>p.System.main.maxParticles),Is.LessThanOrEqualTo(40));
            var status=owner.GetComponentInChildren<SkillStatusPresentation>(true);
            Assert.That(status.Artwork.Loops.Length,Is.EqualTo(1));
            Assert.That(status.Artwork.Loops[0].Position.y,Is.LessThan(100),"Briars attach at ankle height.");
            Assert.That(status.Artwork.Loops[0].Frames.Length,Is.EqualTo(4));
            Assert.That(status.Artwork.ExitStartFrame,Is.EqualTo(2));
            Assert.That(status.Artwork.HitCue,Is.Not.Null); Assert.That(status.Artwork.ExitCue,Is.Not.Null);
            Assert.That(AssetDatabase.LoadAllAssetsAtPath(ThornbindAuthoring.Sheet).OfType<Sprite>().Count(),Is.EqualTo(16));
        }
    }
}
