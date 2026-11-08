using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class HybridSkillHitTests
    {
        private MonsterDefinition _player, _enemy;
        [SetUp] public void SetUp()
        {
            _player = ScriptableObject.CreateInstance<MonsterDefinition>();
            _enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            _player.Id = "hit-player"; _enemy.Id = "hit-enemy";
            _player.SkillProgression = BattleSkills.NativeLearnset(MapElement.Grass).Select(s => s.Id).ToArray();
            _player.Element = _enemy.Element = MapElement.Grass;
            _enemy.SkillProgression = new[] { "grass-leaf-dart" };
        }
        [TearDown] public void TearDown()
        { Object.DestroyImmediate(_player); Object.DestroyImmediate(_enemy); }
        private BattleState Battle(params string[] ids)
        {
            var skills = ids.Select(BattleSkills.Find).ToArray();
            _player.SkillProgression = ids;
            return new BattleState(_player, _enemy, false, 1, 80, 1, null,
                new MonsterStats(100000, 20, 10, 0), skills,
                enemyStats: new MonsterStats(100000, 1, 0, 0));
        }
        [Test] public void AllSixtyStatusSkillsDeclareHitBudgetsAndHitDescriptions()
        {
            var skills = BattleSkills.All.Where(s => s.Kind == SkillKind.Buff || s.Kind == SkillKind.Debuff || s.Kind == SkillKind.Shield).ToArray();
            Assert.That(skills, Has.Length.EqualTo(60));
            foreach (var skill in skills)
            {
                int expected = skill.Id == "fire-ash-renewal" ? 6 : skill.Id == "electric-ion-corrosion" ? 3 : skill.Behavior == SkillBehavior.Standard ? 3 : 2;
                Assert.That(skill.DurationHits, Is.EqualTo(expected), skill.Id);
                Assert.That(skill.Description, Does.Not.Contain("turn"), skill.Id);
            }
        }
        [Test] public void OffensiveBuffSurvivesAttacksAndDebuffsButSpendsOnlyOutgoingHits()
        {
            var battle = Battle("grass-grove-focus", "grass-thornbind", "grass-leaf-dart");
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(3));
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(3),
                "Debuffs are independent and must not replace the caster's support.");
            for (int i = 2; i >= 0; i--)
            {
                battle.Attack(false);
                Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(i));
            }
        }

        [Test] public void CastingBuffOrShieldReplacesPreviousSupportAndNeverStacks()
        {
            var battle = Battle("grass-grove-focus", "water-tide-focus",
                "grass-root-aegis", "fire-kindle");
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(3));
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.Zero);
            Assert.That(battle.GetStatusHits(false, StatusKind.Focus), Is.EqualTo(3));
            Assert.That(battle.StatusAfterPlayerAction(false).Hits(StatusKind.Empower), Is.Zero);
            Assert.That(battle.TryUseSkill(2), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Focus), Is.Zero);
            Assert.That(battle.PlayerShieldHits, Is.EqualTo(2),
                "The newly cast shield must absorb the response as usual.");
            Assert.That(battle.StatusAfterPlayerAction(false).Hits(StatusKind.Focus), Is.Zero);
            Assert.That(battle.TryUseSkill(3), Is.True);
            Assert.That(battle.PlayerShield, Is.Zero);
            Assert.That(battle.PlayerShieldHits, Is.Zero);
            Assert.That(battle.GetStatusHits(false, StatusKind.Guard), Is.EqualTo(3));
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.Zero);
            Assert.That(battle.GetStatusHits(false, StatusKind.Focus), Is.Zero);
            Assert.That(battle.StatusAfterPlayerAction(false).Shield, Is.Zero);
        }

        [Test] public void ReplacingSupportDoesNotRefundSkillUsesOrChangeAttackSkills()
        {
            var battle = Battle("grass-grove-focus", "grass-root-aegis", "grass-leaf-dart");
            int buffUses = battle.GetSkillUses(0), shieldUses = battle.GetSkillUses(1);
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.GetSkillUses(0), Is.EqualTo(buffUses-1));
            Assert.That(battle.GetSkillUses(1), Is.EqualTo(shieldUses-1));
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.Zero);
            int shieldHits = battle.PlayerShieldHits;
            Assert.That(battle.TryUseSkill(2), Is.True);
            Assert.That(battle.LastPlayerDamage, Is.GreaterThan(0));
            Assert.That(battle.PlayerShieldHits, Is.EqualTo(shieldHits-1),
                "The enemy response consumes a shield hit; attacks themselves do not clear it.");
        }
        [Test] public void SunderApplicationDoesNotSpendAnIncomingHitAndExpiresOnTwoLaterHits()
        {
            var battle = Battle("grass-eroding-roots");
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.GetStatusHits(true, StatusKind.Sunder), Is.EqualTo(2));
            battle.Attack(false);
            Assert.That(battle.GetStatusHits(true, StatusKind.Sunder), Is.EqualTo(1));
            battle.Attack(false);
            Assert.That(battle.GetStatusHits(true, StatusKind.Sunder), Is.Zero);
        }
        [Test] public void PresentationFramesKeepTheAppliedDebuffBeforeTheEnemyConsumesItsFirstHit()
        {
            var battle=Battle("grass-thornbind");
            Assert.That(battle.TryUseSkill(0),Is.True);
            var applied=battle.StatusAfterPlayerAction(true);
            Assert.That(applied.Hits(StatusKind.Weaken),Is.EqualTo(3));
            Assert.That(battle.GetStatusHits(true,StatusKind.Weaken),Is.EqualTo(2));
            battle.Attack(false);
            Assert.That(battle.GetStatusHits(true,StatusKind.Weaken),Is.EqualTo(1));
            Assert.That(applied.Hits(StatusKind.Weaken),Is.EqualTo(3),"A captured frame must not share mutable fighter arrays.");
        }
        [Test] public void PresentationFrameKeepsTheAppliedShieldBeforeEnemyAbsorption()
        {
            var battle=Battle("grass-root-aegis");
            Assert.That(battle.TryUseSkill(0),Is.True);
            var applied=battle.StatusAfterPlayerAction(false);
            Assert.That(applied.ShieldHits,Is.EqualTo(3)); Assert.That(battle.PlayerShieldHits,Is.EqualTo(2));
            Assert.That(applied.Shield-battle.PlayerShield,Is.EqualTo(battle.LastEnemyShieldAbsorbed));
        }
        [Test] public void PoisonWaitsForALaterIncomingHitAndNeverTicksOnSupportTurns()
        {
            var battle = Battle("poison-virulent-bloom", "grass-root-aegis");
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.LastPlayerPoisonDamage, Is.Zero, "Application is not a later poison trigger.");
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.EqualTo(3));
            int hp = battle.EnemyHp;
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.EnemyHp, Is.EqualTo(hp));
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.EqualTo(3));
            battle.Attack(false);
            Assert.That(battle.LastPlayerPoisonDamage, Is.EqualTo(5000));
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.EqualTo(2));
            Assert.That(battle.EnemyHp, Is.EqualTo(hp - battle.LastPlayerDamage - 5000));
        }
    }
}
