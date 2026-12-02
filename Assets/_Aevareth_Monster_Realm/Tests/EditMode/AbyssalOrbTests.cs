using System;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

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
            Assert.That(skill.PowerPercent, Is.EqualTo(160));
            Assert.That(skill.MaxUses, Is.EqualTo(12));
            Assert.That(skill.EnergyCost, Is.Zero);
            Assert.That(skill.Effects, Is.Null);
            Assert.That(skill.Behavior, Is.EqualTo(SkillBehavior.Standard));
            foreach (string id in new[] { "noctyra", "vesperbat", "divine-emberquill" })
            {
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/" + id + ".asset");
                Assert.That(monster, Is.Not.Null, id);
                Assert.That(monster.IsRetired, Is.False, id);
                Assert.That(monster.SkillProgression, Does.Contain(Id), id);
                ElementalLearnsetTests.AssertFollowsRule(monster, skill);
            }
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
        public void DamageCriticalElementAndShieldFollowTheDarkRangedRules(int critical, bool shield)
        {
            var caster = ScriptableObject.CreateInstance<MonsterDefinition>();
            var target = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                caster.Id = "orb-test-caster"; target.Id = "orb-test-target";
                caster.Element = MapElement.Dark;
                caster.SkillProgression = new[] { Id };
                target.SkillProgression = new[] { "grass-leaf-dart" };
                var skill = BattleSkills.Find(Id);
                var balance = GameBalance.Current;
                foreach (var element in Elements.All)
                {
                    target.Element = element;
                    // Seed one starts with two critical rolls below the supported 50% cap.
                    var orb = new BattleState(caster, target, false, 1, 100, 100,
                        playerStats: new MonsterStats(100000, 100, 20, critical == 0 ? 0f : .5f), equippedSkills: new[] { skill },
                        enemyStats: new MonsterStats(100000, 1, 20, 0), enemyEquipment: new[] { BattleSkills.Find("grass-leaf-dart") });
                    if (shield) ApplyRootAegisToOpponent(orb);
                    int neutral = 160 - 20 * balance.DamageDefencePercent / 100;
                    int normal = Math.Max(balance.MinimumDamage, (neutral * Elements.EffectivenessPercent(MapElement.Dark, element) + 50) / 100);
                    int resolved = critical == 0 ? normal : (normal * balance.CriticalPercent + 50) / 100;
                    for (int cast = 0; cast < 2; cast++)
                    {
                        int hp = orb.EnemyHp;
                        int remainingShield = orb.EnemyShield;
                        Assert.That(orb.PreviewSkillDamage(0), Is.EqualTo(normal), element.ToString());
                        Assert.That(orb.TryUseSkill(0), Is.True);
                        Assert.That(orb.LastPlayerCritical, Is.EqualTo(critical != 0), element.ToString());
                        Assert.That(orb.LastPlayerDamage, Is.EqualTo(shield ? 0 : resolved), element.ToString());
                        Assert.That(orb.LastPlayerShieldAbsorbed, Is.EqualTo(shield ? resolved : 0), element.ToString());
                        Assert.That(orb.EnemyShield, Is.EqualTo(remainingShield - (shield ? resolved : 0)), element.ToString());
                        Assert.That(orb.EnemyHp, Is.EqualTo(hp - (shield ? 0 : resolved)), element.ToString());
                        Assert.That(orb.GetSkillUses(0), Is.EqualTo(11 - cast));
                        Assert.That(orb.TurnNumber, Is.EqualTo(cast + 1));
                    }
                }
            }
            finally { Object.DestroyImmediate(caster); Object.DestroyImmediate(target); }
        }

        private static void ApplyRootAegisToOpponent(BattleState battle)
        {
            // Use the real shield resolver so the absorption test does not depend on enemy AI choosing a setup cast.
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof(BattleState);
            type.GetMethod("ResolveMove", flags).Invoke(battle, new[] { type.GetField("_enemy", flags).GetValue(battle),
                type.GetField("_player", flags).GetValue(battle), BattleSkills.Find("grass-root-aegis"), (object)false });
            Assert.That(battle.EnemyShield, Is.EqualTo(40000));
            Assert.That(battle.EnemyShieldHits, Is.EqualTo(4));
        }
    }
}
