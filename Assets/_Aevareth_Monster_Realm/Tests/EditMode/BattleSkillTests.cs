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
        public void ElementDamageCatalogsAreReadOnlyAndContainAtMostFourNativeMoves()
        {
            var move = BattleSkills.Find("grass-leaf-dart");
            Assert.That(BattleSkills.ForElement(MapElement.Grass), Has.Count.EqualTo(4));
            foreach (MapElement element in Elements.All)
            {
                IReadOnlyList<BattleSkill> skills = BattleSkills.ForElement(element);
                Assert.That(BattleSkills.ForElement(element), Is.SameAs(skills));
                Assert.That(skills.All(skill => skill.Element == element && skill.DealsDamage &&
                    BattleSkills.Find(skill.Id) == skill), Is.True);
                var list = (IList<BattleSkill>)skills;
                Assert.That(list.IsReadOnly, Is.True);
                Assert.Throws<NotSupportedException>(() => list.Add(move));
                Assert.Throws<NotSupportedException>(() => list[0] = move);
                IReadOnlyList<BattleSkill> native = BattleSkills.NativeLearnset(element);
                Assert.That(native.All(skill => skill.Element == element), Is.True);
                Assert.That(native.Select(skill => skill.UnlockLevel), Is.Ordered);
                Assert.That(skills, Is.EqualTo(native.Where(skill => skill.DealsDamage).Take(4)));
            }
        }

        [Test]
        public void CombatClassificationPreservesTargetsHitsAndPresentationRolesAcrossTheRegistry()
        {
            foreach (var move in BattleSkills.All)
            {
                bool self = move.Kind == SkillKind.Buff || move.Kind == SkillKind.Shield;
                Assert.That(move.Target, Is.EqualTo(self ? SkillTarget.Self : SkillTarget.Opponent), move.Id);
                Assert.That(move.Role.ToString(), Is.EqualTo(move.Kind.ToString()), move.Id);
                Assert.That(move.HitCount, Is.EqualTo(move.DealsDamage ? move.Effects?.Hits ?? 1 : 0), move.Id);
                Assert.That(move.EffectComponents.HasFlag(SkillEffectComponents.Damage), Is.EqualTo(move.DealsDamage), move.Id);
                Assert.That(move.EffectComponents.HasFlag(SkillEffectComponents.MultiHit), Is.EqualTo(move.HitCount > 1), move.Id);
                Assert.That(move.DeliveryMethod, Is.Not.EqualTo(SkillDeliveryMethod.Inferred), move.Id);
            }
        }

        [TestCase("grass-leaf-dart", SkillCategory.Offensive, SkillDeliveryMethod.Projectile, SkillTier.Basic,
            SkillEffectComponents.Damage)]
        [TestCase("electric-lightning-strike", SkillCategory.Offensive, SkillDeliveryMethod.FallingStrike, SkillTier.Expert,
            SkillEffectComponents.Damage)]
        [TestCase("grass-root-aegis", SkillCategory.Defensive, SkillDeliveryMethod.SelfActivation, SkillTier.Common,
            SkillEffectComponents.Shield)]
        [TestCase("poison-venomglass-dart", SkillCategory.Hybrid, SkillDeliveryMethod.Projectile, SkillTier.Advanced,
            SkillEffectComponents.Damage | SkillEffectComponents.StatusApplication)]
        [TestCase("wood-sapwood-mend", SkillCategory.Hybrid, SkillDeliveryMethod.SelfActivation, SkillTier.Common,
            SkillEffectComponents.Healing | SkillEffectComponents.DefenceModifier | SkillEffectComponents.StatusApplication)]
        [TestCase("dark-moonclaw-rend", SkillCategory.Hybrid, SkillDeliveryMethod.DirectStrike, SkillTier.Expert,
            SkillEffectComponents.Damage | SkillEffectComponents.LifeSteal)]
        [TestCase("tech-offset-scan", SkillCategory.Hybrid, SkillDeliveryMethod.EnemyActivation, SkillTier.Advanced,
            SkillEffectComponents.Damage | SkillEffectComponents.CriticalModifier | SkillEffectComponents.StatusApplication)]
        [TestCase("electric-static-interference", SkillCategory.Disruption, SkillDeliveryMethod.EnemyActivation, SkillTier.Advanced,
            SkillEffectComponents.CriticalModifier | SkillEffectComponents.StatusApplication)]
        public void ClassificationDescribesTheActualCombinedEffects(string id, SkillCategory category,
            SkillDeliveryMethod delivery, SkillTier tier, SkillEffectComponents components)
        {
            var skill = BattleSkills.Find(id);
            Assert.That(skill.Category, Is.EqualTo(category));
            Assert.That(skill.DeliveryMethod, Is.EqualTo(delivery));
            Assert.That(skill.Tier, Is.EqualTo(tier));
            Assert.That(skill.EffectComponents, Is.EqualTo(components));
        }

        [TestCase("grass-thornbind", SkillDeliveryMethod.GroundEruption, 1)]
        [TestCase("dark-nightraven-volley", SkillDeliveryMethod.SummonedAttack, 1)]
        [TestCase("electric-chainspark-lash", SkillDeliveryMethod.PulsingBeam, 3)]
        [TestCase("light-sunpierce-ray", SkillDeliveryMethod.ContinuousBeam, 1)]
        [TestCase("poison-toxic-spore-rain", SkillDeliveryMethod.FallingStrike, 3)]
        [TestCase("water-waterlogged-drag", SkillDeliveryMethod.FallingStrike, 1)]
        [TestCase("dark-hollow-curse", SkillDeliveryMethod.EnemyActivation, 0)]
        public void ReviewedDeliveryDescribesTheCutWithoutChangingTargetOrHitCount(string id,
            SkillDeliveryMethod delivery, int hits)
        {
            var skill = BattleSkills.Find(id);
            Assert.That(skill.DeliveryMethod, Is.EqualTo(delivery));
            Assert.That(skill.HitCount, Is.EqualTo(hits));
            Assert.That(skill.Target, Is.EqualTo(SkillTarget.Opponent));
        }

        [Test]
        public void ActiveCatalogHasUniqueIdsAndRejectsUnknownElements()
        {
            Assert.That(BattleSkills.All, Has.Count.EqualTo(14 + BattleSkillPipeline.Promoted.Count), "Hand-authored skills plus promoted pipeline skills.");
            Assert.That(BattleSkills.All.Select(skill => skill.Id).Distinct().Count(), Is.EqualTo(14 + BattleSkillPipeline.Promoted.Count));
            foreach (BattleSkill skill in BattleSkills.All) Assert.That(BattleSkills.Find(skill.Id), Is.SameAs(skill));
            Assert.That(BattleSkills.Find("unknown-future-move"), Is.Null);
            Assert.Throws<ArgumentOutOfRangeException>(() => BattleSkills.ForElement((MapElement)99));
        }

        [Test]
        public void SurvivingOriginalMovesKeepTheirSaveIds()
        {
            foreach (string id in new[] { "grass-leaf-dart", "electric-lightning-dash", "grass-grovebark-bulwark",
                "grass-root-aegis", "grass-thornbind",
                "grass-seed-lance", "water-pressure-needle" })
                Assert.That(BattleSkills.Find(id), Is.Not.Null, id);
            Assert.That(BattleSkills.Find("grass-grove-focus"), Is.Null);
            Assert.That(BattleSkills.MigrateRetiredId("grass-grove-focus"), Is.EqualTo("grass-grovebark-bulwark"));
            var strike = BattleSkills.Find("electric-lightning-strike");
            Assert.That(strike.Element, Is.EqualTo(MapElement.Electric));
            Assert.That(strike.Kind, Is.EqualTo(SkillKind.Ranged));
            Assert.That(strike.PowerPercent, Is.EqualTo(180));
            var blitz = BattleSkills.Find("air-skyfang-blitz");
            Assert.That(blitz.Element, Is.EqualTo(MapElement.Air));
            Assert.That(blitz.Kind, Is.EqualTo(SkillKind.Direct));
            Assert.That(blitz.MaxUses, Is.EqualTo(6));
            var rend = BattleSkills.Find("dark-moonclaw-rend");
            Assert.That(rend.Element, Is.EqualTo(MapElement.Dark));
            Assert.That(rend.Kind, Is.EqualTo(SkillKind.Direct));
            Assert.That(rend.PowerPercent, Is.EqualTo(180), "Dark's lifesteal strike (2026-11-12): 180% with Drain.");
            Assert.That(rend.Behavior, Is.EqualTo(SkillBehavior.Drain));
            Assert.That(rend.MaxUses, Is.EqualTo(6));
            var orbit = BattleSkills.Find("psychic-orbitfall-breaker");
            Assert.That(orbit.Element, Is.EqualTo(MapElement.Psychic));
            Assert.That(orbit.Kind, Is.EqualTo(SkillKind.Direct));
            Assert.That(orbit.PowerPercent, Is.EqualTo(200));
            Assert.That(orbit.MaxUses, Is.EqualTo(5));
            Assert.That(orbit.Behavior, Is.EqualTo(SkillBehavior.Shatter), "Its five uses buy a distinct role: breaking shields.");
            var ravens = BattleSkills.Find("dark-nightraven-volley");
            Assert.That(ravens.Element, Is.EqualTo(MapElement.Dark));
            Assert.That(ravens.Kind, Is.EqualTo(SkillKind.Ranged));
            Assert.That(ravens.PowerPercent, Is.EqualTo(140));
            Assert.That(ravens.MaxUses, Is.EqualTo(15));
        }

        [Test]
        public void LevelFifteenBattleStartsWithFourAuthoredMovesAndFullUses()
        {
            foreach (MapElement element in Elements.All.Where(element => BattleSkills.NativeLearnset(element).Count >= 4))
            {
                BattleState battle = Battle(element, MapElement.Water);
                Assert.That(battle.Skills.Select(skill => skill.Id), Is.EqualTo(battle.PlayerMonster.SkillProgression.Take(4)));
                Assert.That(battle.Skills, Has.Count.EqualTo(4));
                for (int i = 0; i < battle.Skills.Count; i++)
                {
                    Assert.That(battle.CanUseSkill(i), Is.True);
                    Assert.That(battle.GetSkillUses(i), Is.EqualTo(battle.Skills[i].MaxUses));
                }
                Assert.That(battle.EnemyIntent, Is.Not.Empty);
            }
        }

        [Test]
        public void LevelOneBattleStartsWithOnlyTheFirstAuthoredMove()
        {
            var player = Monster(MapElement.Grass, 1000, 8);
            var enemy = Monster(MapElement.Water, 1000, 1);
            var battle = new BattleState(player, enemy, false, 0);
            Assert.That(battle.Skills.Select(skill => skill.Id), Is.EqualTo(new[] { player.SkillProgression[0] }));
            Assert.That(battle.CanUseSkill(0), Is.True);
            Assert.That(battle.CanUseSkill(1), Is.False);
        }

        [TestCase(0)]
        [TestCase(1)]
        public void DamagingSkillSpendsOneUseAndResolvesOneEnemyAction(int index)
        {
            BattleState battle = Battle(MapElement.Grass, MapElement.Grass);
            int expected = battle.PreviewSkillDamage(index);
            int uses = battle.GetSkillUses(index);
            int energy = battle.PlayerEnergy;
            Assert.That(battle.TryUseSkill(index), Is.True);
            Assert.That(battle.GetSkillUses(index), Is.EqualTo(uses - 1));
            Assert.That(battle.PlayerEnergy, Is.EqualTo(energy));
            Assert.That(battle.LastPlayerDamage, Is.EqualTo(expected));
            Assert.That(battle.EnemyHp, Is.EqualTo(1000 - expected));
            Assert.That(battle.PlayerHp, Is.EqualTo(1000 - battle.LastEnemyDamage));
            Assert.That(battle.LastEnemyActed, Is.True);
            Assert.That(battle.TurnNumber, Is.EqualTo(1));
            Assert.That(battle.LastMessage, Does.Contain(battle.Skills[index].DisplayName));
        }

        [TestCase(MapElement.Grass, MapElement.Water, 1.5f, 21)]
        [TestCase(MapElement.Water, MapElement.Fire, 0.75f, 11)]
        [TestCase(MapElement.Water, MapElement.Grass, 0.75f, 11)]
        [TestCase(MapElement.Grass, MapElement.Fire, 1.5f, 21)]
        [TestCase(MapElement.Grass, MapElement.Psychic, 0.75f, 11)]
        [TestCase(MapElement.Water, MapElement.Water, 1f, 14)]
        public void SkillsUseTheTenElementEffectivenessTable(MapElement player, MapElement enemy, float multiplier, int damage)
        {
            BattleState battle = Battle(player, enemy, attack: 16);
            Assert.That(battle.SkillEffectiveness, Is.EqualTo(multiplier));
            // At 16 offence, Leaf Dart (85%) and Pressure Needle (90%) both round to 14 before effectiveness.
            Assert.That(battle.Skills[0].Id, Is.EqualTo(player == MapElement.Grass ? "grass-leaf-dart" : "water-pressure-needle"));
            Assert.That(battle.PreviewSkillDamage(0), Is.EqualTo(damage));
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.EnemyHp, Is.EqualTo(1000 - damage));
        }

        [Test]
        public void NonDamagingMovesHaveZeroDamagePreviewAndNeverFakeAHit()
        {
            var skills = new[] { BattleSkills.Find("grass-grovebark-bulwark"), BattleSkills.Find("grass-root-aegis") };
            var player = Monster(MapElement.Grass, 1000, 8);
            player.SkillProgression = skills.Select(skill => skill.Id).ToArray();
            var battle = new BattleState(player, Monster(MapElement.Grass, 1000, 1), false, 0, 20, 1,
                equippedSkills: skills);
            for (int index = 0; index < skills.Length; index++)
            {
                Assert.That(battle.PreviewSkillDamage(index), Is.Zero);
                Assert.That(battle.TryUseSkill(index), Is.True);
                Assert.That(battle.EnemyHp, Is.EqualTo(1000));
                Assert.That(battle.LastPlayerDamage, Is.Zero);
                Assert.That(battle.LastPlayerCritical, Is.False);
            }
            Assert.That(battle.PlayerShield, Is.Positive);
        }

        [Test]
        public void ExhaustedDirectMoveDoesNotConsumeATurnAndBasicStrikesCannotRefillIt()
        {
            var moves = new[] { BattleSkills.Find("grass-leaf-dart"), BattleSkills.Find("grass-bramblequake-stomp") };
            var player = Monster(MapElement.Grass, 10000, 8);
            player.SkillProgression = moves.Select(move => move.Id).ToArray();
            var enemy = Monster(MapElement.Water, 10000, 1);
            var battle = new BattleState(player, enemy, false, 0, moves[1].UnlockLevel, 1,
                playerStats: new MonsterStats(10000, 8, 0, 0), equippedSkills: moves);
            Assert.That(battle.Skills[1].Kind, Is.EqualTo(SkillKind.Direct));
            for(int i=0;i<battle.Skills[1].MaxUses;i++) Assert.That(battle.TryUseSkill(1),Is.True);
            int hp=battle.PlayerHp, enemyHp=battle.EnemyHp, turn=battle.TurnNumber;
            Assert.That(battle.GetSkillUses(1),Is.Zero); Assert.That(battle.TryUseSkill(1),Is.False);
            Assert.That(battle.PlayerHp,Is.EqualTo(hp)); Assert.That(battle.EnemyHp,Is.EqualTo(enemyHp)); Assert.That(battle.TurnNumber,Is.EqualTo(turn));
            Assert.That(battle.LastMessage,Does.Contain("no uses"));
            battle.Attack(false); Assert.That(battle.GetSkillUses(1),Is.Zero); Assert.That(battle.CanUseSkill(0),Is.True);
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
            int uses = battle.GetSkillUses(0);
            for (int i = 0; i < 10; i++)
            {
                Assert.That(battle.CanUseSkill(0), Is.True);
                Assert.That(battle.PreviewSkillDamage(0), Is.EqualTo(5));
                Assert.That(battle.EnemyIntent, Is.EqualTo(intent));
            }
            Assert.That(battle.GetSkillUses(0), Is.EqualTo(uses));
            Assert.That(battle.TurnNumber, Is.Zero);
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
            Assert.That(battle.LastMessage, Does.Contain(battle.Skills[0].DisplayName));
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
        public void LegacySpecialUsesTheSecondMoveAndCannotBypassItsUseLimit()
        {
            BattleState battle=Battle(MapElement.Grass,MapElement.Grass);
            for(int i=0;i<battle.Skills[1].MaxUses;i++) battle.Attack(true);
            Assert.That(battle.GetSkillUses(1),Is.Zero);
            int hp=battle.PlayerHp, enemyHp=battle.EnemyHp, turn=battle.TurnNumber;
            battle.Attack(true);
            Assert.That(battle.PlayerHp,Is.EqualTo(hp)); Assert.That(battle.EnemyHp,Is.EqualTo(enemyHp)); Assert.That(battle.TurnNumber,Is.EqualTo(turn));
        }

        [TestCase(MapElement.Water)]
        [TestCase(MapElement.Fire)]
        [TestCase(MapElement.Grass)]
        public void ExtremeOffenceSaturatesWithoutOverflow(MapElement enemyElement)
        {
            MonsterDefinition player = Monster(MapElement.Grass, 1000, int.MaxValue);
            MonsterDefinition enemy = Monster(enemyElement, int.MaxValue, 1);
            BattleSkill strongest = BattleSkills.Find("grass-seed-lance");
            var battle = new BattleState(player, enemy, false, 0, 40, 1, null,
                new MonsterStats(1000, int.MaxValue, 0, 0f), new[] { strongest });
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
            new BattleState(Monster(player, 1000, attack), Monster(enemy, enemyHp, enemyAttack), isTrainer, seed,
                15, 1, playerStats: new MonsterStats(1000, attack, 0, 0),
                enemyStats: new MonsterStats(enemyHp, enemyAttack, 0, 0));

        private MonsterDefinition Monster(MapElement element, int hp, int attack)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _assets.Add(monster);
            monster.Id = monster.DisplayName = element.ToString();
            monster.Element = element;
            var native = BattleSkills.NativeLearnset(element);
            monster.SkillProgression = native.Select(skill => skill.Id).ToArray();
            monster.MaxHp = hp;
            monster.Attack = attack;
            monster.Defence = monster.CritPercent = 0;
            monster.Passive = PassiveKind.None;
            return monster;
        }
    }
}
