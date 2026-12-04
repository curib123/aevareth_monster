using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class UtilityBattleAiTests
    {
        private readonly List<MonsterDefinition> _monsters = new List<MonsterDefinition>();

        [TearDown] public void TearDown()
        {
            foreach (var monster in _monsters) Object.DestroyImmediate(monster);
            _monsters.Clear();
        }

        private BattleState Battle(int seed, int tier, params string[] enemyMoves)
        {
            var player = Monster("player", "grass-leaf-dart");
            var enemy = Monster("enemy", enemyMoves);
            return new BattleState(player, enemy, true, seed, 50, 50,
                playerStats: new MonsterStats(1000, 20, 20, 0),
                enemyStats: new MonsterStats(1000, 100, 20, 0), difficultyTier: tier,
                enemyEquipment: enemyMoves.Select(BattleSkills.Find).ToArray());
        }

        private MonsterDefinition Monster(string id, params string[] skills)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            monster.Id = monster.DisplayName = id; monster.MaxHp = 1000; monster.Attack = 100;
            monster.Defence = 20; monster.CritPercent = 0; monster.SkillProgression = skills;
            monster.SkillUnlockLevels = Enumerable.Repeat(1, skills.Length).ToArray();
            _monsters.Add(monster); return monster;
        }

        private static BattleSnapshot Snapshot(BattleState battle) => (BattleSnapshot)typeof(BattleState)
            .GetMethod("CaptureSnapshot", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(battle, null);

        private BattleState Restore(BattleSnapshot state)
        {
            return (BattleState)typeof(BattleState).GetMethod("RestoreSnapshot", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { state, _monsters[_monsters.Count - 2], _monsters[_monsters.Count - 1],
                    new MonsterStats(state.playerStats.hp, state.playerStats.offence, state.playerStats.defence, state.playerStats.critical) });
        }

        [Test]
        public void DepletedAndShieldBlockedMovesAreExcludedAndQuickStrikeRemainsAvailable()
        {
            var state = Snapshot(Battle(9, 3, "dark-hollow-curse", "grass-leaf-dart"));
            state.player.shield = 300; state.player.shieldTurns = 1;
            var battle = Restore(state);
            Assert.That(battle.EnemyIntentSkill?.Id, Is.Not.EqualTo("dark-hollow-curse"));
            state.enemyMoves[1].uses = 0;
            Assert.That(Restore(state).EnemyIntentSkill, Is.Null);
            state.enemyMoves[0].uses = 0;
            Assert.That(Restore(state).EnemyIntent, Is.EqualTo("Quick strike"));
        }

        [Test]
        public void CriticalRecoveryCompetesWithDamageButGuaranteedKnockoutWins()
        {
            var state = Snapshot(Battle(4, 4, "grass-leaf-dart", "water-restoring-current"));
            state.enemy.hp = 200;
            Assert.That(Restore(state).EnemyIntentSkill.Id, Is.EqualTo("water-restoring-current"));
            state.enemyStats.hp = int.MaxValue; state.enemy.hp = int.MaxValue / 5;
            Assert.That(Restore(state).EnemyIntentSkill.Id, Is.EqualTo("water-restoring-current"), "Recovery utility must not overflow saturated HP.");
            state.enemyStats.hp = 1000; state.enemy.hp = 200;
            state.player.hp = 5;
            Assert.That(Restore(state).EnemyIntentSkill?.Id, Is.Not.EqualTo("water-restoring-current"));
        }

        [Test]
        public void HealingDoesNotRefreshAFullHealthBuffOrReplaceAnActiveShield()
        {
            var state = Snapshot(Battle(17, 3, "grass-leaf-dart", "water-restoring-current"));
            state.enemy.statuses[(int)StatusKind.Guard] = 1;
            state.enemy.supportSkillId = "water-restoring-current";
            Assert.That(Restore(state).EnemyIntentSkill?.Id, Is.Not.EqualTo("water-restoring-current"));
            state.enemy.statuses[(int)StatusKind.Guard] = 0;
            state.enemy.supportSkillId = null;
            state.enemy.shield = 200; state.enemy.shieldTurns = 1; state.enemy.hp = 200;
            Assert.That(Restore(state).EnemyIntentSkill?.Id, Is.Not.EqualTo("water-restoring-current"));
        }

        [Test]
        public void BasicStrikeCompetesWithChargedSkillsAndRecognizesItsOwnKnockout()
        {
            var state = Snapshot(Battle(11, 3, "grass-leaf-dart"));
            state.player.hp = 80; // Leaf Dart deals 75; the basic strike deals 90 against these frozen stats.
            var battle = Restore(state);
            Assert.That(battle.EnemyIntentSkill, Is.Null);
            Assert.That(battle.EnemyIntent, Is.EqualTo("Quick strike"));
            Assert.That(state.enemyMoves[0].uses, Is.GreaterThan(0));
        }

        [Test]
        public void ShieldBreakingRecognizesARealKnockoutThroughTheShield()
        {
            var state = Snapshot(Battle(31, 3, "grass-leaf-dart", "psychic-orbitfall-breaker", "water-restoring-current"));
            state.player.hp = 10; state.player.shield = 500; state.player.shieldTurns = 1;
            state.enemy.hp = 200;
            Assert.That(Restore(state).EnemyIntentSkill.Id, Is.EqualTo("psychic-orbitfall-breaker"));
        }

        [Test]
        public void ReflectingShieldValuesObservableIncomingPressureWithinItsCapacity()
        {
            const string reflecting = "wood-bark-palisade", ordinary = "wood-woven-bark";
            var state = Snapshot(Battle(31, 4, reflecting, ordinary));
            state.enemy.hp = 500;
            int Score(string id) => (int)typeof(BattleState).GetMethod("UtilityScore", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(Restore(state), new object[] { BattleSkills.Find(id) });
            int lowPressure = Score(reflecting), ordinaryScore = Score(ordinary);
            state.playerStats.offence = 500;
            int atCapacity = Score(reflecting);
            Assert.That(atCapacity, Is.GreaterThan(lowPressure));
            Assert.That(Score(ordinary), Is.EqualTo(ordinaryScore));
            state.playerStats.offence = 1000;
            Assert.That(Score(reflecting), Is.EqualTo(atCapacity));
        }

        [Test]
        public void AdvancedControllerEquipsAndExecutesItsLearnedConditionPair()
        {
            const string setup = "electric-chainspark-lash", payoff = "electric-voltstride-knee";
            var player = Monster("player", "grass-leaf-dart");
            var enemy = Monster("enemy", "electric-lightning-dash", setup, payoff, "electric-faraday-lattice",
                "grass-thornbind");
            enemy.Element = MapElement.Electric;
            enemy.SkillUnlockLevels = new[] { 80, 15, 65, 45, 10 };
            var playerStats = new MonsterStats(1000, 20, 20, 0);
            var enemyStats = new MonsterStats(1000, 80, 20, 0);
            var legacy = EnemyLoadouts.For(enemy, 50, enemyStats, 11, EnemyStrategy.Controller, 2);
            Assert.That(legacy.Select(s => s.Id), Does.Not.Contain(payoff));

            var battle = new BattleState(player, enemy, true, 11, 80, 80, playerStats: playerStats,
                enemyStats: enemyStats, strategy: EnemyStrategy.Controller, difficultyTier: 5);
            Assert.That(Snapshot(battle).enemyMoves.Select(m => m.id), Is.EquivalentTo(new[] {
                "electric-lightning-dash", setup, payoff, "electric-faraday-lattice"
            }));
            Assert.That(battle.EnemyIntentSkill.Id, Is.EqualTo(setup));
            battle.Attack(false);
            Assert.That(battle.PlayerCondition, Is.EqualTo(ElementalCondition.Shock));
            Assert.That(battle.EnemyIntentSkill.Id, Is.EqualTo(payoff));
            battle.Attack(false);
            Assert.That(battle.LastEnemyCombo, Is.True);
            Assert.That(battle.PlayerCondition, Is.EqualTo(ElementalCondition.None));
        }

        [Test]
        public void ChoiceVariesAmongGoodMovesAndHigherDifficultyNarrowsTheBand()
        {
            var lowerTierChoices = new HashSet<string>();
            for (int seed = 0; seed < 64; seed++)
            {
                lowerTierChoices.Add(Battle(seed, 2, "grass-leaf-dart", "grass-seed-lance").EnemyIntentSkill?.Id ?? "basic");
                Assert.That(Battle(seed, 5, "grass-leaf-dart", "grass-seed-lance").EnemyIntentSkill?.Id,
                    Is.Not.EqualTo("grass-leaf-dart"));
            }
            Assert.That(lowerTierChoices, Is.EquivalentTo(new[] { "grass-leaf-dart", "grass-seed-lance", "basic" }));
        }

        [Test]
        public void IntentAndCombatRandomPositionSurviveRepeatedPlanningAndReload()
        {
            var battle = Battle(22, 2, "grass-leaf-dart", "grass-seed-lance");
            var state = Snapshot(battle); string intent = battle.EnemyIntent;
            var plan = typeof(BattleState).GetMethod("PlanEnemyIntent", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int i = 0; i < 10; i++) plan.Invoke(battle, null);
            Assert.That(battle.EnemyIntent, Is.EqualTo(intent));
            Assert.That(Snapshot(battle).randomPosition, Is.EqualTo(state.randomPosition));
            var resumed = Restore(state);
            Assert.That(resumed.EnemyIntent, Is.EqualTo(intent));
            battle.Attack(false); resumed.Attack(false);
            Assert.That(resumed.PlayerHp, Is.EqualTo(battle.PlayerHp));
            Assert.That(resumed.LastEnemyCritical, Is.EqualTo(battle.LastEnemyCritical));
            Assert.That(Snapshot(resumed).randomPosition, Is.EqualTo(Snapshot(battle).randomPosition));
        }

        [Test]
        public void ExistingCheckpointKeepsItsPreviousChooser()
        {
            var state = Snapshot(Battle(7, 2, "grass-leaf-dart", "grass-seed-lance"));
            state.rules.useUtilityTactics = false;
            var resumed = Restore(state);
            Assert.That(resumed.EnemyIntentSkill.Id, Is.EqualTo("grass-seed-lance"));
            Assert.That(Snapshot(resumed).rules.useUtilityTactics, Is.False);
        }
    }
}
