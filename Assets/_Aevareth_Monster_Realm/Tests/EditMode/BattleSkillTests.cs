using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class BattleSkillTests
    {
        private readonly List<MonsterDefinition> _assets = new List<MonsterDefinition>();

        [TearDown]
        public void TearDown()
        {
            foreach (MonsterDefinition asset in _assets) Object.DestroyImmediate(asset);
            _assets.Clear();
        }

        [Test]
        public void EveryElementHasFourStableReadOnlyStartingMovesAndSixNativeMoves()
        {
            foreach (MapElement element in Elements.All)
            {
                IReadOnlyList<BattleSkill> skills = BattleSkills.ForElement(element);
                Assert.That(skills, Has.Count.EqualTo(4));
                Assert.That(BattleSkills.ForElement(element), Is.SameAs(skills));
                Assert.That(skills.Select(skill => skill.Kind), Is.EqualTo(new[]
                    { SkillKind.Ranged, SkillKind.Direct, SkillKind.Buff, SkillKind.Shield }));
                Assert.That(skills.All(skill => skill.Element == element && skill.UnlockLevel == 1), Is.True);
                Assert.That(skills.Select(skill => skill.EnergyCost), Is.EqualTo(new[] { 10, 15, 20, 20 }));
                var list = (IList<BattleSkill>)skills;
                Assert.That(list.IsReadOnly, Is.True);
                Assert.Throws<NotSupportedException>(() => list.Add(skills[0]));
                Assert.Throws<NotSupportedException>(() => list[0] = skills[1]);
                IReadOnlyList<BattleSkill> native = BattleSkills.NativeLearnset(element);
                Assert.That(native, Has.Count.EqualTo(6));
                Assert.That(native[4].Kind, Is.EqualTo(SkillKind.Debuff));
                Assert.That(native[4].UnlockLevel, Is.EqualTo(10));
                Assert.That(native[5].UnlockLevel, Is.EqualTo(40));
                Assert.That(native[5].PowerPercent, Is.GreaterThan(skills[1].PowerPercent));
            }
        }

        [Test]
        public void CatalogContainsSixtyUniqueCanonicalIdsAndRejectsUnknownElements()
        {
            Assert.That(BattleSkills.All, Has.Count.EqualTo(60));
            Assert.That(BattleSkills.All.Select(skill => skill.Id).Distinct().Count(), Is.EqualTo(60));
            foreach (BattleSkill skill in BattleSkills.All) Assert.That(BattleSkills.Find(skill.Id), Is.SameAs(skill));
            Assert.That(BattleSkills.Find("unknown-future-move"), Is.Null);
            Assert.Throws<ArgumentOutOfRangeException>(() => BattleSkills.ForElement((MapElement)99));
        }

        [Test]
        public void SurvivingOriginalMovesKeepTheirSaveIds()
        {
            foreach (string id in new[] { "grass-leaf-dart", "grass-vine-lash", "grass-verdant-surge",
                "water-bubble-shot", "water-aqua-slash", "water-tidal-wave", "fire-ember-shot",
                "fire-blazing-claw", "fire-inferno-wave" })
                Assert.That(BattleSkills.Find(id), Is.Not.Null, id);
        }

        [Test]
        public void NewBattleStartsWithFourNativeMovesAndFullEnergyForBothCombatants()
        {
            foreach (MapElement element in Elements.All)
            {
                BattleState battle = Battle(element, MapElement.Water);
                Assert.That(battle.Skills, Is.SameAs(BattleSkills.ForElement(element)));
                Assert.That(battle.PlayerEnergy, Is.EqualTo(60));
                Assert.That(battle.EnemyEnergy, Is.EqualTo(60));
                Assert.That(battle.PlayerMaxEnergy, Is.EqualTo(60));
                for (int i = 0; i < battle.Skills.Count; i++) Assert.That(battle.CanUseSkill(i), Is.True);
                Assert.That(battle.EnemyIntent, Is.Not.Empty);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        public void DamagingSkillSpendsItsOwnCostAndResolvesOneEnemyAction(int index)
        {
            BattleState battle = Battle(MapElement.Grass, MapElement.Grass);
            int expected = battle.PreviewSkillDamage(index);
            int cost = battle.Skills[index].EnergyCost;
            Assert.That(battle.TryUseSkill(index), Is.True);
            Assert.That(battle.PlayerEnergy, Is.EqualTo(60 - cost));
            Assert.That(battle.LastPlayerDamage, Is.EqualTo(expected));
            Assert.That(battle.EnemyHp, Is.EqualTo(1000 - expected));
            Assert.That(battle.PlayerHp, Is.EqualTo(1000 - battle.LastEnemyDamage));
            Assert.That(battle.LastEnemyActed, Is.True);
            Assert.That(battle.TurnNumber, Is.EqualTo(1));
            Assert.That(battle.LastMessage, Does.Contain(battle.Skills[index].DisplayName));
        }

        [TestCase(MapElement.Grass, MapElement.Water, 1.25f)]
        [TestCase(MapElement.Water, MapElement.Fire, 1.25f)]
        [TestCase(MapElement.Fire, MapElement.Grass, 1.25f)]
        [TestCase(MapElement.Water, MapElement.Grass, 0.75f)]
        [TestCase(MapElement.Fire, MapElement.Water, 0.75f)]
        [TestCase(MapElement.Grass, MapElement.Fire, 0.75f)]
        [TestCase(MapElement.Air, MapElement.Poison, 1.25f)]
        [TestCase(MapElement.Light, MapElement.Dark, 1.25f)]
        [TestCase(MapElement.Psychic, MapElement.Light, 1.25f)]
        [TestCase(MapElement.Grass, MapElement.Psychic, 1f)]
        [TestCase(MapElement.Water, MapElement.Water, 1f)]
        public void SkillsUseTheTenElementEffectivenessTable(MapElement player, MapElement enemy, float multiplier)
        {
            BattleState battle = Battle(player, enemy, attack: 16);
            Assert.That(battle.SkillEffectiveness, Is.EqualTo(multiplier));
            Assert.That(battle.PreviewSkillDamage(0), Is.EqualTo((int)(20 * multiplier)));
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.EnemyHp, Is.EqualTo(1000 - (int)(20 * multiplier)));
        }

        [Test]
        public void NonDamagingMovesHaveZeroDamagePreviewAndNeverFakeAHit()
        {
            BattleState battle = Battle(MapElement.Grass, MapElement.Grass);
            Assert.That(battle.PreviewSkillDamage(2), Is.Zero);
            Assert.That(battle.PreviewSkillDamage(3), Is.Zero);
            Assert.That(battle.TryUseSkill(2), Is.True);
            Assert.That(battle.EnemyHp, Is.EqualTo(1000));
            Assert.That(battle.LastPlayerDamage, Is.Zero);
            Assert.That(battle.LastPlayerCritical, Is.False);
        }

        [Test]
        public void InsufficientEnergyDoesNotConsumeATurnAndBasicFightRestoresFifteenEnergy()
        {
            BattleState battle = Battle(MapElement.Grass, MapElement.Water);
            for (int i = 0; i < 4; i++) Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.PlayerEnergy, Is.Zero);
            int hp = battle.PlayerHp;
            int enemyHp = battle.EnemyHp;
            int turn = battle.TurnNumber;
            Assert.That(battle.TryUseSkill(0), Is.False);
            Assert.That(battle.PlayerHp, Is.EqualTo(hp));
            Assert.That(battle.EnemyHp, Is.EqualTo(enemyHp));
            Assert.That(battle.TurnNumber, Is.EqualTo(turn));
            Assert.That(battle.LastMessage, Does.Contain("Not enough energy"));
            battle.Attack(false);
            Assert.That(battle.PlayerEnergy, Is.EqualTo(15));
            Assert.That(battle.CanUseSkill(0), Is.True);
            Assert.That(battle.CanUseSkill(2), Is.False);
        }

        [TestCase(int.MinValue)]
        [TestCase(-1)]
        [TestCase(4)]
        [TestCase(int.MaxValue)]
        public void InvalidSkillIndicesLeaveTheBattleUnchanged(int index)
        {
            BattleState battle = Battle(MapElement.Fire, MapElement.Grass);
            string message = battle.LastMessage;
            Assert.That(battle.CanUseSkill(index), Is.False);
            Assert.That(battle.PreviewSkillDamage(index), Is.Zero);
            Assert.That(battle.TryUseSkill(index), Is.False);
            Assert.That(battle.PlayerEnergy, Is.EqualTo(60));
            Assert.That(battle.PlayerHp, Is.EqualTo(1000));
            Assert.That(battle.EnemyHp, Is.EqualTo(1000));
            Assert.That(battle.LastMessage, Is.EqualTo(message));
        }

        [Test]
        public void AvailabilityDamageAndIntentQueriesDoNotMutateState()
        {
            BattleState battle = Battle(MapElement.Water, MapElement.Fire);
            string intent = battle.EnemyIntent;
            for (int i = 0; i < 10; i++)
            {
                Assert.That(battle.CanUseSkill(0), Is.True);
                Assert.That(battle.PreviewSkillDamage(0), Is.EqualTo(13));
                Assert.That(battle.EnemyIntent, Is.EqualTo(intent));
            }
            Assert.That(battle.PlayerEnergy, Is.EqualTo(60));
            Assert.That(battle.PlayerHp, Is.EqualTo(1000));
            Assert.That(battle.EnemyHp, Is.EqualTo(1000));
        }

        [Test]
        public void LethalSkillResolvesBeforeRetaliationAndTerminalActionsAreIgnored()
        {
            BattleState battle = Battle(MapElement.Fire, MapElement.Grass, attack: 40, enemyHp: 10);
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.EnemyHp, Is.Zero);
            Assert.That(battle.PlayerHp, Is.EqualTo(1000));
            Assert.That(battle.LastEnemyActed, Is.False);
            Assert.That(battle.Victory, Is.True);
            Assert.That(battle.LastMessage, Does.Contain("Super effective"));
            AssertFinishedBattleRejectsActions(battle);
        }

        [Test]
        public void CaptureUsesCurrentHealthAndSuccessIsTerminalWithoutSpendingEnergy()
        {
            BattleState battle = Battle(MapElement.Grass, MapElement.Grass, attack: 40, enemyHp: 60, seed: 1);
            battle.TryUseSkill(0);
            int energy = battle.PlayerEnergy;
            int hp = battle.PlayerHp;
            Assert.That(battle.TryCapture(), Is.True);
            Assert.That(battle.PlayerEnergy, Is.EqualTo(energy));
            Assert.That(battle.PlayerHp, Is.EqualTo(hp));
            Assert.That(battle.Captured && battle.Victory, Is.True);
            AssertFinishedBattleRejectsActions(battle);
        }

        [Test]
        public void TrainerCaptureDoesNotConsumeATurnAndRetreatEndsSafely()
        {
            BattleState battle = Battle(MapElement.Grass, MapElement.Water, isTrainer: true);
            Assert.That(battle.TryCapture(), Is.False);
            Assert.That(battle.TurnNumber, Is.Zero);
            Assert.That(battle.PlayerEnergy, Is.EqualTo(60));
            battle.Retreat();
            Assert.That(battle.IsOver, Is.True);
            Assert.That(battle.Victory, Is.False);
            AssertFinishedBattleRejectsActions(battle);
        }

        [Test]
        public void LegacySpecialUsesTheSecondMoveAndCannotBypassEnergy()
        {
            BattleState battle = Battle(MapElement.Grass, MapElement.Grass);
            for (int i = 0; i < 4; i++) battle.Attack(true);
            Assert.That(battle.PlayerEnergy, Is.Zero);
            int hp = battle.PlayerHp;
            int enemyHp = battle.EnemyHp;
            battle.Attack(true);
            Assert.That(battle.PlayerHp, Is.EqualTo(hp));
            Assert.That(battle.EnemyHp, Is.EqualTo(enemyHp));
        }

        [TestCase(MapElement.Water)]
        [TestCase(MapElement.Fire)]
        [TestCase(MapElement.Grass)]
        public void ExtremeOffenceSaturatesWithoutOverflow(MapElement enemyElement)
        {
            MonsterDefinition player = Monster(MapElement.Grass, 1000, int.MaxValue);
            MonsterDefinition enemy = Monster(enemyElement, int.MaxValue, 1);
            BattleSkill ultimate = BattleSkills.NativeLearnset(MapElement.Grass)[5];
            var battle = new BattleState(player, enemy, false, 0, 40, 1, null,
                new MonsterStats(1000, int.MaxValue, 0, 0f), new[] { ultimate });
            Assert.That(battle.PreviewSkillDamage(0), Is.EqualTo(int.MaxValue));
            battle.TryUseSkill(0);
            Assert.That(battle.Victory, Is.True);
            Assert.That(battle.PlayerHp, Is.EqualTo(1000));
        }

        private static void AssertFinishedBattleRejectsActions(BattleState battle)
        {
            int energy = battle.PlayerEnergy;
            int hp = battle.PlayerHp;
            int enemyHp = battle.EnemyHp;
            string message = battle.LastMessage;
            for (int i = 0; i < battle.Skills.Count; i++) Assert.That(battle.TryUseSkill(i), Is.False);
            battle.Attack(false);
            battle.Attack(true);
            battle.TryCapture();
            battle.Retreat();
            Assert.That(battle.PlayerEnergy, Is.EqualTo(energy));
            Assert.That(battle.PlayerHp, Is.EqualTo(hp));
            Assert.That(battle.EnemyHp, Is.EqualTo(enemyHp));
            Assert.That(battle.LastMessage, Is.EqualTo(message));
        }

        private BattleState Battle(MapElement player, MapElement enemy, int attack = 8, int enemyHp = 1000,
            int enemyAttack = 1, bool isTrainer = false, int seed = 0) =>
            new BattleState(Monster(player, 1000, attack), Monster(enemy, enemyHp, enemyAttack), isTrainer, seed);

        private MonsterDefinition Monster(MapElement element, int hp, int attack)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _assets.Add(monster);
            monster.Id = monster.DisplayName = element.ToString();
            monster.Element = element;
            monster.MaxHp = hp;
            monster.Attack = attack;
            monster.Defence = monster.CritPercent = 0;
            monster.Passive = PassiveKind.None;
            return monster;
        }
    }
}