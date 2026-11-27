using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class AbyssalOrbTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string Id = "dark-abyssal-orb";

        [Test]
        public void StandardDarkRangedHitUsesTheExistingUsageAndDamageRules()
        {
            var skill = BattleSkills.Find(Id);
            Assert.That(skill, Is.Not.Null);
            Assert.That(skill.Element, Is.EqualTo(MapElement.Dark));
            Assert.That(skill.Kind, Is.EqualTo(SkillKind.Ranged));
            Assert.That(skill.PowerPercent, Is.EqualTo(BattleSkills.Find("dark-nightraven-volley").PowerPercent));
            Assert.That(skill.MaxUses, Is.EqualTo(25));
            Assert.That(skill.EnergyCost, Is.Zero);
            Assert.That(skill.Effects, Is.Null);
            Assert.That(skill.Behavior, Is.EqualTo(SkillBehavior.Standard));
            foreach (var monster in ElementalLearnsetTests.LoadMonsters().Where(m => m.Element == MapElement.Dark))
                ElementalLearnsetTests.AssertFollowsRule(monster, skill);
        }

        [Test]
        public void SavedSequenceHasTwentyFourChargeFramesOneProjectileAndExactContact()
        {
            var view = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Root + "Prefabs/Skills/" + Id + ".prefab");
            Assert.That(view, Is.Not.Null);
            Assert.That(view.Duration, Is.EqualTo(2.7f).Within(.0001));
            Assert.That(view.ReleaseTime * view.Duration, Is.EqualTo(1.7f).Within(.0001));
            Assert.That(view.ContactTime * view.Duration, Is.EqualTo(2.1f).Within(.0001));
            Assert.That(view.RecoveryTime * view.Duration, Is.EqualTo(2.5f).Within(.0001));
            var score = view.AuthoredSequence;
            Assert.That(score, Is.Not.Null);
            var charge = score.Sprites.Single(t => t.Image.name == "Black orb build-up");
            Assert.That(charge.Frames.Length, Is.EqualTo(24));
            Assert.That(charge.FramesPerSecond, Is.EqualTo(16));
            Assert.That(charge.Start, Is.Zero);
            Assert.That(charge.End * view.Duration, Is.EqualTo(1.5f).Within(.0001));
            var orb = score.Sprites.Single(t => t.Anchor == SkillAuthoredSequence.Anchor.Projectile);
            Assert.That(orb.Frames.Length, Is.EqualTo(1));
            Assert.That(orb.End, Is.EqualTo(view.ContactTime));
            Assert.That(orb.EndAtContact, Is.True);
            Assert.That(orb.Frames[0], Is.SameAs(charge.Frames.Last()));
            Assert.That(score.ProjectilePoint(Vector2.zero, Vector2.one, view.ContactTime, view.ReleaseTime, view.ContactTime), Is.EqualTo(Vector2.one));
            for (int i = 0; i <= 100; i++)
                Assert.That(score.CasterAdvance.Evaluate(i / 100f), Is.Zero, "Ranged caster stays home.");
            Assert.That(view.Cues.All(c => c != null), Is.True);
            Assert.That(view.RecoveryCue, Is.Not.Null);
            foreach (var layer in score.ImpactParticles)
            {
                Assert.That(layer.Start, Is.EqualTo(view.ContactTime));
                Assert.That(layer.System.emission.GetBurst(0).time, Is.LessThanOrEqualTo(.02f),
                    "The discharge resolves at contact.");
                Assert.That(layer.End, Is.LessThanOrEqualTo(view.RecoveryTime + .06f / view.Duration),
                    "Only a short fragment and vapor tail carries into recovery.");
            }
        }

        [TestCase(0, false)]
        [TestCase(100, false)]
        [TestCase(0, true)]
        [TestCase(100, true)]
        public void DamageCriticalElementAndShieldMatchTheBalancedDarkRangedReference(int critical, bool shield)
        {
            var caster = ScriptableObject.CreateInstance<MonsterDefinition>();
            var target = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                caster.Id = "orb-test-caster"; target.Id = "orb-test-target";
                caster.Element = MapElement.Dark;
                caster.SkillProgression = new[] { Id, "dark-nightraven-volley" };
                target.SkillProgression = new[] { shield ? "grass-root-aegis" : "grass-leaf-dart" };
                foreach (var element in Elements.All)
                {
                    target.Element = element;
                    BattleState Battle(string id) => new BattleState(caster, target, false, 123, 100, 100,
                        playerStats: new MonsterStats(100000, 100, 20, critical), equippedSkills: new[] { BattleSkills.Find(id) },
                        enemyStats: new MonsterStats(100000, 1, 20, 0), enemyEquipment: new[] { BattleSkills.Find(target.SkillProgression[0]) });
                    var orb = Battle(Id); var reference = Battle("dark-nightraven-volley");
                    for (int cast = 0; cast < 2; cast++)
                    {
                        if (shield && cast == 1) Assert.That(orb.EnemyShield, Is.GreaterThan(0));
                        Assert.That(orb.TryUseSkill(0), Is.True);
                        Assert.That(reference.TryUseSkill(0), Is.True);
                        Assert.That(orb.LastPlayerDamage, Is.EqualTo(reference.LastPlayerDamage), element.ToString());
                        Assert.That(orb.LastPlayerCritical, Is.EqualTo(reference.LastPlayerCritical));
                        Assert.That(orb.LastPlayerShieldAbsorbed, Is.EqualTo(reference.LastPlayerShieldAbsorbed));
                        Assert.That(orb.EnemyHp, Is.EqualTo(reference.EnemyHp));
                        Assert.That(orb.GetSkillUses(0), Is.EqualTo(24 - cast));
                        Assert.That(orb.TurnNumber, Is.EqualTo(cast + 1));
                    }
                }
            }
            finally { Object.DestroyImmediate(caster); Object.DestroyImmediate(target); }
        }
    }
}
