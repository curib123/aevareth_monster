using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class HybridSkillHitTests
    {
        private const string Empower = "fire-kiln-heart", Shield = "grass-root-aegis", Strike = "grass-leaf-dart";
        private const string Sunder = "ice-permafrost-seal", Poison = "poison-venomglass-dart";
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
                Is.EquivalentTo(new[] { SkillType.Buff, SkillType.Debuff, SkillType.Shield }));
            foreach (var skill in skills)
            {
                Assert.That(skill.DurationHits, Is.Positive, skill.Id);
                string trigger = skill.Kind == SkillKind.Shield ? " absorbed hits" :
                    skill.Status == StatusKind.Empower || skill.Status == StatusKind.Focus || skill.Status == StatusKind.Weaken
                        ? " attacks made by the affected monster" : " hits received by the affected monster";
                Assert.That(skill.Description, Does.Contain(skill.DurationHits + trigger), skill.Id);
            }
        }
        [Test] public void OffensiveBuffSurvivesAttacksAndDebuffsButSpendsOnlyOutgoingHits()
        {
            var battle = Battle(Empower, Sunder, Strike);
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(4));
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.GetStatusHits(true, StatusKind.Sunder), Is.EqualTo(3));
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(4),
                "A status-only debuff must preserve the caster's remaining offensive hits.");
            for (int i = 3; i >= 0; i--)
            {
                Assert.That(battle.TryUseSkill(2), Is.True);
                Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(i));
            }
        }

        [Test] public void ABuffAndAShieldReplaceEachOtherAndEachCastStartsAFullBudget()
        {
            var battle = Battle(Empower, Shield);
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(4));
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.Zero, "One effect per monster: the shield replaces the buff.");
            Assert.That(battle.PlayerShieldHits, Is.EqualTo(3),
                "The newly cast shield must absorb the response as usual.");
            Assert.That(battle.StatusAfterPlayerAction(false).Hits(StatusKind.Empower), Is.Zero);
            Assert.That(battle.StatusAfterPlayerAction(false).Shield, Is.GreaterThan(0));
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(4), "The new buff receives its full budget.");
            Assert.That(battle.PlayerShield, Is.Zero, "The buff replaces the shield and its remaining protection.");
            Assert.That(battle.PlayerShieldHits, Is.Zero);
        }

        [Test] public void ReplacingSupportDoesNotRefundSkillUsesOrChangeAttackSkills()
        {
            var battle = Battle(Empower, Shield, Strike);
            int buffUses = battle.GetSkillUses(0), shieldUses = battle.GetSkillUses(1);
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.GetSkillUses(0), Is.EqualTo(buffUses-1));
            Assert.That(battle.GetSkillUses(1), Is.EqualTo(shieldUses-1));
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.Zero, "One effect per monster: the shield replaced the buff.");
            int shieldHits = battle.PlayerShieldHits;
            Assert.That(battle.TryUseSkill(2), Is.True);
            Assert.That(battle.LastPlayerDamage, Is.GreaterThan(0));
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
