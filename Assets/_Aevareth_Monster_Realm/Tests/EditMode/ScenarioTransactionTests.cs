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
    /// <summary>Exercises real session commands and save documents using synthetic, non-asset content.</summary>
    public sealed class ScenarioTransactionTests
    {
        private const string WorldId = "verdant-reach", HeroId = "fixture-hero", MainId = "fixture-main";
        private const string NextId = "fixture-main-next", SideId = "fixture-side", EndingGroup = "fixture-ending-group";
        private static readonly FieldInfo CurrentRules = typeof(GameBalance).GetField("_current", BindingFlags.NonPublic | BindingFlags.Static);
        private GameBalance _rules, _previousRules;
        private MonsterDefinition _hero;
        private CommerceCatalog _commerce;
        private RealmWorldStory _story;
        private RealmAdventureCatalog _catalog;
        private MapDefinition _map;
        private string _directory, _path;

        [SetUp]
        public void SetUp()
        {
            _previousRules = (GameBalance)CurrentRules.GetValue(null);
            _rules = ScriptableObject.CreateInstance<GameBalance>();
            CurrentRules.SetValue(null, _rules);
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-scenario-transactions-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "world.json");
            _hero = ScriptableObject.CreateInstance<MonsterDefinition>();
            _hero.Id = HeroId;
            _hero.DisplayName = "Fixture companion";
            _hero.Element = MapElement.Grass;
            _hero.EvolutionFront = new Sprite[5];
            _hero.SkillProgression = new[] { BattleSkills.ForElement(MapElement.Grass)[0].Id };
            _commerce = CommerceCatalog.CreateDefaults();
            _map = ScriptableObject.CreateInstance<MapDefinition>();
            _map.Id = WorldId;
            _map.Nodes = new[]
            {
                new MapNodeDefinition { Id = "arrival", NeighborNodeIds = new[] { "side-arrival" } },
                new MapNodeDefinition { Id = "side-arrival", NeighborNodeIds = new[] { "arrival" } }
            };
            _story = ScriptableObject.CreateInstance<RealmWorldStory>();
            _story.WorldId = WorldId;
            _story.Scenarios = CreateQuests();
            _story.ScenarioRewards = CreateRewards();
            _story.ScenarioEndings = new[]
            {
                new ScenarioEndingDefinition
                {
                    Id = "fixture-ending-a", GroupId = EndingGroup, Enabled = true, RewardId = "fixture-ending-reward",
                    Conditions = new ScenarioRequirements { All = new[]
                    {
                        new ScenarioCondition { Kind = ScenarioConditionKind.QuestCompleted, Key = MainId },
                        new ScenarioCondition { Kind = ScenarioConditionKind.ChoiceEquals, Key = MainId + "/choose", Value = "route-a" }
                    } }
                }
            };
            _catalog = ScriptableObject.CreateInstance<RealmAdventureCatalog>();
            _catalog.ScenariosEnabled = true;
            typeof(RealmAdventureCatalog).GetField("_worldStories", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(_catalog, new[] { _story });
            Assert.That(ScenarioValidation.Validate(_catalog, maps: new[] { _map }, monsters: new[] { _hero }, commerce: _commerce), Is.Empty);
        }

        [TearDown]
        public void TearDown()
        {
            CurrentRules.SetValue(null, _previousRules);
            Object.DestroyImmediate(_catalog);
            Object.DestroyImmediate(_story);
            Object.DestroyImmediate(_commerce);
            Object.DestroyImmediate(_map);
            Object.DestroyImmediate(_hero);
            Object.DestroyImmediate(_rules);
            if (!string.IsNullOrEmpty(_directory) && Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GameplayObjectivesTrackRealOutcomesAndPayOnceAcrossReload(bool scenariosEnabled)
        {
            var enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                enemy.Id = "fixture-objective-wild";
                enemy.DisplayName = "Fixture wild";
                enemy.MaxHp = 1;
                enemy.Attack = 1;
                enemy.SkillProgression = _hero.SkillProgression;
                _hero.Attack = 500;
                var field = _map.Nodes[1];
                field.Trigger = NodeTrigger.Wild;
                field.StandaloneWildEncounter = true;
                field.AllowReplay = true;
                field.FixedMonster = enemy;
                field.Level = 1;
                _map.EncounterPool = new[] { enemy };
                _catalog.Worlds = new[] { _map };
                _catalog.ScenariosEnabled = scenariosEnabled;
                _story.Scenarios = Array.Empty<ScenarioQuestDefinition>();
                _story.ScenarioEndings = Array.Empty<ScenarioEndingDefinition>();
                _story.ScenarioRewards = new[] { new ScenarioReward { Id = "fixture-auto-reward", Coins = 7 } };
                _story.GameplayObjectives = new[]
                {
                    new GameplayObjectiveDefinition
                    {
                        Id = "finish-hunt", Title = "Resolve the wild encounter.", Kind = GameplayObjectiveKind.Main,
                        PrerequisiteIds = new[] { "hunt" }, RewardId = "fixture-auto-reward",
                        Requirements = new ScenarioRequirements { All = new[] {
                            new ScenarioCondition { Kind = ScenarioConditionKind.DistinctWildEncountersAtLeast, Amount = 1 } } }
                    },
                    new GameplayObjectiveDefinition
                    {
                        Id = "hunt", Title = "Defeat the wild monster.", Kind = GameplayObjectiveKind.Main,
                        Requirements = new ScenarioRequirements
                        {
                            All = new[] { new ScenarioCondition { Kind = ScenarioConditionKind.DefeatedMonster, Key = enemy.Id } },
                            Any = new[] { new ScenarioCondition { Kind = ScenarioConditionKind.DiscoveredLocation, Key = field.Id },
                                new ScenarioCondition { Kind = ScenarioConditionKind.Flag, Key = "fixture-unused-alternative" } }
                        }
                    },
                    new GameplayObjectiveDefinition
                    {
                        Id = "owned", Title = "Collect the first companion.", Kind = GameplayObjectiveKind.Hidden,
                        PrerequisiteIds = new[] { "hunt" }, Requirements = new ScenarioRequirements
                        {
                            All = new[] { new ScenarioCondition { Kind = ScenarioConditionKind.CapturedMonster, Key = HeroId } }
                        }
                    }
                };
                _catalog.Chapters = Array.Empty<RealmChapter>();
                Write(new SaveFixture { version = WorldSession.CurrentSaveVersion });
                var monsters = new[] { _hero, enemy };
                var world = new WorldSession(_path) { ExplorationContent = false };
                Assert.That(world.TryInitializeAdventure(_catalog, _commerce, HeroId, monsters, new[] { _map }), Is.True, world.LastError);
                Assert.That(world.GetQuestObjective(), Is.EqualTo("Defeat the wild monster."));
                Move(world, field.Id);
                Assert.That(world.Progress.HasGameplayDiscovery(WorldId, field.Id), Is.True);

                Assert.That(world.VisitNode(_map, field.Id, 42), Is.EqualTo(NodeVisitResult.Battle), world.LastError);
                Assert.That(world.ResolveEncounter(true, false), Is.False, "An unplayed encounter cannot issue objective credit.");
                var retreat = world.CreateBattle(HeroId, monsters, 42);
                Assert.That(world.TryBattleRetreat(retreat), Is.True, world.LastError);
                Assert.That(world.Progress.DistinctGameplayWildEncounters(WorldId), Is.Zero);
                Assert.That(world.Progress.HasGameplayObjective(WorldId, "hunt"), Is.False);
                Assert.That(world.VisitNode(_map, field.Id, 42), Is.EqualTo(NodeVisitResult.Battle), world.LastError);
                var victory = world.CreateBattle(HeroId, monsters, 42);
                string saved = _path + ".before-failed-victory";
                File.Move(_path, saved);
                Directory.CreateDirectory(_path);
                try
                {
                    Assert.That(world.TryBattleAttack(victory), Is.False);
                    Assert.That(world.Progress.DistinctGameplayWildEncounters(WorldId), Is.Zero);
                    Assert.That(world.Progress.HasGameplayObjective(WorldId, "finish-hunt"), Is.False);
                    Assert.That(world.Progress.Coins, Is.Zero);
                }
                finally
                {
                    Directory.Delete(_path);
                    File.Move(saved, _path);
                }
                for (int turn = 0; turn < 8 && !victory.IsOver; turn++)
                    Assert.That(world.TryBattleAttack(victory), Is.True, world.LastError);
                Assert.That(victory.Victory, Is.True);
                Assert.That(world.Progress.HasGameplayDefeat(WorldId, enemy.Id), Is.True);
                Assert.That(world.Progress.HasGameplayCapture(WorldId, enemy.Id), Is.False);
                Assert.That(world.Progress.DistinctGameplayWildEncounters(WorldId), Is.EqualTo(1));
                Assert.That(world.Progress.HasGameplayObjective(WorldId, "hunt"), Is.True);
                Assert.That(world.Progress.HasGameplayObjective(WorldId, "finish-hunt"), Is.True);
                Assert.That(world.Progress.HasGameplayObjective(WorldId, "owned"), Is.True);
                Assert.That(world.Progress.Coins, Is.EqualTo(7 + field.RewardCoins));

                var restored = new WorldSession(_path) { ExplorationContent = false };
                Assert.That(restored.TryInitializeAdventure(_catalog, _commerce, HeroId, monsters, new[] { _map }), Is.True, restored.LastError);
                Assert.That(restored.TryEnterWorld(_map), Is.True, restored.LastError);
                Assert.That(restored.Progress.Coins, Is.EqualTo(world.Progress.Coins));
                Assert.That(restored.Progress.DistinctGameplayWildEncounters(WorldId), Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(enemy); }
        }

        [Test]
        public void InitializationSelectsOneMainQuestAndRejectsACompetingMainQuest()
        {
            var world = Start();
            Assert.That(world.Progress.MainScenarioId, Is.EqualTo(MainId));
            Assert.That(world.GetActiveScenarioNode(MainId).Id, Is.EqualTo("choose"));
            Assert.That(world.GetMainScenarioObjective(), Is.EqualTo("Choose a fixture route"));
            var before = world.Progress;
            Assert.That(world.TryStartScenario(NextId, "start-competing"), Is.False);
            Assert.That(world.Progress, Is.SameAs(before));
            Assert.That(world.Progress.GetScenarioStatus(NextId), Is.EqualTo(ScenarioQuestStatus.Inactive));
            Assert.That(world.GetActiveScenarioNode(NextId), Is.Null);
        }

        [Test]
        public void DuplicateReceiptReplaysSuccessButStaleStepsAndReusedConfirmationsCannotPayAgain()
        {
            var world = Start();
            CompleteChoice(world, "choice-once");
            AssertChoiceRewards(world.Progress);
            string committed = File.ReadAllText(_path);
            var before = world.Progress;
            Assert.That(world.TryCompleteScenarioNode(MainId, "choose", "route-a", "choice-once"), Is.True);
            Assert.That(world.Progress, Is.SameAs(before));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(committed));
            Assert.That(world.TryCompleteScenarioNode(MainId, "choose", "route-a", "stale-new-confirmation"), Is.False);
            Assert.That(world.TryCompleteScenarioNode(MainId, "confirm", "continue", "choice-once"), Is.False);
            Assert.That(world.Progress, Is.SameAs(before));
            Assert.That(world.Progress.GetScenarioNode(MainId), Is.EqualTo("confirm"));
            AssertChoiceRewards(world.Progress);
        }

        [Test]
        public void InvalidChoiceCannotPublishTheNodeEffectsThatWereEvaluatedBeforeIt()
        {
            var world = Start();
            var before = world.Progress;
            string saved = File.ReadAllText(_path);
            Assert.That(world.TryCompleteScenarioNode(MainId, "choose", "missing-route", "retry-choice"), Is.False);
            Assert.That(world.Progress, Is.SameAs(before));
            Assert.That(world.Progress.Coins, Is.Zero);
            Assert.That(world.Progress.GetScenarioCounter("fixture-score"), Is.Zero);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
            CompleteChoice(world, "retry-choice");
            AssertChoiceRewards(world.Progress);
        }

        [Test]
        public void PermanentSourceClaimsPreventPayoutEvenWhenAnOldObjectiveIsRestoredWithANewReceipt()
        {
            var seed = new SaveFixture
            {
                version = 17, coins = 24, crystals = 2,
                monsterExperience = new[] { new ExperienceFixture { monsterId = HeroId, experience = 17 } },
                inventory = new[] { new ItemFixture { itemId = ItemIds.VitalDraught, count = 2 } },
                commerceClaims = new[]
                {
                    "scenario-reward:quest:" + MainId + "/node:choose",
                    "scenario-reward:quest:" + MainId + "/choice:choose"
                },
                scenarios = new ScenarioFixture
                {
                    mainQuestId = MainId, playerExperience = 7,
                    quests = new[] { new QuestFixture { id = MainId, nodeId = "choose", status = ScenarioQuestStatus.Active } }
                }
            };
            Write(seed);
            var world = Open();
            CompleteChoice(world, "restored-objective");
            Assert.That(world.Progress.GetScenarioNode(MainId), Is.EqualTo("confirm"));
            Assert.That(world.Progress.Coins, Is.EqualTo(24));
            Assert.That(world.Progress.Crystals, Is.EqualTo(2));
            Assert.That(world.Progress.PlayerExperience, Is.EqualTo(7));
            Assert.That(world.Progress.GetMonsterExperience(HeroId), Is.EqualTo(17));
            Assert.That(world.Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(2));
        }

        [Test]
        public void MaximumLengthAuthoredIdsKeepTheirComposedRewardClaimsAndReceiptsAcrossReload()
        {
            string questId = new string('q', 128), nodeId = new string('n', 128);
            _story.Scenarios = new[] { new ScenarioQuestDefinition
            {
                Id = questId, WorldId = WorldId, Enabled = true, EntryNodeId = nodeId, CompletionRewardId = "fixture-complete",
                Nodes = new[]
                {
                    new ScenarioNode { Id = nodeId, Kind = ScenarioNodeKind.Choice, LocationId = "arrival", RewardId = "fixture-step",
                        Transitions = new[] { new ScenarioTransition { Id = "continue", ChoiceText = "Fixture choice",
                            ToNodeId = "done", RewardId = "fixture-choice" } } },
                    new ScenarioNode { Id = "done", Kind = ScenarioNodeKind.Complete }
                }
            } };
            _story.ScenarioEndings = Array.Empty<ScenarioEndingDefinition>();
            _catalog.Chapters = Array.Empty<RealmChapter>(); // Invalidate the synthetic catalog after replacing its definitions.
            var world = Start();
            Assert.That(world.TryCompleteScenarioNode(questId, nodeId, "continue", "long-source"), Is.True, world.LastError);
            string nodeClaim = "scenario-reward:quest:" + questId + "/node:" + nodeId;
            Assert.That(nodeClaim.Length, Is.GreaterThan(128));
            Assert.That(Read().commerceClaims, Does.Contain(nodeClaim));
            Assert.That(Read().commerceClaims, Does.Contain("scenario-reward:quest:" + questId + "/choice:" + nodeId));
            var restored = Open();
            Assert.That(restored.Progress.GetScenarioStatus(questId), Is.EqualTo(ScenarioQuestStatus.Completed));
            Assert.That(restored.Progress.GetScenarioChoice(questId + "/" + nodeId), Is.EqualTo("continue"));
            Assert.That(restored.Progress.Coins, Is.EqualTo(47));
            Assert.That(restored.Progress.GetMonsterExperience(HeroId), Is.EqualTo(17));
            Assert.That(restored.TryCompleteScenarioNode(questId, nodeId, "continue", "long-source"), Is.True, restored.LastError);
            Assert.That(restored.Progress.Coins, Is.EqualTo(47));
        }

        [Test]
        public void OptionalQuestCanFinishWithoutReplacingTheMainObjectiveOrBlockingItsSuccessor()
        {
            var world = Start();
            Assert.That(world.TryStartScenario(SideId, "start-side"), Is.True, world.LastError);
            Assert.That(world.TryTrackScenario(SideId, "track-side"), Is.True, world.LastError);
            Assert.That(world.GetTrackedScenarioObjective(), Is.EqualTo("Complete the fixture task"));
            Assert.That(world.GetScenarioQuestAtLocation(WorldId, "arrival").Id, Is.EqualTo(MainId));
            Assert.That(world.GetScenarioQuestAtLocation(WorldId, "side-arrival").Id, Is.EqualTo(SideId));
            Assert.That(world.TryCompleteScenarioNode(SideId, "work", "continue", "finish-side"), Is.False,
                "The optional objective must be reached before it can finish.");
            Move(world, "side-arrival");
            Assert.That(world.TryCompleteScenarioNode(SideId, "work", "continue", "finish-side"), Is.True, world.LastError);
            Assert.That(world.Progress.GetScenarioStatus(SideId), Is.EqualTo(ScenarioQuestStatus.Completed));
            Assert.That(world.Progress.TrackedScenarioId, Is.Empty);
            Assert.That(world.Progress.MainScenarioId, Is.EqualTo(MainId));
            Assert.That(world.Progress.GetScenarioNode(MainId), Is.EqualTo("choose"));
            Assert.That(world.Progress.Coins, Is.EqualTo(5));
            Move(world, "arrival");
            CompleteChoice(world, "choose-after-side");
            Assert.That(world.TryCompleteScenarioNode(MainId, "confirm", "continue", "finish-main"), Is.True, world.LastError);
            Assert.That(world.Progress.GetScenarioStatus(MainId), Is.EqualTo(ScenarioQuestStatus.Completed));
            Assert.That(world.Progress.MainScenarioId, Is.EqualTo(NextId));
            Assert.That(world.GetActiveScenarioNode(NextId).Id, Is.EqualTo("wait"));
            Assert.That(world.Progress.Coins, Is.EqualTo(52));
        }

        [Test]
        public void FailedSavePublishesNeitherProgressNorReceiptAndTheSameCommandCanBeRetried()
        {
            var world = Start();
            var before = world.Progress;
            string saved = File.ReadAllText(_path);
            File.Delete(_path);
            Directory.CreateDirectory(_path); // A destination directory deterministically prevents replacing the save file.
            try
            {
                Assert.That(world.TryCompleteScenarioNode(MainId, "choose", "route-a", "retry-after-io"), Is.False);
                Assert.That(world.LastError, Is.Not.Empty);
                Assert.That(world.Progress, Is.SameAs(before));
                Assert.That(world.Progress.GetScenarioNode(MainId), Is.EqualTo("choose"));
                Assert.That(world.Progress.Coins, Is.Zero);
                Assert.That(world.Progress.PlayerExperience, Is.Zero);
                Assert.That(world.Progress.GetMonsterExperience(HeroId), Is.Zero);
                Assert.That(world.Progress.GetScenarioCounter("fixture-score"), Is.Zero);
                Assert.That(world.Progress.HasStoryFlag("fixture-step-paid"), Is.False);
                Assert.That(world.Progress.GetScenarioChoice(MainId + "/choose"), Is.Empty);
            }
            finally
            {
                Directory.Delete(_path);
                File.WriteAllText(_path, saved);
            }
            CompleteChoice(world, "retry-after-io");
            AssertChoiceRewards(world.Progress);
            AssertChoiceRewards(Open().Progress);
        }

        [Test]
        public void Version17RoundTripPreservesChoicesCursorsCountersRewardsAndTheSelectedEnding()
        {
            var world = Start();
            CompleteChoice(world, "choose-route");
            Assert.That(world.IsWorldCompleted(_map), Is.False, "A world unlock does not imply world completion.");
            Assert.That(world.TryCompleteScenarioNode(MainId, "confirm", "continue", "finish-main"), Is.True, world.LastError);
            Assert.That(world.TryStartScenario(SideId, "start-side"), Is.True, world.LastError);
            Assert.That(world.TryTrackScenario(SideId, "track-side"), Is.True, world.LastError);
            Assert.That(world.TrySelectScenarioEnding(EndingGroup, "select-ending"), Is.True, world.LastError);
            var saved = Read();
            Assert.That(saved.version, Is.EqualTo(WorldSession.CurrentSaveVersion));
            Assert.That(saved.experienceCurve.SameCurve(ExperienceCurveProfile.Default), Is.True);
            var restored = Open();
            Assert.That(restored.Progress.MainScenarioId, Is.EqualTo(NextId));
            Assert.That(restored.Progress.GetScenarioNode(NextId), Is.EqualTo("wait"));
            Assert.That(restored.Progress.GetScenarioStatus(MainId), Is.EqualTo(ScenarioQuestStatus.Completed));
            Assert.That(restored.Progress.TrackedScenarioId, Is.EqualTo(SideId));
            Assert.That(restored.Progress.GetScenarioStatus(SideId), Is.EqualTo(ScenarioQuestStatus.Active));
            Assert.That(restored.Progress.GetScenarioChoice(MainId + "/choose"), Is.EqualTo("route-a"));
            Assert.That(restored.Progress.GetScenarioCounter("fixture-score"), Is.EqualTo(3));
            Assert.That(restored.Progress.GetScenarioEnding(EndingGroup), Is.EqualTo("fixture-ending-a"));
            Assert.That(restored.Progress.Coins, Is.EqualTo(78));
            Assert.That(restored.Progress.Crystals, Is.EqualTo(2));
            Assert.That(restored.Progress.PlayerExperience, Is.EqualTo(7));
            Assert.That(restored.Progress.GetMonsterExperience(HeroId), Is.EqualTo(17));
            Assert.That(restored.Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(2));
            Assert.That(restored.Progress.HasStoryFlag("fixture-step-paid"), Is.True);
            Assert.That(restored.Progress.HasStoryFlag("fixture-route-a"), Is.True);
            Assert.That(restored.Progress.IsScenarioWorldUnlocked(PostgameRules.WorldIds[1]), Is.True);
            Assert.That(restored.Progress.IsScenarioWorldCompleted(WorldId), Is.True);
            Assert.That(restored.IsWorldCompleted(_map), Is.True);
            Assert.That(restored.Progress.IsScenarioWorldCompleted(PostgameRules.WorldIds[1]), Is.False);
            Assert.That(restored.Progress.HasScenarioAchievement("fixture-badge"), Is.True);
            Assert.That(restored.Progress.HasScenarioCaptureOpportunity("fixture-capture"), Is.True);
            Assert.That(restored.TryCompleteScenarioNode(MainId, "choose", "route-a", "choose-route"), Is.True);
            Assert.That(restored.TrySelectScenarioEnding(EndingGroup, "ending-new-confirmation"), Is.True, restored.LastError);
            Assert.That(restored.Progress.Coins, Is.EqualTo(78), "A new confirmation cannot repay the selected ending.");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Version16UpgradePreservesExperienceAndClaimsAndRetiresPreviouslyPaidSources(bool alreadyReset)
        {
            var flags = new[] { AdventureFlags.Done("fixture-legacy-activity") };
            if (alreadyReset) flags = flags.Concat(new[] { WorldSession.ExplorationResetFlag }).ToArray();
            Write(new SaveFixture
            {
                version = 16, coins = 123, crystals = 4, storyFlags = flags,
                completedNodes = new[] { WorldId + "/guardian" },
                commerceClaims = new[] { "fixture-existing-claim" },
                monsterExperience = new[] { new ExperienceFixture { monsterId = HeroId, experience = 3115 } }
            });
            string original = File.ReadAllText(_path);
            var world = new WorldSession(_path);
            Assert.That(world.LastError, Is.Empty);
            Assert.That(world.LoadedSaveVersion, Is.EqualTo(16));
            Assert.That(world.Progress.GetMonsterExperience(HeroId), Is.EqualTo(3115));
            Assert.That(world.Progress.GetMonsterLevel(HeroId), Is.EqualTo(20));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original), "Opening a legacy save must not replace it.");
            Assert.That(world.Save(), Is.True, world.LastError);
            var saved = Read();
            Assert.That(saved.version, Is.EqualTo(WorldSession.CurrentSaveVersion));
            Assert.That(saved.experienceCurve.SameCurve(ExperienceCurveProfile.Default), Is.True);
            Assert.That(saved.commerceClaims, Does.Contain("fixture-existing-claim"));
            Assert.That(saved.commerceClaims, Does.Contain("node-reward:" + WorldId + "/guardian"));
            Assert.That(saved.commerceClaims, Does.Contain("activity-reward:fixture-legacy-activity"));
            Assert.That(saved.commerceClaims.Contains("legacy-rewards-before-reset-retired"), Is.EqualTo(alreadyReset));
            var restored = new WorldSession(_path);
            Assert.That(restored.LastError, Is.Empty);
            Assert.That(restored.Progress.GetMonsterExperience(HeroId), Is.EqualTo(3115));
            Assert.That(restored.Progress.Coins, Is.EqualTo(123));
            Assert.That(restored.Progress.Crystals, Is.EqualTo(4));
            Assert.That(restored.Progress.CompletedNodes, Is.EquivalentTo(new[] { WorldId + "/guardian" }));
            Assert.That(restored.Progress.StoryFlags, Is.SupersetOf(flags));
        }

        [Test]
        public void Version17CurveMigrationPreservesLevelsAndPendingProgressionWithoutMigratingTwice()
        {
            var source = ExperienceCurveProfile.Default;
            int before = source.ExperienceForLevel(9), after = source.ExperienceForLevel(10) + source.ExperienceSpanForLevel(10) / 3;
            Write(new SaveFixture
            {
                version = 17, experienceCurve = source,
                monsterExperience = new[] { new ExperienceFixture { monsterId = HeroId, experience = after } },
                pendingProgression = new[] { new PendingFixture
                {
                    monsterId = HeroId, beforeExperience = before, afterExperience = after,
                    evolutionStages = new[] { 2 }, skillUnlocks = Array.Empty<SkillFixture>()
                } }
            });
            _rules.ExperienceCurve = new ExperienceCurveProfile { Version = 2, BaseSpan = 17, LinearTerm = 11, CubicNumerator = 4, CubicDenominator = 123 };
            int expectedBefore = MonsterGrowth.MigrateExperience(before, source, _rules.ExperienceCurve);
            int expectedAfter = MonsterGrowth.MigrateExperience(after, source, _rules.ExperienceCurve);
            var world = new WorldSession(_path);
            Assert.That(world.LastError, Is.Empty);
            Assert.That(world.Progress.GetMonsterExperience(HeroId), Is.EqualTo(expectedAfter));
            Assert.That(world.Progress.GetMonsterLevel(HeroId), Is.EqualTo(10));
            Assert.That(world.HasPendingEvolution(HeroId, 2), Is.True);
            var receipt = world.GetPendingProgression(new[] { _hero }).Single();
            Assert.That(receipt.BeforeExperience, Is.EqualTo(expectedBefore));
            Assert.That(receipt.AfterExperience, Is.EqualTo(expectedAfter));
            Assert.That(receipt.BeforeLevel, Is.EqualTo(9));
            Assert.That(receipt.FinalLevel, Is.EqualTo(10));
            Assert.That(world.Save(), Is.True, world.LastError);
            Assert.That(Read().experienceCurve.SameCurve(_rules.ExperienceCurve), Is.True);
            var restored = new WorldSession(_path);
            Assert.That(restored.LastError, Is.Empty);
            Assert.That(restored.Progress.GetMonsterExperience(HeroId), Is.EqualTo(expectedAfter));
            Assert.That(restored.HasPendingEvolution(HeroId, 2), Is.True);
            Assert.That(restored.GetPendingProgression(new[] { _hero }).Single().BeforeExperience, Is.EqualTo(expectedBefore));
        }

        [Test]
        public void ExplicitlyInvalidVersion17CurveFailsClosedAndPreservesTheOriginalDocument()
        {
            const string original = "{\"version\":17,\"coins\":5,\"experienceCurve\":{\"Version\":1,\"BaseSpan\":34,\"LinearTerm\":7,\"CubicNumerator\":1,\"CubicDenominator\":0}}";
            File.WriteAllText(_path, original);
            var world = new WorldSession(_path);
            Assert.That(world.LastError, Is.Not.Empty);
            Assert.That(world.Save(), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
        }

        [Test]
        public void OneLocationCanOpenDialogueBeforeAndAfterItsAuthoritativeEncounter()
        {
            var enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                enemy.Id = "fixture-location-enemy";
                enemy.MaxHp = 1;
                enemy.Attack = 1;
                enemy.SkillProgression = new[] { BattleSkills.ForElement(MapElement.Grass)[0].Id };
                enemy.Defence = 0;
                _hero.Attack = 500;
                var location = _map.Nodes[0];
                location.Trigger = NodeTrigger.Wild;
                location.Level = 1;
                location.ScenarioEncounterId = "fixture-location-encounter";
                _story.Scenarios = new[] { new ScenarioQuestDefinition
                {
                    Id = MainId, WorldId = WorldId, Enabled = true, EntryNodeId = "intro",
                    Nodes = new[]
                    {
                        new ScenarioNode { Id = "intro", Kind = ScenarioNodeKind.Talk, LocationId = location.Id,
                            Transitions = new[] { new ScenarioTransition { Id = "begin", ToNodeId = "battle" } } },
                        new ScenarioNode { Id = "battle", Kind = ScenarioNodeKind.Encounter, LocationId = location.Id,
                            EncounterId = location.ScenarioEncounterId, Transitions = new[] { new ScenarioTransition { Id = "won", ToNodeId = "outro" } } },
                        new ScenarioNode { Id = "outro", Kind = ScenarioNodeKind.Talk, LocationId = location.Id,
                            Transitions = new[] { new ScenarioTransition { Id = "finish", ToNodeId = "done" } } },
                        new ScenarioNode { Id = "done", Kind = ScenarioNodeKind.Complete }
                    }
                } };
                _story.ScenarioEndings = Array.Empty<ScenarioEndingDefinition>();
                _story.ScenarioEncounters = new[] { new ScenarioEncounterDefinition
                {
                    Id = location.ScenarioEncounterId, WorldId = WorldId, LocationId = location.Id,
                    QuestId = MainId, StageId = "battle", Monster = enemy, RespawnPolicy = ScenarioEncounterRespawnPolicy.Once
                } };
                _catalog.Chapters = Array.Empty<RealmChapter>();
                Write(new SaveFixture());
                var world = new WorldSession(_path) { ExplorationContent = false };
                var monsters = new[] { _hero, enemy };
                Assert.That(world.TryInitializeAdventure(_catalog, _commerce, HeroId, monsters, new[] { _map }), Is.True, world.LastError);
                var beforeQuery = world.Progress;
                string saved = File.ReadAllText(_path);
                Assert.That(world.HasNodeEvent(_map, location), Is.True);
                Assert.That(world.Progress, Is.SameAs(beforeQuery));
                Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
                Assert.That(world.VisitNode(_map, location.Id, 42), Is.EqualTo(NodeVisitResult.Dialogue));
                Assert.That(world.TryCompleteScenarioNode(MainId, "intro", "begin", "shared-location-intro"), Is.True, world.LastError);
                Assert.That(world.HasNodeEvent(_map, location), Is.True);
                Assert.That(world.VisitNode(_map, location.Id, 42), Is.EqualTo(NodeVisitResult.Battle));
                var battle = world.CreateBattle(HeroId, monsters, 42);
                for (int turn = 0; turn < 8 && !battle.IsOver; turn++)
                    Assert.That(world.TryBattleAttack(battle), Is.True, world.LastError);
                Assert.That(battle.Victory, Is.True);
                Assert.That(world.Progress.GetScenarioNode(MainId), Is.EqualTo("outro"));
                Assert.That(world.Encounter, Is.Null);
                Assert.That(world.HasNodeEvent(_map, location), Is.True, "A resolved encounter backlink must not hide the next dialogue at that location.");
                Assert.That(world.VisitNode(_map, location.Id, 42), Is.EqualTo(NodeVisitResult.Dialogue));
                Assert.That(world.TryCompleteScenarioNode(MainId, "outro", "finish", "shared-location-outro"), Is.True, world.LastError);
                Assert.That(world.Progress.GetScenarioStatus(MainId), Is.EqualTo(ScenarioQuestStatus.Completed));
                Assert.That(world.HasNodeEvent(_map, location), Is.False);
            }
            finally { Object.DestroyImmediate(enemy); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ScenarioNavigationNeverRunsLegacyCompletionEffectsWhenBothModesAreEnabled(bool completePortalDirectly)
        {
            var destination = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                destination.Id = PostgameRules.WorldIds[1];
                destination.Nodes = new[] { new MapNodeDefinition { Id = "destination-arrival" } };
                var road = _map.Nodes[0];
                road.GrantedStoryFlag = "fixture-retired-road";
                road.RewardCoins = 777;
                var portal = _map.Nodes[1];
                portal.Trigger = NodeTrigger.Portal;
                portal.TargetWorldId = destination.Id;
                portal.TargetNodeId = destination.Nodes[0].Id;
                portal.GrantedStoryFlag = "fixture-retired-portal";
                portal.RewardCoins = 888;
                Write(new SaveFixture());
                var world = new WorldSession(_path) { ExplorationContent = true };
                Assert.That(world.TryInitializeAdventure(_catalog, _commerce, HeroId, new[] { _hero }, new[] { _map, destination }), Is.True, world.LastError);
                CompleteChoice(world, "navigation-unlock");
                int coins = world.Progress.Coins, crystals = world.Progress.Crystals;
                Assert.That(world.CompleteNode(_map, road), Is.True, world.LastError);
                Assert.That(world.Progress.HasCompleted(WorldId, road.Id), Is.True);
                Assert.That(world.Progress.HasStoryFlag(road.GrantedStoryFlag), Is.False);
                Assert.That(world.Progress.Coins, Is.EqualTo(coins));
                Move(world, portal.Id);
                if (completePortalDirectly)
                    Assert.That(world.CompleteNode(_map, portal), Is.True, world.LastError);
                else
                    Assert.That(world.TryUsePortal(_map, portal, destination), Is.True, world.LastError);
                Assert.That(world.Progress.HasCompleted(WorldId, portal.Id), Is.True);
                Assert.That(world.Progress.HasStoryFlag(portal.GrantedStoryFlag), Is.False);
                Assert.That(world.Progress.Coins, Is.EqualTo(coins));
                Assert.That(world.Progress.Crystals, Is.EqualTo(crystals));
                Assert.That(world.Progress.GetScenarioNode(MainId), Is.EqualTo("confirm"));
                Assert.That(world.Progress.CurrentMapId, Is.EqualTo(completePortalDirectly ? WorldId : destination.Id));
            }
            finally { Object.DestroyImmediate(destination); }
        }

        [Test]
        public void FailedTrainingAttemptDoesNotConsumeFirstVictoryCoinsOrExperienceMilestone()
        {
            var enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                enemy.Id = "fixture-training-enemy";
                enemy.MaxHp = 1;
                enemy.Attack = 1;
                enemy.SkillProgression = new[] { BattleSkills.ForElement(MapElement.Grass)[0].Id };
                enemy.Defence = 0;
                _hero.Attack = 500;
                _rules.RepeatBattleExperienceMultiplier = .25;
                var location = _map.Nodes[0];
                location.Trigger = NodeTrigger.Wild;
                location.Level = 1;
                location.RewardCoins = 101;
                location.ScenarioEncounterId = "fixture-training";
                _rules.FirstClearExperienceMilestones = new[] { new CampaignExperienceMilestone
                { MapId = WorldId, NodeId = location.Id, StartLevel = 1, TargetLevel = 3 } };
                _story.Scenarios = new[] { new ScenarioQuestDefinition
                {
                    Id = MainId, WorldId = WorldId, Enabled = true, EntryNodeId = "done",
                    Nodes = new[] { new ScenarioNode { Id = "done", Kind = ScenarioNodeKind.Complete, GrantedFlags = new[] { "fixture-training-ready" } } }
                } };
                _story.ScenarioEndings = Array.Empty<ScenarioEndingDefinition>();
                _story.ScenarioEncounters = new[] { new ScenarioEncounterDefinition
                {
                    Id = location.ScenarioEncounterId, WorldId = WorldId, LocationId = location.Id, Monster = enemy,
                    RespawnPolicy = ScenarioEncounterRespawnPolicy.RepeatableTraining,
                    Requirements = new ScenarioRequirements { All = new[] { new ScenarioCondition { Kind = ScenarioConditionKind.Flag, Key = "fixture-training-ready" } } }
                } };
                _catalog.Chapters = Array.Empty<RealmChapter>();
                Write(new SaveFixture());
                var world = new WorldSession(_path) { ExplorationContent = false };
                var monsters = new[] { _hero, enemy };
                Assert.That(world.TryInitializeAdventure(_catalog, _commerce, HeroId, monsters, new[] { _map }), Is.True, world.LastError);
                Assert.That(world.VisitNode(_map, location.Id, 42), Is.EqualTo(NodeVisitResult.Battle));
                var failedAttempt = world.CreateBattle(HeroId, monsters, 42);
                Assert.That(world.TryBattleRetreat(failedAttempt), Is.True, world.LastError);
                Assert.That(failedAttempt.Victory, Is.False);
                Assert.That(world.Progress.GetScenarioCounter("encounter:" + location.ScenarioEncounterId), Is.EqualTo(1));
                Assert.That(world.Progress.GetScenarioCounter("encounter-resolved:" + location.ScenarioEncounterId), Is.Zero);
                Assert.That(world.Progress.Coins, Is.Zero);
                Assert.That(world.Progress.GetMonsterExperience(HeroId), Is.Zero);
                int ordinaryReward = MonsterGrowth.RewardExperience(1, false, false, 1, 0);
                int expectedReward = CampaignBattleExperience.ForFirstVictory(_map, location, 0, ordinaryReward, false);
                Assert.That(expectedReward, Is.GreaterThan(ordinaryReward));
                Assert.That(world.VisitNode(_map, location.Id, 43), Is.EqualTo(NodeVisitResult.Battle));
                var victory = world.CreateBattle(HeroId, monsters, 43);
                for (int turn = 0; turn < 8 && !victory.IsOver; turn++)
                    Assert.That(world.TryBattleAttack(victory), Is.True, world.LastError);
                Assert.That(victory.Victory, Is.True);
                Assert.That(world.Progress.Coins, Is.EqualTo(location.RewardCoins));
                Assert.That(world.Progress.GetMonsterExperience(HeroId), Is.EqualTo(expectedReward));
                Assert.That(world.Progress.GetScenarioCounter("encounter-resolved:" + location.ScenarioEncounterId), Is.EqualTo(2));
            }
            finally { Object.DestroyImmediate(enemy); }
        }

        private WorldSession Start() { Write(new SaveFixture()); return Open(); }
        private WorldSession Open()
        {
            var world = new WorldSession(_path) { ExplorationContent = false };
            Assert.That(world.LastError, Is.Empty);
            Assert.That(world.TryInitializeAdventure(_catalog, _commerce, HeroId, new[] { _hero }), Is.True, world.LastError);
            return world;
        }
        private void Write(SaveFixture value) => File.WriteAllText(_path, JsonUtility.ToJson(value));
        private SaveFixture Read() => JsonUtility.FromJson<SaveFixture>(File.ReadAllText(_path));
        private void Move(WorldSession world, string location)
        {
            Assert.That(world.TryBeginTravel(_map, location), Is.True, world.LastError);
            Assert.That(world.ArriveAtNode(), Is.True, world.LastError);
            Assert.That(world.Progress.GetCurrentNodeId(WorldId), Is.EqualTo(location));
        }
        private static void CompleteChoice(WorldSession world, string transaction)
        { Assert.That(world.TryCompleteScenarioNode(MainId, "choose", "route-a", transaction), Is.True, world.LastError); }
        private static void AssertChoiceRewards(WorldProgress progress)
        {
            Assert.That(progress.Coins, Is.EqualTo(24));
            Assert.That(progress.Crystals, Is.EqualTo(2));
            Assert.That(progress.PlayerExperience, Is.EqualTo(7));
            Assert.That(progress.GetMonsterExperience(HeroId), Is.EqualTo(17));
            Assert.That(progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(2));
            Assert.That(progress.GetScenarioCounter("fixture-score"), Is.EqualTo(3));
            Assert.That(progress.GetScenarioChoice(MainId + "/choose"), Is.EqualTo("route-a"));
        }

        private static ScenarioQuestDefinition[] CreateQuests() => new[]
        {
            new ScenarioQuestDefinition
            {
                Id = MainId, WorldId = WorldId, Enabled = true, EntryNodeId = "choose", CompletionRewardId = "fixture-complete",
                Nodes = new[]
                {
                    new ScenarioNode
                    {
                        Id = "choose", Kind = ScenarioNodeKind.Choice, LocationId = "arrival", Objective = "Choose a fixture route",
                        RewardId = "fixture-step", CounterEffects = new[] { new ScenarioCounterEffect { Id = "fixture-score", Amount = 1 } },
                        Transitions = new[]
                        {
                            new ScenarioTransition { Id = "route-a", ChoiceText = "Fixture A", ToNodeId = "confirm", RewardId = "fixture-choice",
                                GrantedFlags = new[] { "fixture-route-a" }, CounterEffects = new[] { new ScenarioCounterEffect { Id = "fixture-score", Amount = 2 } } },
                            new ScenarioTransition { Id = "route-b", ChoiceText = "Fixture B", ToNodeId = "confirm", RewardId = "fixture-choice" }
                        }
                    },
                    SimpleNode("confirm", "Confirm the fixture route"),
                    new ScenarioNode { Id = "done", Kind = ScenarioNodeKind.Complete }
                }
            },
            new ScenarioQuestDefinition { Id = NextId, WorldId = WorldId, Enabled = true, Order = 1, EntryNodeId = "wait",
                Nodes = new[] { SimpleNode("wait", "Continue the next fixture"), new ScenarioNode { Id = "done", Kind = ScenarioNodeKind.Complete } } },
            new ScenarioQuestDefinition { Id = SideId, WorldId = WorldId, Enabled = true, Kind = ScenarioQuestKind.Side, EntryNodeId = "work",
                CompletionRewardId = "fixture-side-reward", Nodes = new[] { SimpleNode("work", "Complete the fixture task", "side-arrival"),
                    new ScenarioNode { Id = "done", Kind = ScenarioNodeKind.Complete } } }
        };

        private static ScenarioNode SimpleNode(string id, string objective, string location = "arrival") => new ScenarioNode
        {
            Id = id, Kind = ScenarioNodeKind.Interact, LocationId = location, Objective = objective,
            Transitions = new[] { new ScenarioTransition { Id = "continue", ToNodeId = "done" } }
        };
        private static ScenarioReward[] CreateRewards() => new[]
        {
            new ScenarioReward { Id = "fixture-step", Coins = 11, PlayerExperience = 7, MonsterExperience = 17,
                ExperienceMode = RewardMonsterExperienceMode.Active, Flags = new[] { "fixture-step-paid" },
                Achievements = new[] { "fixture-badge" }, WorldUnlocks = new[] { PostgameRules.WorldIds[1] },
                CaptureOpportunities = new[] { "fixture-capture" } },
            new ScenarioReward { Id = "fixture-choice", Coins = 13, Crystals = 2,
                Items = new[] { new ItemGrant { ItemId = ItemIds.VitalDraught, Count = 2 } } },
            new ScenarioReward { Id = "fixture-complete", Coins = 23, WorldCompletions = new[] { WorldId } },
            new ScenarioReward { Id = "fixture-side-reward", Coins = 5 },
            new ScenarioReward { Id = "fixture-ending-reward", Coins = 31 }
        };

        // These types describe only synthetic test input and the save fields under assertion.
        // They never rewrite a real player document or become production content assets.
        [Serializable] private sealed class SaveFixture
        {
            public int version = 16, coins, crystals;
            public string currentMapId = WorldId, activeMonsterId = HeroId;
            public PositionFixture[] currentNodes = { new PositionFixture { mapId = WorldId, nodeId = "arrival" } };
            public string[] completedNodes = Array.Empty<string>(), storyFlags = Array.Empty<string>(), commerceClaims = Array.Empty<string>();
            public ExperienceFixture[] monsterExperience = Array.Empty<ExperienceFixture>();
            public ItemFixture[] inventory = Array.Empty<ItemFixture>();
            public PendingFixture[] pendingProgression = Array.Empty<PendingFixture>();
            public ExperienceCurveProfile experienceCurve = ExperienceCurveProfile.Default;
            public ScenarioFixture scenarios;
        }
        [Serializable] private sealed class PositionFixture { public string mapId, nodeId; public int facing; }
        [Serializable] private sealed class ExperienceFixture { public string monsterId; public int experience; }
        [Serializable] private sealed class ItemFixture { public string itemId; public int count; }
        [Serializable] private sealed class PendingFixture
        {
            public string monsterId;
            public int beforeExperience, afterExperience;
            public int[] evolutionStages;
            public SkillFixture[] skillUnlocks;
        }
        [Serializable] private sealed class SkillFixture { public string skillId; public int slot; public bool revealed; }
        [Serializable] private sealed class ScenarioFixture
        {
            public string mainQuestId;
            public int playerExperience;
            public QuestFixture[] quests;
        }
        [Serializable] private sealed class QuestFixture { public string id, nodeId; public ScenarioQuestStatus status; }
    }
}
