using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine.UI;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class HybridSkillHitTests
    {
        private const string Empower = "fire-cinder-brand", Shield = "grass-root-aegis", Strike = "grass-leaf-dart";
        private const string Sunder = "metal-anneal-crack", Poison = "poison-venomglass-dart";
        private MonsterDefinition _player, _enemy;
        [SetUp] public void SetUp()
        {
            _player = ScriptableObject.CreateInstance<MonsterDefinition>();
            _enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            _player.Id = "hit-player"; _enemy.Id = "hit-enemy";
            _player.SkillProgression = BattleSkills.NativeLearnset(MapElement.Grass).Select(s => s.Id).ToArray();
            _player.Element = _enemy.Element = MapElement.Grass;
            _enemy.SkillProgression = new[] { Strike };
        }
        [TearDown] public void TearDown()
        { Object.DestroyImmediate(_player); Object.DestroyImmediate(_enemy); }
        private BattleState Battle(params string[] ids)
        {
            var skills = ids.Select(id =>
            {
                var skill = BattleSkills.Find(id);
                Assert.That(skill, Is.Not.Null, id);
                return skill;
            }).ToArray();
            _player.SkillProgression = ids;
            return new BattleState(_player, _enemy, false, 1, 80, 1, null,
                new MonsterStats(100000, 20, 10, 0), skills,
                enemyStats: new MonsterStats(100000, 1, 0, 0), enemyEquipment: new[] { BattleSkills.Find(Strike) });
        }
        [Test] public void ActiveStatusSkillsDescribeTheHitsThatSpendTheirBudgets()
        {
            var skills = BattleSkills.All.Where(s => s.Status != StatusKind.None || s.Kind == SkillKind.Shield).ToArray();
            Assert.That(skills.Select(skill => skill.Type).Distinct(),
                Is.EquivalentTo(new[] { SkillType.Attack, SkillType.Shield }));
            var badge = Object.Instantiate(Resources.Load<SkillStatIcon>(SkillStatIcon.ResourcePath));
            try
            {
                var show = typeof(SkillStatIcon).GetMethod("ShowSkill",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var label = badge.GetComponentInChildren<Text>();
                foreach (var skill in skills)
                {
                    Assert.That(skill.DurationHits, Is.Positive, skill.Id);
                    if (skill.Type == SkillType.Shield)
                    {
                        Assert.That(skill.Description, Does.Contain(skill.DurationHits + " absorbed hits"), skill.Id);
                        continue;
                    }
                    Assert.That((bool)show.Invoke(badge, new object[] { skill, false }), Is.True, skill.Id);
                    Assert.That(label.text, Does.Contain(skill.ApplicationChancePercent + "%"), skill.Id);
                    string measure = skill.Status == StatusKind.Empower || skill.Status == StatusKind.Focus ||
                        skill.Status == StatusKind.Weaken ? " casts" : " hits";
                    Assert.That(label.text, Does.Contain(skill.DurationHits + measure), skill.Id);
                }
            }
            finally { Object.DestroyImmediate(badge.gameObject); }
        }

        [Test] public void OffenceBuffSurvivesIncomingHitsAndSpendsOnlyTheCastersAttacks()
        {
            var battle = Battle(Empower, Shield, Strike);
            Assert.That(battle.TryUseSkill(0), Is.True);
            int budget = battle.Skills[0].DurationHits;
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(budget));
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(budget));
            for (int remaining = budget - 1; remaining >= 0; remaining--)
            {
                Assert.That(battle.TryUseSkill(2), Is.True);
                Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(remaining));
            }
        }

        [Test] public void ABuffAndAShieldKeepSeparateBudgets()
        {
            var battle = Battle(Empower, Shield, Strike);
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(2));
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(2));
            Assert.That(battle.PlayerShieldHits, Is.EqualTo(3),
                "The newly cast shield must absorb the response as usual.");
            Assert.That(battle.StatusAfterPlayerAction(false).Hits(StatusKind.Empower), Is.EqualTo(2));
            Assert.That(battle.StatusAfterPlayerAction(false).Shield, Is.GreaterThan(0));
            Assert.That(battle.TryUseSkill(2), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(1));
            Assert.That(battle.StatusAfterPlayerAction(false).ShieldHits, Is.EqualTo(3));
            Assert.That(battle.PlayerShield, Is.Positive);
            Assert.That(battle.PlayerShieldHits, Is.EqualTo(2));
        }

        [Test] public void AnAttackPassiveAndAShieldKeepTheirCastingUseCosts()
        {
            var battle = Battle(Empower, Shield, Strike);
            int buffUses = battle.GetSkillUses(0), shieldUses = battle.GetSkillUses(1);
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.GetSkillUses(0), Is.EqualTo(buffUses-1));
            Assert.That(battle.GetSkillUses(1), Is.EqualTo(shieldUses-1));
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(2));
            int shieldHits = battle.PlayerShieldHits;
            Assert.That(battle.TryUseSkill(2), Is.True);
            Assert.That(battle.LastPlayerDamage, Is.GreaterThan(0));
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(1));
            Assert.That(battle.PlayerShieldHits, Is.EqualTo(shieldHits-1),
                "The enemy response consumes a shield hit; attacks themselves do not clear it.");
        }
        [Test] public void SunderApplicationDoesNotSpendAnIncomingHitAndExpiresOnThreeLaterHits()
        {
            var battle = Battle(Sunder, Strike);
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.GetStatusHits(true, StatusKind.Sunder), Is.EqualTo(3));
            for (int hits = 2; hits >= 0; hits--)
            {
                Assert.That(battle.TryUseSkill(1), Is.True);
                Assert.That(battle.GetStatusHits(true, StatusKind.Sunder), Is.EqualTo(hits));
            }
        }
        [Test] public void PresentationFramesKeepTheAppliedDebuffBeforeTheEnemyConsumesItsFirstHit()
        {
            var battle = Battle("grass-thornbind");
            int budget = battle.Skills[0].DurationHits;
            Assert.That(battle.TryUseSkill(0), Is.True);
            var applied = battle.StatusAfterPlayerAction(true);
            Assert.That(applied.Hits(StatusKind.Weaken), Is.EqualTo(budget));
            Assert.That(battle.GetStatusHits(true, StatusKind.Weaken), Is.EqualTo(budget - 1));
            battle.Attack(false);
            Assert.That(battle.GetStatusHits(true, StatusKind.Weaken), Is.Zero);
            Assert.That(applied.Hits(StatusKind.Weaken), Is.EqualTo(budget), "The frame must not share mutable fighter arrays.");
        }
        [Test] public void PresentationFrameKeepsTheAppliedShieldBeforeEnemyAbsorption()
        {
            var battle=Battle(Shield);
            Assert.That(battle.TryUseSkill(0),Is.True);
            var applied=battle.StatusAfterPlayerAction(false);
            Assert.That(applied.ShieldHits,Is.EqualTo(4)); Assert.That(battle.PlayerShieldHits,Is.EqualTo(3));
            Assert.That(applied.Shield-battle.PlayerShield,Is.EqualTo(battle.LastEnemyShieldAbsorbed));
        }
        [Test] public void PoisonWaitsForALaterIncomingHitAndNeverTicksOnSupportTurns()
        {
            _enemy.Element = MapElement.Poison;
            var battle = Battle(Poison, Shield, Strike);
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.LastPlayerPoisonDamage, Is.Zero, "Application is not a later poison trigger.");
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.EqualTo(3));
            int hp = battle.EnemyHp;
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.EnemyHp, Is.EqualTo(hp));
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.EqualTo(3));
            Assert.That(battle.TryUseSkill(2), Is.True);
            Assert.That(battle.LastPlayerPoisonDamage, Is.EqualTo(5000));
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.EqualTo(2));
            Assert.That(battle.EnemyHp, Is.EqualTo(hp - battle.LastPlayerDamage - 5000));
        }
    }
}
