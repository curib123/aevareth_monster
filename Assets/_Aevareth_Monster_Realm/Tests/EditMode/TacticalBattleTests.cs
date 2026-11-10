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
            BattleSkill move = BattleSkills.ForElement(MapElement.Water)[0];
            player.SkillProgression = new[] { move.Id };
            var battle = new BattleState(player, enemy, false, 0, 1, 1, null,
                new MonsterStats(1000, 32, 0, 0f), new[] { move });
            // 32 * 125% = 40, then 5 defence, then water vs fire is 75%.
            const int expected = 26;
            Assert.That(battle.PreviewSkillDamage(0), Is.EqualTo(expected));
            battle.TryUseSkill(0);
            Assert.That(battle.LastPlayerDamage, Is.EqualTo(expected));
            Assert.That(battle.LastPlayerSkill, Is.SameAs(move));
            enemy.Defence = int.MaxValue;
            Assert.That(battle.PreviewSkillDamage(0), Is.EqualTo(expected), "Definitions cannot mutate an active combat snapshot.");
        }

        [Test]
        public void RarityAdvantageAppliesOnlyWhenAttackerOutranksDefenderAndNeverForAncientGuardians()
        {
            BattleSkill move = BattleSkills.ForElement(MapElement.Grass)[0];
            int Damage(MonsterType attackerType, MonsterType defenderType)
            {
                MonsterDefinition player = Monster(MapElement.Grass, 1000, 100);
                MonsterDefinition enemy = Monster(MapElement.Grass, 1000, 1);
                player.Type = attackerType; enemy.Type = defenderType;
                var battle = new BattleState(player, enemy, false, 0, 1, 1, null,
                    new MonsterStats(1000, 100, 0, 0f), new[] { move });
                return battle.PreviewSkillDamage(0);
            }
            int commonBase = Damage(MonsterType.Common, MonsterType.Common);
            // One-tier and two-tier advantages match GameBalance.RarityAdvantageOneTierPercent/TwoTierPercent exactly.
            Assert.That(Damage(MonsterType.Rare, MonsterType.Common), Is.EqualTo((commonBase * 108 + 50) / 100));
            Assert.That(Damage(MonsterType.Legendary, MonsterType.Rare), Is.EqualTo((commonBase * 108 + 50) / 100));
            Assert.That(Damage(MonsterType.Legendary, MonsterType.Common), Is.EqualTo((commonBase * 112 + 50) / 100));
            // Equal rarity, and a lower-rarity attacker, never change damage.
            Assert.That(Damage(MonsterType.Rare, MonsterType.Rare), Is.EqualTo(commonBase));
            Assert.That(Damage(MonsterType.Legendary, MonsterType.Legendary), Is.EqualTo(commonBase));
            Assert.That(Damage(MonsterType.Common, MonsterType.Rare), Is.EqualTo(commonBase));
            Assert.That(Damage(MonsterType.Common, MonsterType.Legendary), Is.EqualTo(commonBase));
            Assert.That(Damage(MonsterType.Rare, MonsterType.Legendary), Is.EqualTo(commonBase));
            // An Ancient Guardian on either side is excluded entirely, regardless of the opposing rarity.
            Assert.That(Damage(MonsterType.Legendary, MonsterType.AncientGuardian), Is.EqualTo(commonBase));
            Assert.That(Damage(MonsterType.AncientGuardian, MonsterType.Common), Is.EqualTo(commonBase));
        }

        [Test]
        public void BuffsDoNotDamageOrTriggerHealingPassives()
        {
            MonsterDefinition player = Monster(MapElement.Grass, 1000, 8);
            player.Passive = PassiveKind.Renewal;
            player.SkillProgression = new[] { BattleSkills.ForElement(player.Element)[2].Id };
            var battle = new BattleState(player, Monster(MapElement.Grass, 1000, 1), false, 0, 1, 1, 200);
            int enemyHp = battle.EnemyHp;
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.LastPlayerDamage, Is.Zero);
            Assert.That(battle.LastPlayerHealing, Is.Zero);
            Assert.That(battle.EnemyHp, Is.EqualTo(enemyHp));
            Assert.That(battle.PlayerHp, Is.LessThanOrEqualTo(200));
            Assert.That(battle.PlayerStatusSummary, Is.Not.Empty);
        }

        [Test]
        public void ShieldAbsorbsAnIncomingHitAndExpiresAfterItsFiniteDuration()
        {
            MonsterDefinition player = Monster(MapElement.Grass, 2000, 8);
            player.SkillProgression = new[] { BattleSkills.ForElement(player.Element)[3].Id };
            var battle = new BattleState(player, Monster(MapElement.Grass, 20000, 10), false, 0);
            BattleSkill shield = battle.Skills[0];
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.LastEnemyShieldAbsorbed, Is.GreaterThan(0));
            Assert.That(battle.PlayerHp, Is.EqualTo(battle.PlayerMaxHp));
            Assert.That(battle.PlayerShield, Is.GreaterThan(0));
            for (int turn = 0; turn < shield.DurationTurns; turn++) battle.Attack(false);
            Assert.That(battle.PlayerShield, Is.Zero);
            Assert.That(battle.PlayerShieldTurns, Is.Zero);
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
                false, 0, 10, 1, null, new MonsterStats(1000, 8, 0, 0f), new[] { poison });
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.LastPlayerPoisonDamage, Is.Zero);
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
        public void EnemyUsesThePreviouslyDisplayedIntentAndItsOwnEnergy()
        {
            var battle = new BattleState(Monster(MapElement.Grass, 10000, 1), Monster(MapElement.Water, 10000, 4), false, 0);
            BattleSkill intended = battle.EnemyIntentSkill;
            Assert.That(intended, Is.Not.Null);
            Assert.That(battle.EnemyIntent, Does.Contain(intended.DisplayName));
            battle.Attack(false);
            Assert.That(battle.LastEnemySkill, Is.SameAs(intended));
            Assert.That(battle.EnemyEnergy, Is.EqualTo(60 - intended.EnergyCost));
        }

        [Test]
        public void DuplicateEquipmentIsRejectedAtTheBattleBoundary()
        {
            MonsterDefinition player = Monster(MapElement.Grass, 1000, 8);
            MonsterDefinition enemy = Monster(MapElement.Fire, 1000, 1);
            BattleSkill first = BattleSkills.ForElement(MapElement.Grass)[0];
            Assert.Throws<ArgumentException>(() => new BattleState(player, enemy, false, 0, 1, 1, null, null, new[] { first, first }));
        }

        [Test]
        public void ShieldBreakConsumesItsCapacityBeforeHealthAndClearsItsTimer()
        {
            var battle = new BattleState(MonsterWithSkill(MapElement.Grass, 1000, 8, BattleSkills.ForElement(MapElement.Grass)[3]),
                MonsterWithSkill(MapElement.Grass, 10000, 200, BattleSkills.ForElement(MapElement.Grass)[1]), false, 0);
            battle.TryUseSkill(0);
            Assert.That(battle.LastEnemyShieldAbsorbed, Is.EqualTo(300));
            Assert.That(battle.LastEnemyDamage, Is.GreaterThan(0));
            Assert.That(battle.PlayerHp, Is.EqualTo(1000 - battle.LastEnemyDamage));
            Assert.That(battle.PlayerShield, Is.Zero);
            Assert.That(battle.PlayerShieldTurns, Is.Zero);
        }

        [Test]
        public void WeakeningReducesRetaliationAndExpiresWithoutStackingForever()
        {
            MonsterDefinition player = Monster(MapElement.Grass, 5000, 20);
            MonsterDefinition enemy = Monster(MapElement.Grass, 5000, 20);
            BattleSkill weaken = BattleSkills.NativeLearnset(MapElement.Grass)[4];
            player.SkillProgression = new[] { weaken.Id };
            var debuffed = new BattleState(player, enemy, false, 0, 10, 1, null,
                new MonsterStats(5000, 20, 0, 0f), new[] { weaken });
            var control = new BattleState(player, enemy, false, 0);
            debuffed.TryUseSkill(0);
            control.Attack(false);
            Assert.That(debuffed.LastEnemyDamage, Is.LessThan(control.LastEnemyDamage));
            for (int i = 0; i < weaken.DurationTurns; i++) debuffed.Attack(false);
            Assert.That(debuffed.GetStatusTurns(true, StatusKind.Weaken), Is.Zero);
        }

        [Test]
        public void PoisonTicksOnlyForItsBoundedDurationAndNeverTriggersHitHealing()
        {
            MonsterDefinition player = Monster(MapElement.Poison, 5000, 8);
            player.Passive = PassiveKind.Renewal;
            BattleSkill poison = BattleSkills.NativeLearnset(MapElement.Poison)[4];
            player.SkillProgression = new[] { poison.Id };
            var battle = new BattleState(player, Monster(MapElement.Poison, 5000, 1), false, 0, 10, 1, 500,
                new MonsterStats(5000, 8, 0, 0f), new[] { poison });
            battle.TryUseSkill(0);
            Assert.That(battle.LastPlayerPoisonDamage, Is.Zero);
            for (int i = 0; i < poison.DurationHits; i++)
            {
                battle.Attack(false);
                Assert.That(battle.LastPlayerPoisonDamage, Is.EqualTo(250));
                Assert.That(battle.LastPlayerHealing, Is.LessThanOrEqualTo(30));
            }
            battle.Attack(false);
            Assert.That(battle.LastPlayerPoisonDamage, Is.Zero);
            Assert.That(battle.GetStatusTurns(true, StatusKind.Poison), Is.Zero);
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.Zero);
        }

        [Test]
        public void MomentumNeverRefillsMoveUsesOnDamagingOrSupportTurns()
        {
            MonsterDefinition player = Monster(MapElement.Grass, 1000, 8);
            player.Passive = PassiveKind.Momentum;
            var damaging = new BattleState(player, Monster(MapElement.Grass, 10000, 1), false, 0);
            damaging.TryUseSkill(0);
            Assert.That(damaging.GetSkillUses(0), Is.EqualTo(damaging.Skills[0].MaxUses-1));
            player.SkillProgression = new[] { BattleSkills.ForElement(player.Element)[2].Id };
            var buff = new BattleState(player, Monster(MapElement.Grass, 10000, 1), false, 0);
            buff.TryUseSkill(0);
            Assert.That(buff.GetSkillUses(0), Is.EqualTo(buff.Skills[0].MaxUses-1));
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
            MonsterDefinition player = Monster(MapElement.Water, 1000, 100);
            player.Passive = PassiveKind.Precision;
            player.SkillProgression = new[] { BattleSkills.ForElement(player.Element)[2].Id };
            var focused = new BattleState(player, Monster(MapElement.Water, 10000, 1), false, 0);
            Assert.That(focused.PlayerCriticalChance, Is.EqualTo(0.1f).Within(0.001f));
            focused.TryUseSkill(0);
            Assert.That(focused.PlayerCriticalChance, Is.EqualTo(0.25f).Within(0.001f));
            player.Passive = PassiveKind.LastStand;
            player.SkillProgression = new[] { BattleSkills.ForElement(player.Element)[0].Id };
            var full = new BattleState(player, Monster(MapElement.Water, 10000, 1), false, 0);
            var injured = new BattleState(player, Monster(MapElement.Water, 10000, 1), false, 0, 1, 1, 300);
            Assert.That(injured.PreviewSkillDamage(0), Is.EqualTo(full.PreviewSkillDamage(0) * 120 / 100));
        }

        [Test]
        public void RetreatClearsAllTemporaryStatusesAndShields()
        {
            var battle = new BattleState(MonsterWithSkill(MapElement.Grass, 1000, 8, BattleSkills.ForElement(MapElement.Grass)[3]), Monster(MapElement.Grass, 10000, 1), false, 0);
            battle.TryUseSkill(0);
            Assert.That(battle.PlayerShield, Is.GreaterThan(0));
            battle.Retreat();
            Assert.That(battle.PlayerShield, Is.Zero);
            Assert.That(battle.PlayerStatusSummary, Is.Empty);
            Assert.That(battle.EnemyStatusSummary, Is.Empty);
        }

        [TestCase(PassiveKind.Renewal)]
        [TestCase(PassiveKind.Siphon)]
        [TestCase(PassiveKind.Momentum)]
        public void ACompletelyShieldedAttackCannotFarmAHitPassive(PassiveKind passive)
        {
            MonsterDefinition player = Monster(MapElement.Grass, 1000000, 100);
            player.Passive = passive;
            player.SkillProgression = new[] { BattleSkills.ForElement(player.Element)[0].Id, BattleSkills.ForElement(player.Element)[2].Id };
            var defender = MonsterWithSkill(MapElement.Grass, 1000, 1, BattleSkills.ForElement(MapElement.Grass)[3]);
            var battle = new BattleState(player, defender, false, 0, 5, 1, 1000, new MonsterStats(1000000, 100, 0, 0));
            for (int turn = 0; turn < 12 && battle.EnemyIntentSkill?.Kind != SkillKind.Shield; turn++)
                battle.Attack(false);
            Assert.That(battle.EnemyIntentSkill?.Kind, Is.EqualTo(SkillKind.Shield));
            battle.TryUseSkill(1);
            Assert.That(battle.EnemyShield, Is.GreaterThan(0));
            int energy = battle.PlayerEnergy;
            battle.TryUseSkill(0);
            Assert.That(battle.LastPlayerDamage, Is.Zero);
            Assert.That(battle.LastPlayerShieldAbsorbed, Is.GreaterThan(0));
            Assert.That(battle.LastPlayerHealing, Is.Zero);
            Assert.That(battle.PlayerEnergy, Is.EqualTo(energy - battle.Skills[0].EnergyCost));
        }

        [Test]
        public void PoisonAgainstExtremeStonehideHealthDoesNotOverflow()
        {
            MonsterDefinition enemy = Monster(MapElement.Poison, int.MaxValue, 1);
            enemy.Passive = PassiveKind.Stonehide;
            BattleSkill poison = BattleSkills.NativeLearnset(MapElement.Poison)[4];
            var battle = new BattleState(MonsterWithSkill(MapElement.Poison, 1000, 8, poison), enemy, false, 0,
                10, 1, null, new MonsterStats(1000, 8, 0, 0f), new[] { poison });
            battle.TryUseSkill(0);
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
            var battle = new BattleState(player, enemy, false, 0, 1, 15,
                enemyStats: new MonsterStats(int.MaxValue, 10, 0, 0), strategy: EnemyStrategy.Guardian,
                enemyEquipment: BattleSkills.ForElement(MapElement.Grass));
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
            var battle = new BattleState(player, enemy, false, 0, 1, 15,
                enemyStats: MonsterStats.For(enemy, 1), enemyEquipment: BattleSkills.ForElement(MapElement.Grass));
            BattleSnapshot saved = Snapshot(battle);
            saved.player.shield = int.MaxValue / 3;
            saved.player.shieldTurns = 1;
            saved.turn = 1;

            BattleState resumed = Restore(saved, player, enemy);

            Assert.That(resumed.EnemyIntentSkill.Kind, Is.EqualTo(SkillKind.Buff),
                "An attack cannot finish a target whose combined HP and shield exceed int.MaxValue.");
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
