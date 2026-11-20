using System.Collections.Generic;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterGrowthTests
    {
        private readonly List<MonsterDefinition> _assets = new List<MonsterDefinition>();

        [TearDown]
        public void TearDown()
        {
            foreach (MonsterDefinition asset in _assets)
                Object.DestroyImmediate(asset);
            _assets.Clear();
        }

        [TestCase(int.MinValue, 1, 0)]
        [TestCase(1, 1, 0)]
        [TestCase(2, 2, 34)]
        [TestCase(3, 3, 82)]
        [TestCase(10, 10, 817)]
        [TestCase(20, 20, 3115)]
        [TestCase(50, 50, 19488)]
        [TestCase(90, 90, 66101)]
        [TestCase(100, 100, 82656)]
        [TestCase(int.MaxValue, 100, 82656)]
        public void LevelThresholdsClampToTheSupportedRange(int level, int expectedLevel, int expectedExperience)
        {
            Assert.That(MonsterGrowth.ClampLevel(level), Is.EqualTo(expectedLevel));
            Assert.That(MonsterGrowth.ExperienceForLevel(level), Is.EqualTo(expectedExperience));
        }

        [TestCase(int.MinValue, 1, 0, 34)]
        [TestCase(0, 1, 0, 34)]
        [TestCase(33, 1, 33, 34)]
        [TestCase(34, 2, 0, 48)]
        [TestCase(81, 2, 47, 48)]
        [TestCase(82, 3, 0, 62)]
        [TestCase(2817, 19, 0, 298)]
        [TestCase(3114, 19, 297, 298)]
        [TestCase(3115, 20, 0, 313)]
        [TestCase(82656, 100, 0, 0)]
        [TestCase(int.MaxValue, 100, 0, 0)]
        public void ExperienceTracksProgressWithinEachLevelAndStopsAtTheCap(int experience, int expectedLevel,
            int expectedIntoLevel, int expectedSpan)
        {
            Assert.That(MonsterGrowth.LevelFromExperience(experience), Is.EqualTo(expectedLevel));
            Assert.That(MonsterGrowth.ExperienceIntoLevel(experience), Is.EqualTo(expectedIntoLevel));
            Assert.That(MonsterGrowth.ExperienceToNextLevel(experience), Is.EqualTo(expectedSpan));
        }

        [Test]
        public void EveryLevelThresholdIncreasesSmoothlyAndConvertsInBothDirections()
        {
            int previousSpan = 0;
            for (int level = 1; level < MonsterGrowth.MaxLevel; level++)
            {
                int floor = MonsterGrowth.ExperienceForLevel(level);
                int next = MonsterGrowth.ExperienceForLevel(level + 1);
                int span = MonsterGrowth.ExperienceToNextLevel(floor);
                Assert.That(span, Is.EqualTo(next - floor).And.GreaterThan(previousSpan), $"Level {level}");
                if (level > 1) Assert.That(span - previousSpan, Is.InRange(13, 22), $"Level {level}");
                Assert.That(MonsterGrowth.LevelFromExperience(floor), Is.EqualTo(level));
                Assert.That(MonsterGrowth.LevelFromExperience(next - 1), Is.EqualTo(level));
                Assert.That(MonsterGrowth.ExperienceIntoLevel(next - 1), Is.EqualTo(span - 1));
                previousSpan = span;
            }
        }

        [TestCase(60, 12, 1, 60, 12)]
        [TestCase(60, 12, 5, 70, 13)]
        [TestCase(60, 12, 20, 106, 19)]
        [TestCase(13, 50, 2, 14, 52)]
        [TestCase(60, 12, int.MinValue, 60, 12)]
        [TestCase(60, 12, int.MaxValue, 298, 48)]
        [TestCase(int.MaxValue, int.MaxValue, 20, int.MaxValue, int.MaxValue)]
        public void StatsScaleWithHalfUpRoundingAndCannotOverflow(int baseHp, int baseAttack, int level,
            int expectedHp, int expectedAttack)
        {
            Assert.That(MonsterGrowth.ScaleMaxHp(baseHp, level), Is.EqualTo(expectedHp));
            Assert.That(MonsterGrowth.ScaleAttack(baseAttack, level), Is.EqualTo(expectedAttack));
        }

        [TestCase(5, false, false, 50)]
        [TestCase(5, true, false, 74)]
        [TestCase(5, true, true, 124)]
        [TestCase(5, false, true, 124)]
        [TestCase(int.MinValue, false, false, 19)]
        [TestCase(int.MaxValue, true, true, 1777)]
        public void ExperienceRewardsIncludeOnlyTheApplicableEncounterBonus(int level, bool trainer,
            bool boss, int expectedReward)
        {
            Assert.That(MonsterGrowth.RewardExperience(level, trainer, boss), Is.EqualTo(expectedReward));
        }

        [TestCase(3, 2)]
        [TestCase(40, 3)]
        [TestCase(75, 3)]
        [TestCase(99, 3)]
        public void SimulatedPeerWildWinsHaveABoundedLevelingPace(int level, int expectedWins)
        {
            int experience = MonsterGrowth.ExperienceForLevel(level);
            int wins = 0;
            while (MonsterGrowth.LevelFromExperience(experience) == level && wins < 8)
            {
                experience += MonsterGrowth.RewardExperience(level, false, false, level);
                wins++;
            }

            Assert.That(wins, Is.EqualTo(expectedWins));
            Assert.That(MonsterGrowth.LevelFromExperience(experience), Is.EqualTo(level + 1));
        }

        [TestCase(3)]
        [TestCase(40)]
        [TestCase(75)]
        [TestCase(99)]
        public void StrongerOpponentsAndTrainerTypesGrantMoreExperience(int level)
        {
            int wild = MonsterGrowth.RewardExperience(level, false, false, level);
            int trainer = MonsterGrowth.RewardExperience(level, true, false, level);
            int boss = MonsterGrowth.RewardExperience(level, true, true, level);
            Assert.That(trainer, Is.GreaterThan(wild));
            Assert.That(boss, Is.GreaterThan(trainer));
            Assert.That(MonsterGrowth.RewardExperience(level + 1, false, false, level), Is.GreaterThan(wild));
            Assert.That(MonsterGrowth.RewardExperience(level, false, false, level + 1), Is.LessThanOrEqualTo(wild));
            for (int tier = 1; tier <= 5; tier++)
                Assert.That(MonsterGrowth.RewardExperience(level, true, false, level, tier),
                    Is.GreaterThan(MonsterGrowth.RewardExperience(level, true, false, level, tier - 1)));
        }

        [Test]
        public void LegacyBattlesKeepLevelOneStatsAndEnergy()
        {
            var battle = new BattleState(Monster(60, 12), Monster(80, 9), false, 0);

            Assert.That(battle.PlayerLevel, Is.EqualTo(1));
            Assert.That(battle.EnemyLevel, Is.EqualTo(1));
            Assert.That(battle.PlayerMaxHp, Is.EqualTo(60));
            Assert.That(battle.EnemyMaxHp, Is.EqualTo(80));
            Assert.That(battle.PlayerAttack, Is.EqualTo(12));
            Assert.That(battle.EnemyAttack, Is.EqualTo(9));
            Assert.That(battle.PlayerEnergy, Is.EqualTo(60));
            Assert.That(battle.PlayerMaxEnergy, Is.EqualTo(60));
        }

        [Test]
        public void BasicAttacksAndRetaliationUseEachMonstersLevel()
        {
            var battle = new BattleState(Monster(60, 12), Monster(80, 10), false, 0, 5, 10);

            battle.Attack(false);

            Assert.That(battle.PlayerLevel, Is.EqualTo(5));
            Assert.That(battle.EnemyLevel, Is.EqualTo(10));
            Assert.That(battle.PlayerMaxHp, Is.EqualTo(70));
            Assert.That(battle.EnemyMaxHp, Is.EqualTo(109));
            Assert.That(battle.PlayerAttack, Is.EqualTo(13));
            Assert.That(battle.EnemyAttack, Is.EqualTo(13));
            Assert.That(battle.EnemyHp, Is.EqualTo(96));
            Assert.That(battle.PlayerHp, Is.EqualTo(44));
            Assert.That(battle.PlayerEnergy, Is.EqualTo(60));
        }

        [Test]
        public void ElementalSkillsApplyEffectivenessToTheScaledAttack()
        {
            var battle = new BattleState(Monster(60, 16), Monster(100, 10, MapElement.Water), false, 0, 5, 10);
            int uses = battle.GetSkillUses(0), energy = battle.PlayerEnergy;

            Assert.That(battle.PreviewSkillDamage(0), Is.EqualTo(35));
            Assert.That(battle.TryUseSkill(0), Is.True);

            Assert.That(battle.EnemyHp, Is.EqualTo(101));
            Assert.That(battle.PlayerHp, Is.EqualTo(50));
            Assert.That(battle.GetSkillUses(0), Is.EqualTo(uses - 1));
            Assert.That(battle.PlayerEnergy, Is.EqualTo(energy), "Skill casts consume uses without spending energy.");
        }

        [Test]
        public void CaptureChanceUsesTheScaledHealthFraction()
        {
            // Seed 13 rolls between the chances at 20/100 HP (72%) and 96/176 HP (49.5%).
            var lowLevel = new BattleState(Monster(1000, 80), Monster(100, 1), false, 13, 1, 1);
            var highLevel = new BattleState(Monster(1000, 80), Monster(100, 1), false, 13, 1, 20);
            lowLevel.Attack(false);
            highLevel.Attack(false);
            int hpBeforeFailedCapture=highLevel.PlayerHp;

            Assert.That(lowLevel.TryCapture(), Is.True);
            Assert.That(highLevel.TryCapture(), Is.False);
            Assert.That(highLevel.EnemyHp, Is.EqualTo(96));
            Assert.That(highLevel.LastEnemyActed,Is.True);
            Assert.That(highLevel.PlayerHp, Is.EqualTo(hpBeforeFailedCapture-highLevel.LastEnemyDamage));
        }

        [Test]
        public void BattlingAtDifferentLevelsPreservesTheSharedSpeciesDefinitions()
        {
            MonsterDefinition player = Monster(60, 12);
            MonsterDefinition enemy = Monster(80, 10);
            var trained = new BattleState(player, enemy, false, 0, 20, 20);
            var untrained = new BattleState(player, enemy, false, 0);

            trained.Attack(false);

            Assert.That(player.MaxHp, Is.EqualTo(60));
            Assert.That(player.Attack, Is.EqualTo(12));
            Assert.That(enemy.MaxHp, Is.EqualTo(80));
            Assert.That(enemy.Attack, Is.EqualTo(10));
            Assert.That(untrained.PlayerHp, Is.EqualTo(60));
            Assert.That(untrained.EnemyHp, Is.EqualTo(80));
            Assert.That(untrained.PreviewSkillDamage(0), Is.EqualTo(15));
        }

        [Test]
        public void ExtremeBattleInputsClampLevelsAndSaturateStatsAndDamage()
        {
            var battle = new BattleState(Monster(int.MaxValue, int.MaxValue), Monster(int.MaxValue, 1), false,
                0, int.MaxValue, int.MinValue);

            Assert.That(battle.PlayerLevel, Is.EqualTo(100));
            Assert.That(battle.EnemyLevel, Is.EqualTo(1));
            Assert.That(battle.PlayerMaxHp, Is.EqualTo(int.MaxValue));
            Assert.That(battle.PlayerAttack, Is.EqualTo(int.MaxValue));
            Assert.That(battle.PreviewSkillDamage(1), Is.EqualTo(int.MaxValue));
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.EnemyHp, Is.Zero);
            Assert.That(battle.PlayerHp, Is.EqualTo(int.MaxValue));
            Assert.That(battle.Victory, Is.True);
        }

        [Test]
        public void BattleStatsRemainStableWhenSharedDefinitionsChange()
        {
            MonsterDefinition player = Monster(1000, 12);
            MonsterDefinition enemy = Monster(1000, 7);
            enemy.SkillProgression = new[] { BattleSkills.ForElement(enemy.Element)[1].Id };
            var battle = new BattleState(player, enemy, false, 0);
            player.MaxHp = enemy.MaxHp = 1;
            player.Attack = enemy.Attack = 100;

            battle.Attack(false);

            Assert.That(battle.EnemyHp, Is.EqualTo(988));
            Assert.That(battle.PlayerHp, Is.EqualTo(986));
            Assert.That(battle.PreviewSkillDamage(0), Is.EqualTo(15));
            Assert.That(battle.PlayerMaxHp, Is.EqualTo(1000));
            Assert.That(battle.EnemyMaxHp, Is.EqualTo(1000));
        }

        private MonsterDefinition Monster(int hp, int attack, MapElement element = MapElement.Grass)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _assets.Add(monster);
            monster.Id = monster.DisplayName = element.ToString();
            monster.Element = element;
            monster.SkillProgression = new[] { BattleSkills.ForElement(element)[0].Id, BattleSkills.ForElement(element)[1].Id,
                BattleSkills.ForElement(element)[2].Id, BattleSkills.ForElement(element)[3].Id };
            monster.MaxHp = hp;
            monster.Attack = attack;
            monster.Defence = 0;
            monster.CritPercent = 0;
            return monster;
        }
    }
}
