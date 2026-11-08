using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class LightningDashAssetTests
    {
        [Test] public void DirectPhysicalAttacksApproachEvenWithOversizedEvolutionSpriteBounds()
        {
            // Regression: previously a visual clearance larger than the gap yielded
            // zero displacement, so Lightning Dash showed only its electric particles.
            Assert.That(BattleStageLayout.DirectStrikeTravelFraction(300f, 700f),
                Is.EqualTo(.68f).Within(.001f));
            Assert.That(BattleStageLayout.DirectStrikeTravelFraction(300f, 30f),
                Is.EqualTo(.9f).Within(.001f));
            Assert.That(BattleStageLayout.DirectStrikeTravelFraction(20f, 100f), Is.Zero);
            Assert.That(BattleStageLayout.DirectStrikeTravelFraction(0f, 100f), Is.Zero);
        }

        [Test] public void LightningDashIsAnActualCloseRangeElectricContactAttack()
        {
            var skill=BattleSkills.Find(LightningDashAuthoring.Id);
            Assert.That(skill,Is.Not.Null);
            Assert.That(skill.DisplayName,Is.EqualTo("Lightning Dash"));
            Assert.That(skill.Element,Is.EqualTo(MapElement.Electric));
            Assert.That(skill.Kind,Is.EqualTo(SkillKind.Direct));
            Assert.That(BattleSkills.Find("grass-vine-lash"),Is.Null);
            var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(LightningDashAuthoring.Prefab);
            Assert.That(owner,Is.Not.Null);
            Assert.That(owner.SkillId,Is.EqualTo(skill.Id));
            var score=owner.AuthoredSequence;
            Assert.That(score,Is.Not.Null);
            Assert.That(score.CasterAdvance.Evaluate(owner.ReleaseTime),Is.LessThan(0));
            Assert.That(score.CasterAdvance.Evaluate(owner.ContactTime),Is.GreaterThan(.95f));
            Assert.That(score.CasterAdvance.Evaluate(1),Is.EqualTo(0).Within(.001f));
            Assert.That(score.Sprites.Where(t=>!t.Suppressed).All(t=>
                t.Anchor!=SkillAuthoredSequence.Anchor.Projectile),Is.True);
            Assert.That(score.Trails.All(t=>t.Anchor!=SkillAuthoredSequence.Anchor.Projectile),Is.True);
            Assert.That(score.Sprites.SelectMany(t=>t.Frames).Any(sprite=>
                sprite!=null && AssetDatabase.GetAssetPath(sprite)==LightningDashAuthoring.Sheet),Is.True);
            Assert.That(owner.Cues.All(clip=>clip!=null),Is.True);
            Assert.That(owner.RecoveryCue,Is.Not.Null);
        }
    }
}
