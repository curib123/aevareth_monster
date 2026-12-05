using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class TacticalBattleTests
    {
        private readonly List<MonsterDefinition> _monsters = new List<MonsterDefinition>();

        [TearDown]
        public void TearDown()
        {
            foreach (MonsterDefinition monster in _monsters) Object.DestroyImmediate(monster);
            _monsters.Clear();
        }

        [Test]
        public void CrossElementDamageUsesTheEquippedMovesElementAndDefenceSnapshot()
        {
            MonsterDefinition player = Monster(MapElement.Grass, 1000, 32);
            MonsterDefinition enemy = Monster(MapElement.Fire, 1000, 1);
            enemy.Defence = 10;
            BattleSkill move = Skill("water-pressure-needle");
            player.SkillProgression = new[] { move.Id };
            var battle = new BattleState(player, enemy, false, 0, 1, 1, null,
                new MonsterStats(1000, 32, 0, 0f), new[] { move });
            // Pressure Needle's 90% rounds to 29. Piercing halves defence before the 50% reduction.
            // The resulting 27 at 75% Water effectiveness against Fire rounds to 20.
            const int expected = 20;
            Assert.That(battle.PreviewSkillDamage(0), Is.EqualTo(expected));
            battle.TryUseSkill(0);
            Assert.That(battle.LastPlayerDamage, Is.EqualTo(expected));
            Assert.That(battle.LastPlayerSkill, Is.SameAs(move));
            enemy.Defence = int.MaxValue;
            Assert.That(battle.PreviewSkillDamage(0), Is.EqualTo(expected), "Definitions cannot mutate an active combat snapshot.");
        }

        [Test]
        public void AnAttackPassiveAddsNoExtraDamageOrHealing()
        {
            var empower = Skill("fire-cinder-brand");
            var player = MonsterWithSkill(MapElement.Fire, 1000, 100, empower);
            player.Passive = PassiveKind.Renewal;
            var enemy = Monster(MapElement.Fire, 1000, 1);
            enemy.SkillProgression = new[] { empower.Id };
            var stats = new MonsterStats(1000, 100, 0, 0);
            var battle = new BattleState(player, enemy, false, 1, 1, 1, 200,
                stats, new[] { empower }, enemyEquipment: new[] { empower });
            var control = new BattleState(player, enemy, false, 0, 1, 1, 200,
                stats, new[] { empower }, enemyEquipment: new[] { empower });
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(control.TryUseSkill(0), Is.True);
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(empower.DurationHits));
            Assert.That(control.GetStatusHits(false, StatusKind.Empower), Is.Zero);
            Assert.That(battle.LastPlayerDamage, Is.Positive.And.EqualTo(control.LastPlayerDamage));
            Assert.That(battle.LastPlayerHealing, Is.Positive.And.EqualTo(control.LastPlayerHealing));
            Assert.That(battle.EnemyHp, Is.EqualTo(control.EnemyHp));
        }

        [Test]
        public void ShieldAbsorbsAnIncomingHitAndExpiresAfterItsFiniteDuration()
        {
            BattleSkill shield = Skill("grass-root-aegis");
            var battle = new BattleState(MonsterWithSkill(MapElement.Grass, 2000, 8, shield),
                Monster(MapElement.Grass, 20000, 10), false, 0, shield.UnlockLevel, 1,
                equippedSkills: new[] { shield }, enemyEquipment: new[] { Skill("grass-leaf-dart") });
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.LastEnemyShieldAbsorbed, Is.GreaterThan(0));
            Assert.That(battle.PlayerHp, Is.EqualTo(battle.PlayerMaxHp));
            Assert.That(battle.PlayerShield, Is.GreaterThan(0));
            for (int hits = shield.DurationHits - 1; hits > 0; hits--)
            {
                Assert.That(battle.PlayerShieldHits, Is.EqualTo(hits));
                battle.Attack(false);
                Assert.That(battle.LastEnemyShieldAbsorbed, Is.GreaterThan(0));
            }
            Assert.That(battle.PlayerShield, Is.Zero);
            Assert.That(battle.PlayerShieldTurns, Is.Zero);
            Assert.That(battle.PlayerShieldHits, Is.Zero);
        }

        [Test]
        public void MovesRepeatOnConsecutiveTurnsUntilTheirUsesRunOut()
        {
            // Seed Lance previously had a one-turn cooldown; skills now have none.
            BattleSkill move = BattleSkills.Find("grass-seed-lance");
            var battle = new BattleState(MonsterWithSkill(MapElement.Grass, 20000, 8, move), Monster(MapElement.Grass, 20000, 1),
                false, 0, 40, 1, null, new MonsterStats(20000, 8, 0, 0f), new[] { move });
            for (int cast = 1; cast <= move.MaxUses; cast++)
            {
                Assert.That(battle.CanUseSkill(0), Is.True, "cast " + cast);
                int turn = battle.TurnNumber;
                Assert.That(battle.TryUseSkill(0), Is.True, "cast " + cast);
                Assert.That(battle.TurnNumber, Is.EqualTo(turn + 1));
                Assert.That(battle.GetSkillUses(0), Is.EqualTo(move.MaxUses - cast));
            }
            Assert.That(battle.IsOver, Is.False);
            int depletedTurn = battle.TurnNumber, hp = battle.PlayerHp;
            Assert.That(battle.CanUseSkill(0), Is.False);
            Assert.That(battle.TryUseSkill(0), Is.False, "A depleted move is rejected without taking a turn.");
            Assert.That(battle.TurnNumber, Is.EqualTo(depletedTurn));
            Assert.That(battle.PlayerHp, Is.EqualTo(hp));
        }

        [Test]
        public void CriticalHitUsesTheSeedAndReportsItsActualDamage()
        {
            var battle = new BattleState(Monster(MapElement.Grass, 1000, 40), Monster(MapElement.Grass, 1000, 1),
                false, 1, 1, 1, null, new MonsterStats(1000, 40, 0, 0.5f));
            int normal = battle.PreviewSkillDamage(0);
            battle.TryUseSkill(0);
            Assert.That(battle.LastPlayerCritical, Is.True);
            Assert.That(battle.LastPlayerDamage, Is.EqualTo((normal * 3 + 1) / 2));
            Assert.That(battle.LastEnemyActed, Is.True);
        }

        [Test]
        public void PoisonCanKnockOutBeforeTheEnemyRetaliatesAndClearsAtBattleEnd()
        {
            BattleSkill poison = BattleSkills.All.First(skill => skill.Status == StatusKind.Poison);
            MonsterDefinition player = MonsterWithSkill(MapElement.Grass, 1000, 8, poison);
            MonsterDefinition enemy = Monster(MapElement.Poison, 100, 500);
            var battle = new BattleState(player, enemy,
                false, 1, 10, 1, null, new MonsterStats(1000, 8, 0, 0f), new[] { poison });
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.LastPlayerPoisonDamage, Is.Zero);
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.EqualTo(poison.DurationHits));
            BattleSnapshot saved = Snapshot(battle);
            saved.enemy.hp = 9; // The later 8-damage hit leaves 1 HP for poison to finish.
            battle = Restore(saved, player, enemy);
            int playerHp = battle.PlayerHp;
            battle.Attack(false);
            Assert.That(battle.Victory, Is.True);
            Assert.That(battle.LastPlayerPoisonDamage, Is.EqualTo(1));
            Assert.That(battle.LastEnemyActed, Is.False);
            Assert.That(battle.PlayerHp, Is.EqualTo(playerHp));
            Assert.That(battle.EnemyStatusSummary, Is.Empty);
            Assert.That(battle.PlayerStatusSummary, Is.Empty);
        }

        [Test]
        public void RenewalHealingIsCappedPerDamagingHitAndDoesNotOverheal()
        {
            MonsterDefinition player = Monster(MapElement.Grass, 1000, 100);
            player.Passive = PassiveKind.Renewal;
            var injured = new BattleState(player, Monster(MapElement.Grass, 100, 1), false, 0, 1, 1, 100);
            injured.Attack(false);
            Assert.That(injured.LastPlayerHealing, Is.EqualTo(30));
            Assert.That(injured.PlayerHp, Is.EqualTo(130));
            var nearlyFull = new BattleState(player, Monster(MapElement.Grass, 100, 1), false, 0, 1, 1, 995);
            nearlyFull.Attack(false);
            Assert.That(nearlyFull.LastPlayerHealing, Is.EqualTo(5));
            Assert.That(nearlyFull.PlayerHp, Is.EqualTo(1000));
            var overkill=new BattleState(player,Monster(MapElement.Grass,1,1),false,0,1,1,100);overkill.Attack(false);
            Assert.That(overkill.LastPlayerDamage,Is.EqualTo(1));Assert.That(overkill.LastPlayerHealing,Is.Zero);
        }

        [Test]
        public void SiphonUsesDamageActuallyDealtRatherThanOverkill()
        {
            MonsterDefinition player = Monster(MapElement.Grass, 1000, int.MaxValue);
            player.Passive = PassiveKind.Siphon;
            var battle = new BattleState(player, Monster(MapElement.Grass, 10, 1), false, 0, 1, 1, 100);
            battle.Attack(false);
            Assert.That(battle.LastPlayerDamage, Is.EqualTo(10));
            Assert.That(battle.LastPlayerHealing, Is.EqualTo(2));
            Assert.That(battle.PlayerHp, Is.EqualTo(102));
        }

        [Test]
        public void EnemyUsesThePreviouslyDisplayedIntentAndSpendsItsOwnCast()
        {
            var battle = new BattleState(Monster(MapElement.Grass, 10000, 1), Monster(MapElement.Water, 10000, 4), false, 0);
            BattleSkill intended = battle.EnemyIntentSkill;
            Assert.That(intended, Is.Not.Null);
            Assert.That(battle.EnemyIntent, Does.Contain(intended.DisplayName));
            battle.Attack(false);
            Assert.That(battle.LastEnemySkill, Is.SameAs(intended));
            Assert.That(Snapshot(battle).enemyMoves.Single(move => move.id == intended.Id).uses,
                Is.EqualTo(intended.MaxUses - 1));
        }

        [Test]
        public void DuplicateEquipmentIsRejectedAtTheBattleBoundary()
        {
            MonsterDefinition player = Monster(MapElement.Grass, 1000, 8);
            MonsterDefinition enemy = Monster(MapElement.Fire, 1000, 1);
            BattleSkill first = Skill("grass-leaf-dart");
            Assert.Throws<ArgumentException>(() => new BattleState(player, enemy, false, 0, 1, 1, null, null, new[] { first, first }));
        }

        [Test]
        public void ShieldBreakConsumesItsCapacityBeforeHealthAndClearsItsTimer()
        {
            BattleSkill shield = Skill("grass-root-aegis"), strike = Skill("grass-leaf-dart");
            var battle = new BattleState(MonsterWithSkill(MapElement.Grass, 1000, 8, shield),
                MonsterWithSkill(MapElement.Grass, 10000, 1000, strike), false, 0, shield.UnlockLevel, 1,
                playerStats: new MonsterStats(1000, 8, 0, 0f), equippedSkills: new[] { shield }, enemyEquipment: new[] { strike });
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.LastEnemyShieldAbsorbed, Is.EqualTo(400));
            Assert.That(battle.LastEnemyDamage, Is.GreaterThan(0));
            Assert.That(battle.PlayerHp, Is.EqualTo(1000 - battle.LastEnemyDamage));
            Assert.That(battle.PlayerShield, Is.Zero);
            Assert.That(battle.PlayerShieldTurns, Is.Zero);
            Assert.That(battle.PlayerShieldHits, Is.Zero);
        }

        [Test]
        public void WeakeningReducesRetaliationAndExpiresWithoutStackingForever()
        {
            MonsterDefinition player = Monster(MapElement.Grass, 5000, 20);
            MonsterDefinition enemy = Monster(MapElement.Grass, 5000, 20);
            BattleSkill weaken = Skill("grass-thornbind"), strike = Skill("grass-leaf-dart");
            player.SkillProgression = new[] { weaken.Id };
            var debuffed = new BattleState(player, enemy, false, 1, weaken.UnlockLevel, 1, null,
                new MonsterStats(5000, 20, 0, 0f), new[] { weaken }, enemyEquipment: new[] { strike });
            var control = new BattleState(player, enemy, false, 1, weaken.UnlockLevel, 1, enemyEquipment: new[] { strike });
            Assert.That(debuffed.TryUseSkill(0), Is.True);
            control.Attack(false);
            Assert.That(debuffed.LastPlayerDebuffApplied, Is.True);
            Assert.That(debuffed.LastEnemyDamage, Is.LessThan(control.LastEnemyDamage));
            for (int hits = weaken.DurationHits - 1; hits > 0; hits--)
            {
                Assert.That(debuffed.GetStatusHits(true, StatusKind.Weaken), Is.EqualTo(hits));
                debuffed.Attack(false);
                Assert.That(debuffed.LastEnemyDamage, Is.LessThan(control.LastEnemyDamage));
            }
            Assert.That(debuffed.GetStatusHits(true, StatusKind.Weaken), Is.Zero);
            debuffed.Attack(false);
            Assert.That(debuffed.LastEnemyDamage, Is.EqualTo(control.LastEnemyDamage));
        }

        [Test]
        public void PoisonTicksOnlyForItsBoundedDurationAndNeverTriggersHitHealing()
        {
            MonsterDefinition player = Monster(MapElement.Poison, 5000, 8);
            player.Passive = PassiveKind.Renewal;
            BattleSkill poison = Skill("poison-venomglass-dart");
            player.SkillProgression = new[] { poison.Id };
            var battle = new BattleState(player, Monster(MapElement.Poison, 5000, 1), false, 1, poison.UnlockLevel, 1, 500,
                new MonsterStats(5000, 8, 0, 0f), new[] { poison });
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.LastPlayerDebuffApplied, Is.True);
            Assert.That(battle.LastPlayerPoisonDamage, Is.Zero);
            for (int i = 0; i < poison.DurationHits; i++)
            {
                battle.Attack(false);
                Assert.That(battle.LastPlayerPoisonDamage, Is.EqualTo(250));
                Assert.That(battle.LastPlayerHealing, Is.EqualTo(2), "Renewal counts only the eight direct damage.");
            }
            battle.Attack(false);
            Assert.That(battle.LastPlayerPoisonDamage, Is.Zero);
            Assert.That(battle.GetStatusTurns(true, StatusKind.Poison), Is.Zero);
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.Zero);
        }

        [Test]
        public void MomentumNeverRefillsMoveUsesOnAttackOrShieldTurns()
        {
            MonsterDefinition player = Monster(MapElement.Grass, 1000, 8);
            player.Passive = PassiveKind.Momentum;
            var damaging = new BattleState(player, Monster(MapElement.Grass, 10000, 1), false, 0);
            damaging.TryUseSkill(0);
            Assert.That(damaging.GetSkillUses(0), Is.EqualTo(damaging.Skills[0].MaxUses-1));
            var shield = Skill("grass-root-aegis");
            player.SkillProgression = new[] { shield.Id };
            var guarded = new BattleState(player, Monster(MapElement.Grass, 10000, 1), false, 0, shield.UnlockLevel, 1,
                equippedSkills: new[] { shield });
            Assert.That(guarded.TryUseSkill(0), Is.True);
            Assert.That(guarded.StatusAfterPlayerAction(false).Shield, Is.Positive);
            Assert.That(guarded.GetSkillUses(0), Is.EqualTo(shield.MaxUses - 1));
        }

        [Test]
        public void StonehideReducesIncomingDamageByTenPercent()
        {
            MonsterDefinition player = Monster(MapElement.Grass, 1000, 8);
            MonsterDefinition enemy = Monster(MapElement.Grass, 10000, 20);
            var control = new BattleState(player, enemy, false, 0);
            player.Passive = PassiveKind.Stonehide;
            var guarded = new BattleState(player, enemy, false, 0);
            control.Attack(false);
            guarded.Attack(false);
            Assert.That(guarded.LastEnemyDamage, Is.EqualTo((control.LastEnemyDamage * 90 + 50) / 100));
        }

        [Test]
        public void PrecisionAndFocusAddPercentagePointsAndLastStandUsesInjuredHealth()
        {
            BattleSkill focus = Skill("air-featherfan-flurry");
            MonsterDefinition player = MonsterWithSkill(MapElement.Air, 1000, 100, focus);
            player.Passive = PassiveKind.Precision;
            var focused = new BattleState(player, Monster(MapElement.Water, 10000, 1), false, 1, focus.UnlockLevel, 1,
                equippedSkills: new[] { focus });
            Assert.That(focused.PlayerCriticalChance, Is.EqualTo(0.1f).Within(0.001f));
            Assert.That(focused.TryUseSkill(0), Is.True);
            Assert.That(focused.PlayerCriticalChance, Is.EqualTo(0.1f + focus.SupportCriticalPoints / 100f).Within(0.001f));
            Assert.That(focused.GetStatusHits(false, StatusKind.Focus), Is.EqualTo(focus.DurationHits));

            BattleSkill strike = Skill("water-pressure-needle");
            player = MonsterWithSkill(MapElement.Water, 1000, 100, strike);
            player.Passive = PassiveKind.LastStand;
            var enemy = Monster(MapElement.Water, 10000, 1);
            var full = new BattleState(player, enemy, false, 0, 1, 1, equippedSkills: new[] { strike });
            var injured = new BattleState(player, enemy, false, 0, 1, 1, 300, equippedSkills: new[] { strike });
            Assert.That(injured.PreviewSkillDamage(0), Is.EqualTo(full.PreviewSkillDamage(0) * 120 / 100));
        }

        [Test]
        public void RetreatClearsAllTemporaryStatusesAndShields()
        {
            BattleSkill shield = Skill("grass-root-aegis"), weaken = Skill("grass-thornbind");
            var player = Monster(MapElement.Grass, 1000, 8);
            player.SkillProgression = new[] { weaken.Id, shield.Id };
            var battle = new BattleState(player, Monster(MapElement.Grass, 10000, 1), false, 1, shield.UnlockLevel, 1,
                equippedSkills: new[] { weaken, shield }, enemyEquipment: new[] { Skill("grass-leaf-dart") });
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.PlayerShield, Is.GreaterThan(0));
            Assert.That(battle.GetStatusHits(true, StatusKind.Weaken), Is.Positive);
            battle.Retreat();
            Assert.That(battle.PlayerShield, Is.Zero);
            Assert.That(battle.PlayerShieldHits, Is.Zero);
            Assert.That(battle.GetStatusHits(true, StatusKind.Weaken), Is.Zero);
            Assert.That(battle.PlayerStatusSummary, Is.Empty);
            Assert.That(battle.EnemyStatusSummary, Is.Empty);
        }

        [TestCase(PassiveKind.Renewal)]
        [TestCase(PassiveKind.Siphon)]
        [TestCase(PassiveKind.Momentum)]
        public void ACompletelyShieldedAttackCannotFarmAHitPassive(PassiveKind passive)
        {
            BattleSkill strike = Skill("grass-leaf-dart"), shield = Skill("grass-root-aegis");
            MonsterDefinition player = Monster(MapElement.Grass, 1000000, 100);
            player.Passive = passive;
            player.SkillProgression = new[] { strike.Id, shield.Id };
            var defender = MonsterWithSkill(MapElement.Grass, 1000, 1, shield);
            var battle = new BattleState(player, defender, false, 0, shield.UnlockLevel, shield.UnlockLevel, 1000,
                new MonsterStats(1000000, 100, 0, 0), new[] { strike, shield },
                enemyStats: new MonsterStats(1000, 1, 0, 0), enemyEquipment: new[] { shield });
            BattleSnapshot saved = Snapshot(battle);
            saved.enemy.hp = 400;
            battle = Restore(saved, player, defender);
            Assert.That(battle.EnemyIntentSkill, Is.SameAs(shield));
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.EnemyShield, Is.GreaterThan(0));
            int uses = battle.GetSkillUses(0), health = battle.PlayerHp;
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.LastPlayerDamage, Is.Zero);
            Assert.That(battle.LastPlayerShieldAbsorbed, Is.GreaterThan(0));
            Assert.That(battle.LastPlayerHealing, Is.Zero);
            Assert.That(battle.PlayerHpAfterPlayerAction, Is.EqualTo(health));
            Assert.That(battle.GetSkillUses(0), Is.EqualTo(uses - 1));
        }

        [Test]
        public void PoisonAgainstExtremeStonehideHealthDoesNotOverflow()
        {
            MonsterDefinition enemy = Monster(MapElement.Poison, int.MaxValue, 1);
            enemy.Passive = PassiveKind.Stonehide;
            BattleSkill poison = Skill("poison-venomglass-dart");
            var battle = new BattleState(MonsterWithSkill(MapElement.Poison, 1000, 8, poison), enemy, false, 1,
                poison.UnlockLevel, 1, null, new MonsterStats(1000, 8, 0, 0f), new[] { poison });
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.LastPlayerDebuffApplied, Is.True);
            Assert.That(battle.LastPlayerPoisonDamage, Is.Zero);
            battle.Attack(false);
            Assert.That(battle.LastPlayerPoisonDamage, Is.EqualTo((int)(((long)int.MaxValue / 20L * 90L + 50L) / 100L)));
            Assert.That(battle.EnemyHp, Is.GreaterThan(0));
        }

        [Test]
        public void SaturatedGuardianHealthStillProtectsItsRecoveryBelowThreeQuarters()
        {
            var player = Monster(MapElement.Grass, 100000, 1);
            var enemy = Monster(MapElement.Grass, int.MaxValue, 10);
            BattleSkill strike = Skill("grass-leaf-dart"), shield = Skill("grass-root-aegis");
            enemy.SkillProgression = new[] { strike.Id, shield.Id };
            var battle = new BattleState(player, enemy, false, 0, 1, shield.UnlockLevel,
                enemyStats: new MonsterStats(int.MaxValue, 10, 0, 0), strategy: EnemyStrategy.Guardian,
                enemyEquipment: new[] { strike, shield });
            BattleSnapshot saved = Snapshot(battle);
            saved.enemy.hp = int.MaxValue / 2;

            BattleState resumed = Restore(saved, player, enemy);

            Assert.That(resumed.EnemyIntentSkill.Kind, Is.EqualTo(SkillKind.Shield),
                "A Guardian at half HP must keep its shield priority even when its maximum HP saturates.");
        }

        [Test]
        public void SaturatedCombinedHealthAndShieldDoesNotInventALethalAttack()
        {
            var player = Monster(MapElement.Grass, int.MaxValue, 1);
            var enemy = Monster(MapElement.Grass, 1000, 1);
            BattleSkill strike = Skill("grass-leaf-dart"), shield = Skill("grass-root-aegis");
            enemy.SkillProgression = new[] { strike.Id, shield.Id };
            var battle = new BattleState(player, enemy, false, 0, 1, shield.UnlockLevel,
                enemyStats: MonsterStats.For(enemy, 1), enemyEquipment: new[] { strike, shield }, strategy: EnemyStrategy.Guardian);
            BattleSnapshot saved = Snapshot(battle);
            saved.enemy.hp = 400;
            saved.player.shield = int.MaxValue / 3;
            saved.player.shieldTurns = 1;
            saved.turn = 1;

            BattleState resumed = Restore(saved, player, enemy);

            Assert.That(resumed.EnemyIntentSkill.Kind, Is.EqualTo(SkillKind.Shield),
                "An attack cannot finish a target whose combined HP and shield exceed int.MaxValue.");
        }

        private static BattleSkill Skill(string id)
        {
            BattleSkill skill = BattleSkills.Find(id);
            Assert.That(skill, Is.Not.Null, id);
            return skill;
        }

        private static BattleSnapshot Snapshot(BattleState battle) => (BattleSnapshot)typeof(BattleState)
            .GetMethod("CaptureSnapshot", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(battle, null);

        private static BattleState Restore(BattleSnapshot saved, MonsterDefinition player, MonsterDefinition enemy) =>
            (BattleState)typeof(BattleState).GetMethod("RestoreSnapshot", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { saved, player, enemy,
                    new MonsterStats(saved.playerStats.hp, saved.playerStats.offence, saved.playerStats.defence, saved.playerStats.critical) });

        private MonsterDefinition Monster(MapElement element, int hp, int attack)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            monster.Id = monster.DisplayName = element.ToString();
            monster.Element = element;
            monster.SkillProgression = BattleSkills.ForElement(element).Select(skill => skill.Id).ToArray();
            monster.MaxHp = hp;
            monster.Attack = attack;
            monster.Defence = monster.CritPercent = 0;
            monster.Passive = PassiveKind.None;
            _monsters.Add(monster);
            return monster;
        }

        private MonsterDefinition MonsterWithSkill(MapElement element, int hp, int attack, BattleSkill skill)
        {
            var monster = Monster(element, hp, attack);
            monster.SkillProgression = new[] { skill.Id };
            return monster;
        }
    }
}
