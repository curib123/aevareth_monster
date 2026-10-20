using System;
using System.Collections.Generic;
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
            foreach (MonsterDefinition asset in _assets)
                Object.DestroyImmediate(asset);
            _assets.Clear();
        }

        [TestCase(MapElement.Grass, "Leaf Dart|Vine Lash|Thorn Volley|Verdant Surge")]
        [TestCase(MapElement.Water, "Bubble Shot|Aqua Burst|Aqua Slash|Tidal Wave")]
        [TestCase(MapElement.Fire, "Ember Shot|Flame Burst|Blazing Claw|Inferno Wave")]
        public void EachElementHasFourStableReadOnlySkills(MapElement element, string expectedNames)
        {
            IReadOnlyList<BattleSkill> skills = BattleSkills.ForElement(element);
            string[] names = expectedNames.Split('|');
            Assert.That(skills, Has.Count.EqualTo(4));
            Assert.That(BattleSkills.ForElement(element), Is.SameAs(skills));
            for (int i = 0; i < skills.Count; i++)
            {
                Assert.That(skills[i].DisplayName, Is.EqualTo(names[i]));
                Assert.That(skills[i].Element, Is.EqualTo(element));
                Assert.That(skills[i].EnergyCost, Is.EqualTo((i + 1) * 10));
                Assert.That(skills[i].PowerPercent, Is.EqualTo(125 + i * 75));
                Assert.That(skills[i].Id, Is.Not.Empty);
            }

            var list = skills as IList<BattleSkill>;
            Assert.That(list, Is.Not.Null);
            Assert.That(list.IsReadOnly, Is.True);
            Assert.Throws<NotSupportedException>(() => list[0] = skills[1]);
            Assert.Throws<NotSupportedException>(() => list.Add(skills[0]));
            Assert.That(skills[0].DisplayName, Is.EqualTo(names[0]));
        }

        [Test]
        public void SkillIdsAreUniqueAcrossTheCatalogAndUnknownElementsAreRejected()
        {
            var ids = new HashSet<string>();
            foreach (MapElement element in Enum.GetValues(typeof(MapElement)))
                foreach (BattleSkill skill in BattleSkills.ForElement(element))
                    Assert.That(ids.Add(skill.Id), Is.True, skill.Id);

            Assert.That(ids, Has.Count.EqualTo(12));
            Assert.Throws<ArgumentOutOfRangeException>(() => BattleSkills.ForElement((MapElement)99));
        }

        [TestCase(MapElement.Grass)]
        [TestCase(MapElement.Water)]
        [TestCase(MapElement.Fire)]
        public void NewBattleUsesTheCompanionsElementAndStartsWithFullEnergy(MapElement element)
        {
            BattleState battle = Battle(element, MapElement.Water);

            Assert.That(battle.PlayerElement, Is.EqualTo(element));
            Assert.That(battle.EnemyElement, Is.EqualTo(MapElement.Water));
            Assert.That(battle.Skills, Is.SameAs(BattleSkills.ForElement(element)));
            Assert.That(battle.PlayerEnergy, Is.EqualTo(60));
            Assert.That(battle.PlayerMaxEnergy, Is.EqualTo(60));
            for (int i = 0; i < battle.Skills.Count; i++)
                Assert.That(battle.CanUseSkill(i), Is.True);
        }

        [TestCase(0, 10, 10)]
        [TestCase(1, 20, 16)]
        [TestCase(2, 30, 22)]
        [TestCase(3, 40, 28)]
        public void SkillSpendsItsOwnCostAndRetaliatesExactlyOnce(int index, int cost, int damage)
        {
            BattleState battle = Battle(MapElement.Grass, MapElement.Grass);

            Assert.That(battle.PreviewSkillDamage(index), Is.EqualTo(damage));
            Assert.That(battle.TryUseSkill(index), Is.True);

            Assert.That(battle.PlayerEnergy, Is.EqualTo(60 - cost));
            Assert.That(battle.EnemyHp, Is.EqualTo(1000 - damage));
            Assert.That(battle.PlayerHp, Is.EqualTo(999));
            Assert.That(battle.IsOver, Is.False);
            Assert.That(battle.LastMessage, Does.Contain(battle.Skills[index].DisplayName));
            Assert.That(battle.LastMessage, Does.Contain("Normal effectiveness"));
        }

        [TestCase(MapElement.Grass, MapElement.Water, 1.25f, 25, "Super effective")]
        [TestCase(MapElement.Water, MapElement.Fire, 1.25f, 25, "Super effective")]
        [TestCase(MapElement.Fire, MapElement.Grass, 1.25f, 25, "Super effective")]
        [TestCase(MapElement.Water, MapElement.Grass, 0.75f, 15, "Resisted")]
        [TestCase(MapElement.Fire, MapElement.Water, 0.75f, 15, "Resisted")]
        [TestCase(MapElement.Grass, MapElement.Fire, 0.75f, 15, "Resisted")]
        [TestCase(MapElement.Grass, MapElement.Grass, 1f, 20, "Normal effectiveness")]
        [TestCase(MapElement.Water, MapElement.Water, 1f, 20, "Normal effectiveness")]
        [TestCase(MapElement.Fire, MapElement.Fire, 1f, 20, "Normal effectiveness")]
        public void SkillsFollowTheElementalCycle(MapElement player, MapElement enemy, float multiplier,
            int damage, string feedback)
        {
            BattleState battle = Battle(player, enemy, attack: 16);

            Assert.That(battle.SkillEffectiveness, Is.EqualTo(multiplier));
            Assert.That(battle.PreviewSkillDamage(0), Is.EqualTo(damage));
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.EnemyHp, Is.EqualTo(1000 - damage));
            Assert.That(battle.LastMessage, Does.Contain(feedback));
        }

        [TestCase(1, MapElement.Fire, 0, 1)]
        [TestCase(2, MapElement.Grass, 0, 3)]
        [TestCase(3, MapElement.Grass, 3, 11)]
        [TestCase(8, MapElement.Water, 0, 13)]
        public void DamageRoundsHalfUpAndNeverFallsBelowOne(int attack, MapElement enemy, int index, int expected)
        {
            BattleState battle = Battle(MapElement.Grass, enemy, attack);

            Assert.That(battle.PreviewSkillDamage(index), Is.EqualTo(expected));
            Assert.That(battle.TryUseSkill(index), Is.True);
            Assert.That(battle.EnemyHp, Is.EqualTo(1000 - expected));
        }

        [Test]
        public void InsufficientEnergyDoesNotConsumeATurnAndBasicAttackRecoversEnergyWithNeutralDamage()
        {
            BattleState battle = Battle(MapElement.Grass, MapElement.Water);
            battle.TryUseSkill(3);
            battle.TryUseSkill(1);
            Assert.That(battle.PlayerEnergy, Is.Zero);
            int playerHp = battle.PlayerHp;
            int enemyHp = battle.EnemyHp;

            Assert.That(battle.CanUseSkill(0), Is.False);
            Assert.That(battle.TryUseSkill(0), Is.False);
            Assert.That(battle.PlayerEnergy, Is.Zero);
            Assert.That(battle.PlayerHp, Is.EqualTo(playerHp));
            Assert.That(battle.EnemyHp, Is.EqualTo(enemyHp));
            Assert.That(battle.LastMessage, Does.Contain("Not enough energy"));
            Assert.That(battle.LastMessage, Does.Contain("Attack restores 15 energy"));

            battle.Attack(false);

            Assert.That(battle.PlayerEnergy, Is.EqualTo(15));
            Assert.That(battle.EnemyHp, Is.EqualTo(enemyHp - 8));
            Assert.That(battle.PlayerHp, Is.EqualTo(playerHp - 1));
            Assert.That(battle.CanUseSkill(0), Is.True);
            Assert.That(battle.CanUseSkill(1), Is.False);
            for (int i = 0; i < 4; i++)
                battle.Attack(false);
            Assert.That(battle.PlayerEnergy, Is.EqualTo(60));
        }

        [TestCase(int.MinValue)]
        [TestCase(-1)]
        [TestCase(4)]
        [TestCase(int.MaxValue)]
        public void InvalidSkillIndicesLeaveBattleStateUnchanged(int index)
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
        public void DamageAndAvailabilityQueriesDoNotConsumeEnergyOrHealth()
        {
            BattleState battle = Battle(MapElement.Water, MapElement.Fire);
            for (int i = 0; i < 10; i++)
            {
                Assert.That(battle.CanUseSkill(3), Is.True);
                Assert.That(battle.PreviewSkillDamage(3), Is.EqualTo(35));
            }

            Assert.That(battle.PlayerEnergy, Is.EqualTo(60));
            Assert.That(battle.PlayerHp, Is.EqualTo(1000));
            Assert.That(battle.EnemyHp, Is.EqualTo(1000));
        }

        [Test]
        public void LethalSkillSpendsEnergyWithoutRetaliationAndKeepsItsEffectivenessFeedback()
        {
            BattleState battle = Battle(MapElement.Fire, MapElement.Grass, enemyHp: 10);

            Assert.That(battle.TryUseSkill(3), Is.True);

            Assert.That(battle.PlayerEnergy, Is.EqualTo(20));
            Assert.That(battle.PlayerHp, Is.EqualTo(1000));
            Assert.That(battle.EnemyHp, Is.Zero);
            Assert.That(battle.IsOver, Is.True);
            Assert.That(battle.Victory, Is.True);
            Assert.That(battle.Captured, Is.False);
            Assert.That(battle.LastMessage, Does.Contain("Inferno Wave"));
            Assert.That(battle.LastMessage, Does.Contain("Super effective"));
            Assert.That(battle.LastMessage, Does.Contain("Victory"));
            AssertFinishedBattleRejectsActions(battle);
        }

        [Test]
        public void RetaliationCanEndASkillTurnInDefeatWithoutFurtherActionsChangingAnything()
        {
            BattleState battle = Battle(MapElement.Water, MapElement.Grass, enemyAttack: int.MaxValue);

            Assert.That(battle.TryUseSkill(1), Is.True);

            Assert.That(battle.PlayerEnergy, Is.EqualTo(40));
            Assert.That(battle.PlayerHp, Is.Zero);
            Assert.That(battle.IsOver, Is.True);
            Assert.That(battle.Victory, Is.False);
            Assert.That(battle.LastMessage, Does.Contain("Aqua Burst"));
            Assert.That(battle.LastMessage, Does.Contain("Resisted"));
            Assert.That(battle.LastMessage, Does.Contain("needs to rest"));
            AssertFinishedBattleRejectsActions(battle);
        }

        [Test]
        public void CaptureDoesNotSpendOrRecoverEnergyAndSuccessIsTerminal()
        {
            BattleState battle = Battle(MapElement.Grass, MapElement.Grass, attack: 40, enemyHp: 60, seed: 1);
            battle.TryUseSkill(0);
            Assert.That(battle.PlayerEnergy, Is.EqualTo(50));

            Assert.That(battle.TryCapture(), Is.True);

            Assert.That(battle.PlayerEnergy, Is.EqualTo(50));
            Assert.That(battle.Captured, Is.True);
            Assert.That(battle.Victory, Is.True);
            Assert.That(battle.PlayerHp, Is.EqualTo(999));
            AssertFinishedBattleRejectsActions(battle);
        }

        [Test]
        public void FailedCaptureRetaliatesWithoutRestoringEnergyAndTrainerCaptureDoesNotTakeATurn()
        {
            BattleState wild = Battle(MapElement.Grass, MapElement.Grass, seed: 0);
            BattleState trainer = Battle(MapElement.Grass, MapElement.Grass, isTrainer: true, seed: 0);
            wild.TryUseSkill(0);
            trainer.TryUseSkill(0);

            Assert.That(wild.TryCapture(), Is.False);
            Assert.That(wild.PlayerEnergy, Is.EqualTo(50));
            Assert.That(wild.PlayerHp, Is.EqualTo(998));
            Assert.That(wild.IsOver, Is.False);
            Assert.That(trainer.TryCapture(), Is.False);
            Assert.That(trainer.PlayerEnergy, Is.EqualTo(50));
            Assert.That(trainer.PlayerHp, Is.EqualTo(999));
            Assert.That(trainer.IsOver, Is.False);
        }

        [Test]
        public void RetreatFreezesEnergyAndBlocksEveryFurtherAction()
        {
            BattleState battle = Battle(MapElement.Grass, MapElement.Water);
            battle.TryUseSkill(3);

            battle.Retreat();

            Assert.That(battle.PlayerEnergy, Is.EqualTo(20));
            Assert.That(battle.Victory, Is.False);
            Assert.That(battle.Captured, Is.False);
            AssertFinishedBattleRejectsActions(battle);
        }

        [Test]
        public void LegacySpecialUsesTheSecondSkillAndCannotBypassItsEnergyCost()
        {
            BattleState battle = Battle(MapElement.Grass, MapElement.Grass);
            battle.Attack(true);
            Assert.That(battle.PlayerEnergy, Is.EqualTo(40));
            Assert.That(battle.EnemyHp, Is.EqualTo(984));
            Assert.That(battle.LastMessage, Does.Contain("Vine Lash"));
            battle.Attack(true);
            battle.Attack(true);
            int hp = battle.PlayerHp;
            int enemyHp = battle.EnemyHp;

            battle.Attack(true);

            Assert.That(battle.PlayerEnergy, Is.Zero);
            Assert.That(battle.PlayerHp, Is.EqualTo(hp));
            Assert.That(battle.EnemyHp, Is.EqualTo(enemyHp));
        }

        [TestCase(MapElement.Water)]
        [TestCase(MapElement.Fire)]
        [TestCase(MapElement.Grass)]
        public void ExtremeAttackValuesSaturateInsteadOfOverflowing(MapElement enemy)
        {
            BattleState battle = Battle(MapElement.Grass, enemy, int.MaxValue, enemyHp: int.MaxValue);

            Assert.That(battle.PreviewSkillDamage(3), Is.EqualTo(int.MaxValue));
            Assert.That(battle.TryUseSkill(3), Is.True);

            Assert.That(battle.EnemyHp, Is.Zero);
            Assert.That(battle.PlayerHp, Is.EqualTo(1000));
            Assert.That(battle.PlayerEnergy, Is.EqualTo(20));
            Assert.That(battle.Victory, Is.True);
        }

        [Test]
        public void EnergyIsOwnedByEachBattleEvenWhenSkillsAndMonsterDefinitionsAreShared()
        {
            MonsterDefinition player = Monster(MapElement.Fire, 1000, 8);
            MonsterDefinition enemy = Monster(MapElement.Fire, 1000, 1);
            var first = new BattleState(player, enemy, false, 0);
            var second = new BattleState(player, enemy, false, 0);

            first.TryUseSkill(3);
            first.Retreat();

            Assert.That(first.PlayerEnergy, Is.EqualTo(20));
            Assert.That(second.PlayerEnergy, Is.EqualTo(60));
            Assert.That(second.IsOver, Is.False);
            Assert.That(second.PlayerHp, Is.EqualTo(1000));
            Assert.That(second.EnemyHp, Is.EqualTo(1000));
            Assert.That(second.Skills, Is.SameAs(first.Skills));
            Assert.That(second.TryUseSkill(3), Is.True);
            Assert.That(second.PlayerEnergy, Is.EqualTo(20));
        }

        private static void AssertFinishedBattleRejectsActions(BattleState battle)
        {
            int energy = battle.PlayerEnergy;
            int playerHp = battle.PlayerHp;
            int enemyHp = battle.EnemyHp;
            bool victory = battle.Victory;
            bool captured = battle.Captured;
            string message = battle.LastMessage;

            for (int i = 0; i < battle.Skills.Count; i++)
            {
                Assert.That(battle.CanUseSkill(i), Is.False);
                Assert.That(battle.TryUseSkill(i), Is.False);
            }
            battle.Attack(false);
            battle.Attack(true);
            Assert.That(battle.TryCapture(), Is.False);
            battle.Retreat();

            Assert.That(battle.PlayerEnergy, Is.EqualTo(energy));
            Assert.That(battle.PlayerHp, Is.EqualTo(playerHp));
            Assert.That(battle.EnemyHp, Is.EqualTo(enemyHp));
            Assert.That(battle.IsOver, Is.True);
            Assert.That(battle.Victory, Is.EqualTo(victory));
            Assert.That(battle.Captured, Is.EqualTo(captured));
            Assert.That(battle.LastMessage, Is.EqualTo(message));
        }

        private BattleState Battle(MapElement player, MapElement enemy, int attack = 8, int enemyHp = 1000,
            int enemyAttack = 1, bool isTrainer = false, int seed = 0)
        {
            return new BattleState(Monster(player, 1000, attack), Monster(enemy, enemyHp, enemyAttack), isTrainer, seed);
        }

        private MonsterDefinition Monster(MapElement element, int hp, int attack)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _assets.Add(monster);
            monster.Id = monster.DisplayName = element.ToString();
            monster.Element = element;
            monster.MaxHp = hp;
            monster.Attack = attack;
            return monster;
        }
    }
}
