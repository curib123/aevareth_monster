using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class ConfigurableProgressionTests
    {
        private GameBalance _rules, _previous;
        private static readonly FieldInfo CurrentRules = typeof(GameBalance).GetField("_current", BindingFlags.NonPublic | BindingFlags.Static);

        [SetUp]
        public void SetUp()
        {
            _previous = (GameBalance)CurrentRules.GetValue(null);
            _rules = ScriptableObject.CreateInstance<GameBalance>();
            CurrentRules.SetValue(null, _rules);
        }

        [TearDown]
        public void TearDown()
        {
            CurrentRules.SetValue(null, _previous);
            Object.DestroyImmediate(_rules);
        }

        [Test]
        public void AuthoredPopulationBudgetsGrowAcrossChaptersAndAllowCourseOverrides()
        {
            var rules = Resources.Load<GameBalance>(GameBalance.ResourcePath);
            Assert.That(rules, Is.Not.Null);
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                var first = rules.CampaignPopulationFor(1, map);
                Assert.That((first.WildCount, first.TrainerCount, first.ChestCount), Is.EqualTo((5, 1, 2)));
                var previous = first;
                for (int chapter = 2; chapter <= 24; chapter++)
                {
                    var current = rules.CampaignPopulationFor(chapter, map);
                    Assert.That(current.WildCount, Is.GreaterThan(previous.WildCount), $"Chapter {chapter}");
                    Assert.That(current.TrainerCount, Is.GreaterThanOrEqualTo(previous.TrainerCount), $"Chapter {chapter}");
                    Assert.That(current.ChestCount, Is.GreaterThanOrEqualTo(previous.ChestCount), $"Chapter {chapter}");
                    previous = current;
                }
                Assert.That((previous.WildCount, previous.TrainerCount, previous.ChestCount), Is.EqualTo((50, 15, 10)));

                map.IsEndless = true;
                var endless = rules.CampaignPopulationFor(25, map);
                Assert.That((endless.WildCount, endless.TrainerCount, endless.ChestCount), Is.EqualTo((24, 6, 4)));
                map.OverrideGameplayPopulation = true;
                map.GameplayPopulationOverride = new GameplayPopulation(8, 2, 1);
                var overridden = rules.CampaignPopulationFor(25, map);
                Assert.That((overridden.WildCount, overridden.TrainerCount, overridden.ChestCount), Is.EqualTo((8, 2, 1)));
            }
            finally { Object.DestroyImmediate(map); }
        }

        [TestCase(1, 75, 90)]
        [TestCase(5, 75, 90)]
        [TestCase(6, 85, 100)]
        [TestCase(10, 85, 100)]
        [TestCase(11, 95, 100)]
        [TestCase(21, 100, 100)]
        [TestCase(51, 100, 100)]
        public void PostgameDifficultyUsesTheAuthoredBandAndKeepsTheNormalLevelCap(int tier, int minimum, int maximum)
        {
            var rules = Resources.Load<GameBalance>(GameBalance.ResourcePath);
            var band = rules.PostgameLevelsForTier(tier);
            Assert.That((band.MinimumLevel, band.MaximumLevel), Is.EqualTo((minimum, maximum)));
            Assert.That(rules.IsValid, Is.True);
            _rules.PostgameLevelBands[0] = new PostgameLevelBand(1, 75, MonsterGrowth.MaxLevel + 1);
            Assert.That(_rules.IsValid, Is.False);
        }

        [TestCase(NodeTrigger.Npc, 1, 55, 0)]
        [TestCase(NodeTrigger.Wild, 0, 55, 0)]
        [TestCase(NodeTrigger.Trainer, 1, -1, 0)]
        [TestCase(NodeTrigger.Boss, 1, 90, -1)]
        public void RejectsInvalidPostgameObjectivesThroughTheBalanceEntryPoint(NodeTrigger trigger, int count, int coins, int crystals)
        {
            var valid = _rules.PostgameObjectiveRotation[0];
            _rules.PostgameObjectiveRotation = new[] { valid, new PostgameObjective(trigger, count, coins, crystals) };
            Assert.That(_rules.IsValid, Is.False);
            Assert.Throws<InvalidOperationException>(() => _ = GameBalance.Current);
        }

        [Test]
        public void CurrentPostgameRotationValidatesAndCanBeDisabledWithAnEmptyRotation()
        {
            var authored = Resources.Load<GameBalance>(GameBalance.ResourcePath);
            Assert.That(authored, Is.Not.Null);
            Assert.That(authored.IsValid, Is.True);
            Assert.That(_rules.PostgameObjectiveRotation, Is.Not.Empty);
            _rules.PostgameObjectiveRotation = Array.Empty<PostgameObjective>();
            Assert.That(GameBalance.Current, Is.SameAs(_rules));
            _rules.PostgameObjectiveRotation = null;
            Assert.That(GameBalance.Current, Is.SameAs(_rules));
        }

        [Test]
        public void RejectsInvalidCourseCurvesThroughTheBalanceEntryPoint()
        {
            var targets = _rules.CampaignPopulationTargets;
            _rules.CampaignPopulationTargets = new[] { new CampaignPopulationTarget(2, 5, 1, 2) };
            Assert.Throws<InvalidOperationException>(() => _ = GameBalance.Current);
            _rules.CampaignPopulationTargets = targets;
            _rules.CampaignObjectiveTargets[0].Steps = 1;
            Assert.Throws<InvalidOperationException>(() => _ = GameBalance.Current);
            _rules.CampaignObjectiveTargets[0].Steps = 3;
            _rules.ObjectiveStepKinds[0] = (ObjectiveStepKind)99;
            Assert.Throws<InvalidOperationException>(() => _ = GameBalance.Current);
        }

        [Test]
        public void EndlessRouteStillCapsAtTheLargestSavedDepth()
        {
            _rules.EndlessDepthsPerObjectiveStep = 1;
            Assert.That(GameBalance.Current.EndlessObjectiveStepsFor(int.MaxValue), Is.EqualTo(_rules.EndlessMaxObjectiveSteps));
        }

        [TestCase(1, 0)] [TestCase(2, 34)] [TestCase(3, 82)] [TestCase(10, 817)]
        [TestCase(20, 3115)] [TestCase(40, 12379)] [TestCase(80, 51578)] [TestCase(100, 82656)]
        public void DefaultCurveKeepsExistingEarnedLevels(int level, int threshold)
        {
            Assert.That(_rules.IsValid, Is.True);
            Assert.That(MonsterGrowth.ExperienceForLevel(level), Is.EqualTo(threshold));
            Assert.That(MonsterGrowth.LevelFromExperience(threshold), Is.EqualTo(level));
            if (level > 1) Assert.That(MonsterGrowth.LevelFromExperience(threshold - 1), Is.EqualTo(level - 1));
        }

        [Test]
        public void DefaultThresholdAndBattleRewardParityCoversEveryLevelAndEncounterType()
        {
            for (int level = 1; level <= 100; level++)
            {
                Assert.That(MonsterGrowth.ExperienceForLevel(level), Is.EqualTo(OriginalThreshold(level)), "threshold " + level);
                foreach (int participant in new[] { 1, level, 100 })
                foreach (int tier in new[] { 0, 5 })
                for (int kind = 0; kind < 3; kind++)
                {
                    int expected = OriginalReward(level, participant, kind, tier);
                    Assert.That(MonsterGrowth.RewardExperience(level, kind > 0, kind == 2, participant, tier), Is.EqualTo(expected));
                    Assert.That(MonsterGrowth.RewardExperience(level, kind > 0, kind == 2, participant, tier, true), Is.EqualTo(expected));
                }
            }
        }

        [Test]
        public void CurveChangesRequireAnExplicitVersionAndRejectInvalidOrOverflowingCoefficients()
        {
            var curve = ExperienceCurveProfile.Default;
            curve.BaseSpan = 35;
            Assert.That(curve.IsValid, Is.False, "Version 1 identifies the existing saved curve.");
            curve.Version = 2;
            Assert.That(curve.IsValid, Is.True);
            curve.CubicDenominator = 0;
            Assert.That(curve.IsValid, Is.False);
            Assert.Throws<InvalidOperationException>(() => curve.ExperienceForLevel(100));
            curve.CubicDenominator = 168;
            curve.LinearTerm = -1;
            Assert.That(curve.IsValid, Is.False);
            curve.LinearTerm = int.MaxValue;
            Assert.That(curve.IsValid, Is.False);
            curve.LinearTerm = 0;
            curve.BaseSpan = int.MaxValue;
            Assert.That(curve.IsValid, Is.False);
        }

        [Test]
        public void ConfiguredCurveIsStrictlyIncreasingAndClampsLevelBoundaries()
        {
            _rules.ExperienceCurve = new ExperienceCurveProfile { Version = 2, BaseSpan = 18, LinearTerm = 3, CubicNumerator = 2, CubicDenominator = 75 };
            Assert.That(_rules.IsValid, Is.True);
            int previous = -1;
            for (int level = 1; level <= 100; level++)
            {
                int xp = MonsterGrowth.ExperienceForLevel(level);
                Assert.That(xp, Is.GreaterThan(previous));
                Assert.That(MonsterGrowth.LevelFromExperience(xp), Is.EqualTo(level));
                previous = xp;
            }
            Assert.That(MonsterGrowth.ExperienceForLevel(int.MinValue), Is.Zero);
            Assert.That(MonsterGrowth.ExperienceForLevel(int.MaxValue), Is.EqualTo(MonsterGrowth.MaxExperience));
            Assert.That(MonsterGrowth.LevelFromExperience(int.MinValue), Is.EqualTo(1));
            Assert.That(MonsterGrowth.LevelFromExperience(int.MaxValue), Is.EqualTo(100));
        }

        [Test]
        public void CurveMigrationPreservesEveryEarnedLevelAndFractionWithinRounding()
        {
            var source = ExperienceCurveProfile.Default;
            var target = new ExperienceCurveProfile { Version = 2, BaseSpan = 17, LinearTerm = 11, CubicNumerator = 4, CubicDenominator = 123 };
            for (int level = 1; level < 100; level++)
            {
                int oldSpan = source.ExperienceSpanForLevel(level), newSpan = target.ExperienceSpanForLevel(level);
                foreach (int within in new[] { 0, oldSpan / 2, oldSpan - 1 })
                {
                    int xp = source.ExperienceForLevel(level) + within;
                    int migrated = MonsterGrowth.MigrateExperience(xp, source, target);
                    Assert.That(target.LevelFromExperience(migrated), Is.EqualTo(level));
                    double fraction = (migrated - target.ExperienceForLevel(level)) / (double)newSpan;
                    Assert.That(Math.Abs(fraction - within / (double)oldSpan), Is.LessThanOrEqualTo(1.0 / newSpan));
                }
            }
            Assert.That(MonsterGrowth.MigrateExperience(source.MaxExperience, source, target), Is.EqualTo(target.MaxExperience));
            Assert.That(MonsterGrowth.MigrateExperience(int.MaxValue, source, target), Is.EqualTo(target.MaxExperience));
            Assert.That(MonsterGrowth.MigrateExperience(-1, source, target), Is.Zero);
            Assert.That(source.SameCurve(source.Copy()), Is.True);
            Assert.That(source.SameCurve(target), Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MissingVersion17ProfileUsesThePinnedDefaultBeforeApplyingCurrentTuning(bool customized)
        {
            var source = ExperienceCurveProfile.Default;
            int originalExperience = source.ExperienceForLevel(20) + source.ExperienceSpanForLevel(20) / 2;
            if (customized)
                _rules.ExperienceCurve = new ExperienceCurveProfile { Version = 2, BaseSpan = 17, LinearTerm = 11, CubicNumerator = 4, CubicDenominator = 123 };
            int expected = MonsterGrowth.MigrateExperience(originalExperience, source, _rules.ExperienceCurve);
            if (customized) Assert.That(expected, Is.Not.EqualTo(originalExperience), "The fixture must distinguish source and target curves.");
            string directory = Path.Combine(Path.GetTempPath(), "aevareth-missing-curve-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = Path.Combine(directory, "world.json");
                string original = "{\"version\":17,\"coins\":5,\"monsterExperience\":[{\"monsterId\":\"fixture-hero\",\"experience\":" + originalExperience + "}]}";
                File.WriteAllText(path, original);
                var session = new WorldSession(path);
                Assert.That(session.LastError, Is.Empty);
                Assert.That(session.LoadedSaveVersion, Is.EqualTo(17));
                Assert.That(session.Progress.GetMonsterExperience("fixture-hero"), Is.EqualTo(expected));
                Assert.That(session.Progress.GetMonsterLevel("fixture-hero"), Is.EqualTo(20));
                Assert.That(session.Progress.Coins, Is.EqualTo(5));
                Assert.That(File.ReadAllText(path), Is.EqualTo(original), "Opening and migrating must leave the original document intact.");
                Assert.That(session.Save(), Is.True, session.LastError);
                var saved = JsonUtility.FromJson<SavedCurveSnapshot>(File.ReadAllText(path));
                Assert.That(saved.experienceCurve.SameCurve(_rules.ExperienceCurve), Is.True);
                var reopened = new WorldSession(path);
                Assert.That(reopened.LastError, Is.Empty);
                Assert.That(reopened.Progress.GetMonsterExperience("fixture-hero"), Is.EqualTo(expected));
            }
            finally { Directory.Delete(directory, true); }
        }

        [Test]
        public void LegacyMigrationAndLargeValidCurvesUseWideArithmetic()
        {
            _rules.ExperienceCurve = new ExperienceCurveProfile { Version = 2, BaseSpan = 20000000, LinearTerm = 0, CubicNumerator = 0, CubicDenominator = 1 };
            Assert.That(_rules.IsValid, Is.True);
            var source = ExperienceCurveProfile.Default;
            int before = source.ExperienceForLevel(80) + source.ExperienceSpanForLevel(80) - 1;
            int migrated = MonsterGrowth.MigrateExperience(before, source, _rules.ExperienceCurve);
            Assert.That(MonsterGrowth.LevelFromExperience(migrated), Is.EqualTo(80));
            var migrateLegacy = typeof(MonsterGrowth).GetMethod("MigrateLegacyExperience", BindingFlags.NonPublic | BindingFlags.Static);
            int oldNext = 10 * 80 * 83;
            int legacy = (int)migrateLegacy.Invoke(null, new object[] { oldNext - 1 });
            Assert.That(MonsterGrowth.LevelFromExperience(legacy), Is.EqualTo(80));
            Assert.That(legacy, Is.GreaterThan(MonsterGrowth.ExperienceForLevel(80)));
            _rules.BattleExperienceScale = 2;
            _rules.BattleExperiencePaceBase = 5;
            _rules.BattleExperiencePaceDecay = 0;
            _rules.BossExperienceMultiplier = 10;
            _rules.BattleExperienceDifficultyStep = 1;
            _rules.MaximumExperienceRatio = 3;
            Assert.That(MonsterGrowth.RewardExperience(100, true, true, 1, 5), Is.EqualTo(int.MaxValue));
        }

        [Test]
        public void RepeatAndDifficultyTuningAreExplicitAndLeaveFirstWinsUnchanged()
        {
            int first = MonsterGrowth.RewardExperience(50, false, false, 50);
            _rules.RepeatBattleExperienceMultiplier = 0;
            Assert.That(MonsterGrowth.RewardExperience(50, false, false, 50), Is.EqualTo(first));
            Assert.That(MonsterGrowth.RewardExperience(50, false, false, 50, repeat: true), Is.Zero);
            _rules.RepeatBattleExperienceMultiplier = .5;
            Assert.That(MonsterGrowth.RewardExperience(50, false, false, 50, repeat: true), Is.InRange(first / 2 - 1, first / 2 + 1));
            _rules.BattleExperienceDifficultyStep = .5;
            Assert.That(MonsterGrowth.RewardExperience(50, false, false, 50, 5), Is.GreaterThan(first));
            _rules.BattleExperiencePaceDecay = double.NaN;
            Assert.That(_rules.IsValid, Is.False);
            _rules.BattleExperiencePaceDecay = .1;
            Assert.That(_rules.IsValid, Is.False, "Pace cannot become negative at a supported level.");
        }

        [Test]
        public void LevelOverridesUseTheirAuthoredPolicies()
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                monster.EncounterLevelOverride = 15;
                monster.AcquiredLevelOverride = 8;
                Assert.That(monster.ResolveEncounterLevel(80), Is.EqualTo(15));
                Assert.That(monster.ResolveAcquiredLevel(80), Is.EqualTo(8));
                monster.EncounterLevelRule = EncounterLevelPolicy.Authored;
                monster.AcquiredLevelRule = AcquisitionLevelPolicy.Encounter;
                Assert.That(monster.ResolveEncounterLevel(80), Is.EqualTo(80));
                Assert.That(monster.ResolveAcquiredLevel(80), Is.EqualTo(80));
                monster.EncounterLevelRule = EncounterLevelPolicy.Fixed;
                monster.AcquiredLevelRule = AcquisitionLevelPolicy.Fixed;
                Assert.That(monster.ResolveEncounterLevel(80), Is.EqualTo(15));
                Assert.That(monster.ResolveAcquiredLevel(80), Is.EqualTo(8));
                Assert.That(monster.HasValidLevelPolicy, Is.True);
                monster.EncounterLevelOverride = 0;
                Assert.That(monster.HasValidLevelPolicy, Is.False);
                Assert.Throws<InvalidOperationException>(() => monster.ResolveEncounterLevel(80));
                monster.AcquiredLevelOverride = 0;
                monster.EncounterLevelRule = EncounterLevelPolicy.Legacy;
                monster.AcquiredLevelRule = AcquisitionLevelPolicy.Legacy;
                Assert.That(monster.ResolveEncounterLevel(80), Is.EqualTo(80));
                Assert.That(monster.ResolveAcquiredLevel(80), Is.EqualTo(80));
            }
            finally { Object.DestroyImmediate(monster); }
        }

        [Test]
        public void InvalidReserveLevelPoliciesReturnTeamValidationErrors()
        {
            var lead = Monster("valid-team-lead", 60, 12);
            var reserve = Monster("invalid-team-reserve", 60, 12);
            try
            {
                var node = new MapNodeDefinition { TrainerTeam = new[]
                {
                    new TrainerTeamMember { Monster = lead, Level = 10 },
                    new TrainerTeamMember { Monster = reserve, Level = 10 }
                } };
                foreach (var policy in new[] { EncounterLevelPolicy.Fixed, (EncounterLevelPolicy)99 })
                {
                    reserve.EncounterLevelRule = policy;
                    reserve.EncounterLevelOverride = 0;
                    Assert.That(node.TryGetTrainerTeam(out var team, out string error), Is.False, policy.ToString());
                    Assert.That(team, Is.Empty);
                    Assert.That(error, Is.Not.Empty);
                }
            }
            finally { Object.DestroyImmediate(lead); Object.DestroyImmediate(reserve); }
        }

        [Test]
        public void ConfiguredMilestoneWorksWithoutAStoryBeatAndCannotExceedItsBudget()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                map.Id = "configuration-fixture";
                var node = new MapNodeDefinition { Id = "challenge", Trigger = NodeTrigger.Boss };
                _rules.UseLegacyCampaignExperience = false;
                _rules.FirstClearExperienceMilestones = new[] {
                    new CampaignExperienceMilestone { MapId = map.Id, NodeId = node.Id, StartLevel = 10, TargetLevel = 20 }
                };
                int budget = MonsterGrowth.ExperienceForLevel(20) - MonsterGrowth.ExperienceForLevel(10);
                Assert.That(CampaignBattleExperience.ForFirstVictory(map, node, 0, 10), Is.EqualTo(budget));
                Assert.That(CampaignBattleExperience.ForFirstVictory(map, node, MonsterGrowth.ExperienceForLevel(20), 10), Is.EqualTo(10));
                node.Id = "unconfigured";
                Assert.That(CampaignBattleExperience.ForFirstVictory(map, node, 0, 10), Is.EqualTo(10));
                _rules.FirstClearExperienceMilestones = new[] { _rules.FirstClearExperienceMilestones[0], _rules.FirstClearExperienceMilestones[0] };
                Assert.That(_rules.IsValid, Is.False, "Duplicate encounter budgets are ambiguous.");
            }
            finally { Object.DestroyImmediate(map); }
        }

        [Test]
        public void ConfiguredTeamFactorSharesOnePoolAfterARealTrainerVictory()
        {
            var hero = Monster("xp-fixture-hero", 10000, 1000);
            var enemy = Monster("xp-fixture-enemy", 1, 1);
            try
            {
                var heroStats = new MonsterStats(10000, 1000, 0, 0);
                var enemyStats = new MonsterStats(1, 1, 0, 0);
                var battle = new BattleState(hero, enemy, true, 7, 20, 20, playerStats: heroStats, enemyStats: enemyStats);
                battle.ConfigurePlayerParty(new[] { new BattlePartyMember(hero, 20, 10000, heroStats, battle.Skills) });
                battle.ConfigureTrainerTeam(new[] {
                    new BattleEnemyMember(enemy, 20, enemyStats, battle.EnemySkillSeed),
                    new BattleEnemyMember(enemy, 20, enemyStats, 9)
                });
                while (!battle.IsOver && battle.TurnNumber < 10) battle.Attack(false);
                Assert.That(battle.Victory, Is.True);
                var calculate = typeof(BattleExperienceDistribution).GetMethod("EncounterReward", BindingFlags.NonPublic | BindingFlags.Static);
                int one = MonsterGrowth.RewardExperience(20, true, false, 20);
                int pool = (int)calculate.Invoke(null, new object[] { battle, NodeTrigger.Trainer, false });
                Assert.That(pool, Is.EqualTo(one + (int)Math.Round(one * .65, MidpointRounding.AwayFromZero)));
                _rules.AdditionalEnemyExperienceMultiplier = 0;
                Assert.That((int)calculate.Invoke(null, new object[] { battle, NodeTrigger.Trainer, false }), Is.EqualTo(one));
                _rules.AdditionalEnemyExperienceMultiplier = 1;
                Assert.That((int)calculate.Invoke(null, new object[] { battle, NodeTrigger.Trainer, false }), Is.EqualTo(one * 2));
                _rules.RepeatBattleExperienceMultiplier = 0;
                Assert.That((int)calculate.Invoke(null, new object[] { battle, NodeTrigger.Trainer, true }), Is.Zero);
            }
            finally { Object.DestroyImmediate(hero); Object.DestroyImmediate(enemy); }
        }

        [Serializable] private sealed class SavedCurveSnapshot { public ExperienceCurveProfile experienceCurve; }

        private static MonsterDefinition Monster(string id, int hp, int attack)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            monster.Id = monster.DisplayName = id;
            monster.MaxHp = hp; monster.Attack = attack; monster.Defence = 0; monster.CritPercent = 0;
            monster.SkillProgression = BattleSkills.ForElement(monster.Element).Select(skill => skill.Id).ToArray();
            return monster;
        }

        private static int OriginalThreshold(int level)
        {
            int steps = Math.Max(1, Math.Min(100, level)) - 1;
            return 34 * steps + 7 * steps * (steps - 1) + steps * (steps - 1) * (2 * steps - 1) / 168;
        }

        private static int OriginalReward(int level, int participant, int kind, int tier)
        {
            int spanLevel = Math.Min(99, level);
            int span = OriginalThreshold(spanLevel + 1) - OriginalThreshold(spanLevel);
            if (level == 100) span += span - (OriginalThreshold(spanLevel) - OriginalThreshold(spanLevel - 1));
            double type = kind == 2 ? 2.5 : kind == 1 ? 1.5 : 1;
            double ratio = Math.Max((double).30f, Math.Min((double)1.5f, (level + 10.0) / (participant + 10.0)));
            return Math.Max(1, (int)Math.Round(span * .5f * (1.1 - .003 * (level - 1)) * type * (1 + .10 * tier) * ratio,
                MidpointRounding.AwayFromZero));
        }
    }
}
