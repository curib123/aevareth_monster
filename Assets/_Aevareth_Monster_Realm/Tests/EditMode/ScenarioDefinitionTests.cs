using System;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class ScenarioDefinitionTests
    {
        private RealmAdventureCatalog _catalog;
        private RealmWorldStory _world;
        private const string World = "verdant-reach";

        [SetUp]
        public void SetUp()
        {
            _world = ScriptableObject.CreateInstance<RealmWorldStory>();
            _world.WorldId = World;
            _catalog = ScriptableObject.CreateInstance<RealmAdventureCatalog>();
            typeof(RealmAdventureCatalog).GetField("_worldStories", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(_catalog, new[] { _world });
            Invalidate();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_catalog);
            UnityEngine.Object.DestroyImmediate(_world);
        }

        [Test]
        public void ExistingAndNewCatalogsDoNotOptIntoContentAutomatically()
        {
            Assert.That(_catalog.ScenariosEnabled, Is.False);
            Assert.That(new ScenarioQuestDefinition().Enabled, Is.False);
            Assert.That(_catalog.Scenarios, Is.Empty);
            Assert.That(ScenarioValidation.Validate(_catalog), Is.Empty);
        }

        [Test]
        public void SingleObjectiveAssetKeepsOtherWorldsOnTheSharedCatalog()
        {
            Assert.That(_catalog.IsWorldStoryValid(World), Is.True);
            Assert.That(_catalog.IsWorldStoryValid("tideglass-coast"), Is.True);
            typeof(RealmAdventureCatalog).GetField("_worldStories", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(_catalog, new[] { _world, _world });
            Invalidate();
            Assert.That(_catalog.IsWorldStoryValid(World), Is.False);
            Assert.That(_catalog.IsWorldStoryValid("tideglass-coast"), Is.True);
        }

        [Test]
        public void AutomaticObjectivesValidateWithoutEnablingScenarios()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                map.Id = World;
                map.Nodes = new[] { new MapNodeDefinition { Id = "chest", Trigger = NodeTrigger.Treasure } };
                _catalog.Worlds = new[] { map };
                _world.ScenarioRewards = new[] { new ScenarioReward { Id = "reward", Coins = 10 } };
                _world.GameplayObjectives = new[]
                {
                    new GameplayObjectiveDefinition
                    {
                        Id = "find-chest", Title = "Find the chest", RewardId = "reward",
                        Requirements = new ScenarioRequirements
                        {
                            All = new[] { new ScenarioCondition { Kind = ScenarioConditionKind.OpenedTreasure, Key = "chest" } }
                        }
                    },
                    new GameplayObjectiveDefinition
                    {
                        Id = "extra", Title = "Find a companion", Kind = GameplayObjectiveKind.Optional,
                        PrerequisiteIds = new[] { "find-chest" },
                        Requirements = new ScenarioRequirements
                        {
                            Any = new[]
                            {
                                new ScenarioCondition { Kind = ScenarioConditionKind.CapturedMonster, Key = "leafkit" },
                                new ScenarioCondition { Kind = ScenarioConditionKind.DistinctWildEncountersAtLeast, Amount = 2 }
                            }
                        }
                    }
                };
                Invalidate();
                Assert.That(_catalog.ScenariosEnabled, Is.False);
                Assert.That(ScenarioValidation.ValidateGameplayObjectives(_catalog, World), Is.Empty);
                Assert.That(ScenarioValidation.Validate(_catalog), Is.Empty);
            }
            finally { UnityEngine.Object.DestroyImmediate(map); }
        }

        [Test]
        public void InvalidObjectiveConfigurationCannotBlockAnUnrelatedWorld()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                map.Id = World;
                map.Nodes = new[] { new MapNodeDefinition { Id = "trainer", Trigger = NodeTrigger.Trainer } };
                _catalog.Worlds = new[] { map };
                _world.GameplayProgressionVersion = 9;
                _world.ScenarioRewards = new[]
                {
                    new ScenarioReward
                    {
                        Id = "reward", MonsterExperience = 10, ExperienceMode = RewardMonsterExperienceMode.Contributors,
                        WorldUnlocks = new[] { "tideglass-coast" }
                    }
                };
                _world.GameplayObjectives = new[]
                {
                    new GameplayObjectiveDefinition
                    {
                        Id = "main", Title = "Main", RewardId = "reward",
                        PrerequisiteIds = new[] { "extra", "missing" },
                        Requirements = new ScenarioRequirements
                        {
                            All = new[] { new ScenarioCondition { Kind = ScenarioConditionKind.OpenedTreasure, Key = "trainer" } }
                        }
                    },
                    new GameplayObjectiveDefinition
                    {
                        Id = "extra", Kind = GameplayObjectiveKind.Hidden, PrerequisiteIds = new[] { "main" }
                    },
                    new GameplayObjectiveDefinition { Id = "extra" }
                };
                Invalidate();
                string errors = string.Join("\n", ScenarioValidation.ValidateGameplayObjectives(_catalog, World));
                Assert.That(errors, Does.Contain("unsupported configuration version")
                    .And.Contain("duplicate").And.Contain("needs a title").And.Contain("needs at least one completion requirement")
                    .And.Contain("unknown objective missing").And.Contain("mandatory prerequisite cycle")
                    .And.Contain("cannot depend on an optional or hidden objective").And.Contain("incompatible location")
                    .And.Contain("without a guaranteed battle result").And.Contain("must leave world unlocks"));
                Assert.That(ScenarioValidation.ValidateGameplayObjectives(_catalog, "tideglass-coast"), Is.Empty);
            }
            finally { UnityEngine.Object.DestroyImmediate(map); }
        }

        [Test]
        public void ConditionsShareAllAnyNoneSemanticsAndDoNotTreatOldExperienceAsOwnership()
        {
            var progress = new WorldProgress();
            Assert.That(ScenarioEffects.TryApply(progress, new[] { "ready" }, null,
                new[] { new ScenarioCounterEffect { Id = "trust", Amount = 2 } }, out _), Is.True);
            var conditions = new ScenarioRequirements
            {
                All = new[] { Flag("ready"), new ScenarioCondition { Kind = ScenarioConditionKind.CounterAtLeast, Key = "trust", Amount = 2 } },
                Any = new[] { Flag("missing"), new ScenarioCondition { Kind = ScenarioConditionKind.OwnsMonster, Key = "leafkit" } },
                None = new[] { Flag("blocked") }
            };
            Assert.That(ScenarioConditions.Evaluate(conditions, progress, "leafkit"), Is.True);
            Assert.That(ScenarioConditions.Evaluate(conditions, progress, "aquafin"), Is.False);
            Assert.That(ScenarioConditions.Evaluate(conditions, null, "leafkit"), Is.False);
            ScenarioEffects.TryApply(progress, new[] { "blocked" }, null, null, out _);
            Assert.That(ScenarioConditions.Evaluate(conditions, progress, "leafkit"), Is.False);
        }

        [Test]
        public void MalformedPositiveOrNegativeConditionsFailClosed()
        {
            var progress = new WorldProgress();
            Assert.That(ScenarioConditions.Evaluate(new ScenarioRequirements { None = new ScenarioCondition[] { null } }, progress), Is.False);
            Assert.That(ScenarioConditions.Evaluate(new ScenarioRequirements
            { Any = new[] { new ScenarioCondition { Kind = ScenarioConditionKind.WorldUnlocked, Key = World }, null } }, progress), Is.False);
            Assert.That(ScenarioConditions.Evaluate(new ScenarioCondition { Kind = (ScenarioConditionKind)999, Key = "unknown" }, progress), Is.False);
        }

        [Test]
        public void BothChoiceRoutesRejoinWithoutLosingTheirConsequencesOrMutatingTheSeed()
        {
            var quest = BranchingQuest();
            SetQuests(quest);
            var seed = new WorldProgress();
            var result = ScenarioSimulation.Explore(_catalog, quest.Id, seed);
            Assert.That(result.Passed, Is.True, string.Join("\n", result.Issues));
            Assert.That(result.CompletedPaths.Count, Is.EqualTo(2));
            Assert.That(result.TerminalStates.Select(p => p.GetScenarioChoice(quest.Id + "/choose")), Is.EquivalentTo(new[] { "left", "right" }));
            Assert.That(result.TerminalStates.All(p => p.GetScenarioStatus(quest.Id) == ScenarioQuestStatus.Completed), Is.True);
            Assert.That(result.TerminalStates.All(p => p.IsScenarioWorldUnlocked("tideglass-coast")), Is.True);
            Assert.That(seed.GetScenarioStatus(quest.Id), Is.EqualTo(ScenarioQuestStatus.Inactive));
            Assert.That(seed.HasStoryFlag("left-chosen"), Is.False);
            Assert.That(seed.IsScenarioWorldUnlocked("tideglass-coast"), Is.False);
        }

        [Test]
        public void SimulatorReportsAConditionDeadlockWithItsChoiceTrace()
        {
            var quest = BranchingQuest();
            quest.FindNode("join").Transitions[0].Conditions = new ScenarioRequirements { All = new[] { Flag("unobtainable") } };
            SetQuests(quest);
            Assert.That(ScenarioValidation.Validate(_catalog), Is.Empty, "The structure is connected; only state exploration finds this missing fact.");
            var result = ScenarioSimulation.Explore(_catalog, quest.Id, new WorldProgress());
            Assert.That(result.Passed, Is.False);
            Assert.That(result.Issues.Any(x => x.Contains("choice:left") && x.Contains("no available continuation")), Is.True);
            Assert.That(result.CompletedPaths, Is.Empty);
        }

        [Test]
        public void StructuralValidationRejectsCyclesMissingReferencesAndUnreachableNodes()
        {
            var quest = BranchingQuest();
            quest.FindNode("join").Transitions[0].ToNodeId = "choose";
            SetQuests(quest);
            var errors = ScenarioValidation.Validate(_catalog);
            Assert.That(errors.Any(x => x.Contains("contains a cycle")), Is.True);
            Assert.That(errors.Any(x => x.Contains("unreachable node done")), Is.True);
            quest.FindNode("join").Transitions[0].ToNodeId = "missing";
            Invalidate();
            Assert.That(ScenarioValidation.Validate(_catalog).Any(x => x.Contains("unknown node")), Is.True);
        }

        [Test]
        public void MainQuestCannotBeBlockedByAnOptionalQuestAcceptanceRequirement()
        {
            var main = BranchingQuest();
            var optional = TerminalQuest("optional", ScenarioQuestKind.Side);
            main.Prerequisites.All = new[] { new ScenarioCondition { Kind = ScenarioConditionKind.QuestCompleted, Key = optional.Id } };
            SetQuests(main, optional);
            Assert.That(ScenarioValidation.Validate(_catalog).Any(x => x.Contains("cannot require an optional quest")), Is.True);
        }

        [Test]
        public void HiddenCaptureObjectiveMustBeRetryableAfterDefeat()
        {
            var quest = new ScenarioQuestDefinition
            {
                Id = "hidden", WorldId = World, Enabled = true, Kind = ScenarioQuestKind.Capture, EntryNodeId = "capture",
                Nodes = new[]
                {
                    new ScenarioNode { Id = "capture", Kind = ScenarioNodeKind.Encounter, LocationId = "refuge", EncounterId = "target",
                        EncounterGoal = ScenarioEncounterGoal.Capture, Transitions = new[] { Edge("continue", "done") } },
                    new ScenarioNode { Id = "done", Kind = ScenarioNodeKind.Complete }
                }
            };
            _world.ScenarioEncounters = new[]
            {
                new ScenarioEncounterDefinition { Id = "target", WorldId = World, LocationId = "refuge", QuestId = quest.Id, StageId = "capture",
                    RespawnPolicy = ScenarioEncounterRespawnPolicy.Once }
            };
            SetQuests(quest);
            Assert.That(ScenarioValidation.Validate(_catalog).Any(x => x.Contains("retry until capture")), Is.True);
            _world.ScenarioEncounters[0].RespawnPolicy = ScenarioEncounterRespawnPolicy.RetryUntilCaptured;
            Invalidate();
            Assert.That(ScenarioValidation.Validate(_catalog), Is.Empty);
            var simulation = ScenarioSimulation.Explore(_catalog, quest.Id, new WorldProgress());
            Assert.That(simulation.Incomplete, Is.True, "A path simulator must not fabricate a successful Legendary capture.");
            Assert.That(simulation.Passed, Is.False);
        }

        [Test]
        public void MissingRewardExecutionIsIncompleteInsteadOfAnAssumedSuccessfulSimulation()
        {
            var quest = TerminalQuest("rewarded", ScenarioQuestKind.Main);
            quest.CompletionRewardId = "grant";
            _world.ScenarioRewards = new[] { new ScenarioReward { Id = "grant", Flags = new[] { "earned" } } };
            SetQuests(quest);
            var incomplete = ScenarioSimulation.Explore(_catalog, quest.Id, new WorldProgress());
            Assert.That(incomplete.Incomplete, Is.True);
            Assert.That(incomplete.Passed, Is.False);
            string observedSource = null;
            var complete = ScenarioSimulation.Explore(_catalog, quest.Id, new WorldProgress(), (progress, id, source) =>
            {
                observedSource = source;
                return ScenarioEffects.TryApply(progress, _catalog.FindScenarioReward(id).Flags, null, null, out _);
            });
            Assert.That(complete.Passed, Is.True, string.Join("\n", complete.Issues));
            Assert.That(complete.TerminalStates.Single().HasStoryFlag("earned"), Is.True);
            Assert.That(observedSource, Is.EqualTo("quest:rewarded/complete"));
        }

        [Test]
        public void BoundedSimulationDoesNotMisreportTruncatedBranchCoverage()
        {
            SetQuests(BranchingQuest());
            var result = ScenarioSimulation.Explore(_catalog, "branch", new WorldProgress(), maxStates: 2);
            Assert.That(result.Truncated, Is.True);
            Assert.That(result.Passed, Is.False);
            Assert.That(result.VisitedStates, Is.LessThanOrEqualTo(2));
        }

        [Test]
        public void AutomaticTransitionAmbiguityAndDuplicateChoiceIdsAreRejected()
        {
            var node = new ScenarioNode { Id = "action", Kind = ScenarioNodeKind.Interact,
                Transitions = new[] { Edge("a", "done"), Edge("b", "done") } };
            Assert.That(ScenarioTransitions.TrySelect(node, "a", new WorldProgress(), out _, out string error), Is.False);
            Assert.That(error, Does.Contain("conflicting"));
            node.Kind = ScenarioNodeKind.Choice;
            node.Transitions[1].Id = "a";
            Assert.That(ScenarioTransitions.TrySelect(node, "a", new WorldProgress(), out _, out _), Is.False);
        }

        [Test]
        public void EndingsUsePriorityThenFallbackAndRejectWinningTies()
        {
            _world.ScenarioEndings = new[]
            {
                new ScenarioEndingDefinition { Id = "fallback", GroupId = "campaign", Enabled = true, Fallback = true },
                new ScenarioEndingDefinition { Id = "earned", GroupId = "campaign", Enabled = true, Priority = 5,
                    Conditions = new ScenarioRequirements { All = new[] { Flag("earned") } } }
            };
            Invalidate();
            var progress = new WorldProgress();
            Assert.That(ScenarioEndings.Select(_catalog, progress, "campaign", out _).Id, Is.EqualTo("fallback"));
            ScenarioEffects.TryApply(progress, new[] { "earned" }, null, null, out _);
            Assert.That(ScenarioEndings.Select(_catalog, progress, "campaign", out _).Id, Is.EqualTo("earned"));
            _world.ScenarioEndings = _world.ScenarioEndings.Append(new ScenarioEndingDefinition
            { Id = "ambiguous", GroupId = "campaign", Enabled = true, Priority = 5 }).ToArray();
            Invalidate();
            Assert.That(ScenarioEndings.Select(_catalog, progress, "campaign", out string error), Is.Null);
            Assert.That(error, Does.Contain("winning priority"));
        }

        [Test]
        public void DuplicateCatalogIdentitiesNeverResolveByAccidentalArrayOrder()
        {
            SetQuests(TerminalQuest("duplicate", ScenarioQuestKind.Main), TerminalQuest("duplicate", ScenarioQuestKind.Side),
                TerminalQuest("duplicate", ScenarioQuestKind.Main));
            Assert.That(_catalog.FindScenario("duplicate"), Is.Null);
            Assert.That(ScenarioValidation.Validate(_catalog).Any(x => x.Contains("duplicate quest identity")), Is.True);
        }

        [Test]
        public void SimulationResumesItsSavedStepAndNeverReplaysACompletedQuest()
        {
            SetQuests(BranchingQuest());
            var progress = new WorldProgress();
            ScenarioEffects.TryApply(progress, new[] { "left-chosen" }, null, null, out _);
            var set = typeof(WorldProgress).GetMethod("SetScenarioProgress", BindingFlags.Instance | BindingFlags.NonPublic);
            set.Invoke(progress, new object[] { "branch", ScenarioQuestStatus.Active, "join" });
            var resumed = ScenarioSimulation.Explore(_catalog, "branch", progress);
            Assert.That(resumed.Passed, Is.True, string.Join("\n", resumed.Issues));
            Assert.That(resumed.CompletedPaths.Count, Is.EqualTo(1));
            Assert.That(resumed.CompletedPaths[0], Is.EqualTo(new[] { "join", "done" }));
            Assert.That(progress.GetScenarioNode("branch"), Is.EqualTo("join"));
            set.Invoke(progress, new object[] { "branch", ScenarioQuestStatus.Completed, "done" });
            var completed = ScenarioSimulation.Explore(_catalog, "branch", progress);
            Assert.That(completed.Passed, Is.False);
            Assert.That(completed.Issues.Single(), Does.Contain("already finished"));
        }

        [Test]
        public void AuthoredEffectsCannotSkipWorldsOrTriggerAnImplicitLegacyReward()
        {
            var quest = TerminalQuest("invalid-effects", ScenarioQuestKind.Main);
            quest.Nodes[0].GrantedFlags = new[] { "lanterns-beacon-restored" };
            quest.Nodes[0].WorldUnlockIds = new[] { "astral-reverie" };
            SetQuests(quest);
            var errors = ScenarioValidation.Validate(_catalog);
            Assert.That(errors.Any(x => x.Contains("implicit reward")), Is.True);
            Assert.That(errors.Any(x => x.Contains("canonical world unlock order")), Is.True);
            quest.Nodes[0].GrantedFlags = Array.Empty<string>();
            quest.Nodes[0].WorldUnlockIds = Array.Empty<string>();
            quest.CompletionRewardId = "skip-worlds";
            _world.ScenarioRewards = new[] { new ScenarioReward { Id = "skip-worlds", WorldUnlocks = new[] { "astral-reverie" } } };
            Invalidate();
            Assert.That(ScenarioValidation.Validate(_catalog).Any(x => x.StartsWith("Quest invalid-effects") && x.Contains("canonical world unlock order")), Is.True);
        }

        [Test]
        public void ContributionExperienceRequiresAnActualBattleAtTheRewardSource()
        {
            var quest = BranchingQuest();
            quest.FindNode("join").RewardId = "contributors";
            _world.ScenarioRewards = new[] { new ScenarioReward
            { Id = "contributors", MonsterExperience = 12, ExperienceMode = RewardMonsterExperienceMode.Contributors } };
            SetQuests(quest);
            Assert.That(ScenarioValidation.Validate(_catalog).Any(x => x.Contains("without a guaranteed battle result")), Is.True);
            _world.ScenarioRewards[0].ExperienceMode = (RewardMonsterExperienceMode)999;
            Invalidate();
            Assert.That(ScenarioValidation.Validate(_catalog).Any(x => x.Contains("invalid EXP recipient mode")), Is.True);
        }

        [Test]
        public void SimulationPreservesCompletedEffectsRecordedChoicesAndPlayerExperienceGates()
        {
            var quest = BranchingQuest();
            quest.FindNode("choose").CounterEffects = new[] { new ScenarioCounterEffect { Id = "trust", Amount = 1 } };
            quest.FindNode("choose").Transitions[0].CounterEffects = new[] { new ScenarioCounterEffect { Id = "trust", Amount = 2 } };
            SetQuests(quest);
            var seed = new WorldProgress();
            ScenarioEffects.TryApply(seed, new[] { "left-chosen" }, null, new[] { new ScenarioCounterEffect { Id = "trust", Amount = 3 } }, out _);
            typeof(WorldProgress).GetMethod("SetScenarioProgress", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(seed, new object[] { quest.Id, ScenarioQuestStatus.Active, "choose" });
            typeof(WorldProgress).GetMethod("SetScenarioChoice", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(seed, new object[] { quest.Id + "/choose", "left" });
            typeof(WorldProgress).GetMethod("CompleteScenarioNode", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(seed, new object[] { quest.Id, "choose" });
            typeof(WorldProgress).GetMethod("AddPlayerExperience", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(seed, new object[] { 25 });
            var gate = new ScenarioCondition { Kind = ScenarioConditionKind.PlayerExperienceAtLeast, Key = "player", Amount = 25 };
            Assert.That(ScenarioConditions.Evaluate(gate, seed), Is.True);
            gate.Amount = 26;
            Assert.That(ScenarioConditions.Evaluate(gate, seed), Is.False);
            gate.Amount = -1;
            Assert.That(ScenarioConditions.IsValid(gate), Is.False);
            gate.Amount = 0;
            gate.Key = "another-player";
            Assert.That(ScenarioConditions.IsValid(gate), Is.False);
            var result = ScenarioSimulation.Explore(_catalog, quest.Id, seed);
            Assert.That(result.Passed, Is.True, string.Join("\n", result.Issues));
            Assert.That(result.CompletedPaths.Count, Is.EqualTo(1));
            var completed = result.TerminalStates.Single();
            Assert.That(completed.GetScenarioChoice(quest.Id + "/choose"), Is.EqualTo("left"));
            Assert.That(completed.GetScenarioCounter("trust"), Is.EqualTo(3), "Completed node and edge effects must not repeat.");
            Assert.That(completed.HasCompletedScenarioNode(quest.Id, "join"), Is.True);
            Assert.That(completed.HasCompletedScenarioNode(quest.Id, "done"), Is.True);
            Assert.That(seed.HasCompletedScenarioNode(quest.Id, "join"), Is.False);
        }

        [Test]
        public void FailureEndsAQuestWithoutItsSuccessRewardAndCannotSatisfyALegendaryCaptureQuest()
        {
            var quest = TerminalQuest("optional-failure", ScenarioQuestKind.Side);
            quest.Nodes[0].Failure = true;
            quest.Nodes[0].RewardId = "failure-reward";
            quest.CompletionRewardId = "success-reward";
            _world.ScenarioRewards = new[]
            {
                new ScenarioReward { Id = "failure-reward", Flags = new[] { "failed-grant" } },
                new ScenarioReward { Id = "success-reward", Flags = new[] { "success-grant" } }
            };
            SetQuests(quest);
            var result = ScenarioSimulation.Explore(_catalog, quest.Id, new WorldProgress(), (progress, reward, source) =>
                ScenarioEffects.TryApply(progress, _catalog.FindScenarioReward(reward).Flags, null, null, out _));
            Assert.That(result.Passed, Is.True, string.Join("\n", result.Issues));
            Assert.That(result.CompletedPaths, Is.Empty);
            Assert.That(result.FailedPaths.Count, Is.EqualTo(1));
            var failed = result.TerminalStates.Single();
            Assert.That(failed.GetScenarioStatus(quest.Id), Is.EqualTo(ScenarioQuestStatus.Failed));
            Assert.That(failed.HasStoryFlag("failed-grant"), Is.True);
            Assert.That(failed.HasStoryFlag("success-grant"), Is.False);
            Assert.That(ScenarioConditions.Evaluate(new ScenarioCondition { Kind = ScenarioConditionKind.QuestFailed, Key = quest.Id }, failed), Is.True);
            quest.Kind = ScenarioQuestKind.Capture;
            quest.EntryNodeId = "capture";
            quest.Nodes = new[]
            {
                new ScenarioNode { Id = "capture", Kind = ScenarioNodeKind.Encounter, LocationId = "refuge", EncounterId = "target",
                    EncounterGoal = ScenarioEncounterGoal.Capture, Transitions = new[] { Edge("continue", "done") } }, quest.Nodes[0]
            };
            _world.ScenarioEncounters = new[] { new ScenarioEncounterDefinition { Id = "target", WorldId = World, LocationId = "refuge",
                QuestId = quest.Id, StageId = "capture", RespawnPolicy = ScenarioEncounterRespawnPolicy.RetryUntilCaptured } };
            Invalidate();
            Assert.That(ScenarioValidation.Validate(_catalog).Any(x => x.Contains("capture objective that can reach a successful ending")), Is.True);
        }

        [Test]
        public void MapBindingsUseAnExplicitMonsterAndSupportQuestScopedStageOccurrences()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                map.Id = World;
                monster.Id = "test-target";
                var location = new MapNodeDefinition { Id = "arena", Trigger = NodeTrigger.Wild, FixedMonster = monster };
                map.Nodes = new[] { location };
                var encounter = new ScenarioEncounterDefinition { Id = "target", WorldId = World, LocationId = location.Id };
                _world.ScenarioEncounters = new[] { encounter };
                Invalidate();
                var errors = ScenarioValidation.Validate(_catalog, new[] { map }, new[] { monster });
                Assert.That(errors.Any(x => x.Contains("own explicit monster")), Is.True);
                Assert.That(errors.Any(x => x.Contains("matching ScenarioEncounterId")), Is.True);
                encounter.Monster = monster;
                location.ScenarioEncounterId = encounter.Id;
                monster.IsRetired = true;
                monster.AcquisitionMethods = MonsterAcquisitionMethods.GuardianVictory;
                Invalidate();
                Assert.That(ScenarioValidation.Validate(_catalog, new[] { map }, new[] { monster }).Any(x => x.Contains("removed monster")), Is.True);
                monster.IsRetired = false;
                monster.AcquisitionMethods = MonsterAcquisitionMethods.Legacy;
                encounter.RespawnPolicy = ScenarioEncounterRespawnPolicy.OncePerQuestStage;
                encounter.QuestId = "staged";
                var quest = new ScenarioQuestDefinition { Id = "staged", WorldId = World, Enabled = true, EntryNodeId = "first", Nodes = new[]
                {
                    new ScenarioNode { Id = "first", Kind = ScenarioNodeKind.Encounter, LocationId = location.Id, EncounterId = encounter.Id,
                        Transitions = new[] { Edge("next", "second") } },
                    new ScenarioNode { Id = "second", Kind = ScenarioNodeKind.Encounter, LocationId = location.Id, EncounterId = encounter.Id,
                        Transitions = new[] { Edge("finish", "done") } },
                    new ScenarioNode { Id = "done", Kind = ScenarioNodeKind.Complete }
                } };
                int oldRevision = _catalog.Revision;
                SetQuests(quest);
                Assert.That(_catalog.Revision, Is.GreaterThan(oldRevision));
                Assert.That(ScenarioValidation.Validate(_catalog, new[] { map }, new[] { monster }), Is.Empty);
                Assert.That(ScenarioEncounterLifecycle.OccurrenceId(encounter, "first"), Is.Not.EqualTo(ScenarioEncounterLifecycle.OccurrenceId(encounter, "second")));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(monster);
                UnityEngine.Object.DestroyImmediate(map);
            }
        }

        [Test]
        public void ScenarioAcceptsAnAuthoredBossTeam()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var lead = ScriptableObject.CreateInstance<MonsterDefinition>();
            var guardian = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                map.Id = World;
                lead.Id = "team-lead";
                guardian.Id = "team-guardian";
                guardian.AcquisitionMethods = MonsterAcquisitionMethods.Legacy;
                var node = new MapNodeDefinition { Id = "guardian", Trigger = NodeTrigger.Boss,
                    ScenarioEncounterId = "guardian-team", TrainerTeam = new[]
                    {
                        new TrainerTeamMember { Monster = lead, Level = 10 },
                        new TrainerTeamMember { Monster = guardian, Level = 20 }
                    } };
                map.Nodes = new[] { node };
                _world.ScenarioEncounters = new[] { new ScenarioEncounterDefinition
                {
                    Id = node.ScenarioEncounterId, WorldId = World, LocationId = node.Id
                } };
                Invalidate();
                Assert.That(ScenarioValidation.Validate(_catalog, new[] { map }, new[] { lead, guardian }), Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(map);
                UnityEngine.Object.DestroyImmediate(lead);
                UnityEngine.Object.DestroyImmediate(guardian);
            }
        }

        [Test]
        public void ExplicitWorldCompletionDoesNotRequireMutuallyExclusiveMainQuestsToBothFinish()
        {
            var chosen = TerminalQuest("chosen-route", ScenarioQuestKind.Main);
            chosen.Nodes[0].WorldCompletionIds = new[] { World };
            var alternate = TerminalQuest("alternate-route", ScenarioQuestKind.Main);
            alternate.Prerequisites.All = new[] { Flag("alternate-selected") };
            SetQuests(chosen, alternate);
            var result = ScenarioSimulation.Explore(_catalog, chosen.Id, new WorldProgress());
            Assert.That(result.Passed, Is.True, string.Join("\n", result.Issues));
            var completed = result.TerminalStates.Single();
            Assert.That(completed.IsScenarioWorldCompleted(World), Is.True);
            Assert.That(completed.GetScenarioStatus(chosen.Id), Is.EqualTo(ScenarioQuestStatus.Completed));
            Assert.That(completed.GetScenarioStatus(alternate.Id), Is.EqualTo(ScenarioQuestStatus.Inactive));
            chosen.Nodes[0].WorldCompletionIds = new[] { "tideglass-coast" };
            Invalidate();
            Assert.That(ScenarioValidation.Validate(_catalog).Any(x => x.Contains("complete only its own authored world")), Is.True);
        }

        [Test]
        public void IndependentlyActiveQuestsNeedDistinctLogicalLocations()
        {
            var main = BranchingQuest();
            var optional = BranchingQuest();
            optional.Id = "optional-route";
            optional.Kind = ScenarioQuestKind.Side;
            SetQuests(main, optional);
            Assert.That(ScenarioValidation.Validate(_catalog).Any(x => x.Contains("independently active quests need distinct logical locations")), Is.True);
            optional.Kind = ScenarioQuestKind.Main;
            Invalidate();
            Assert.That(ScenarioValidation.Validate(_catalog), Is.Empty, "Only one main quest can be active, so its locations can be reused.");
            optional.Kind = ScenarioQuestKind.Side;
            foreach (var node in optional.Nodes) if (node.Kind != ScenarioNodeKind.Complete) node.LocationId = "optional-junction";
            Invalidate();
            Assert.That(ScenarioValidation.Validate(_catalog), Is.Empty);
        }

        [Test]
        public void PriorAcquisitionRequiresExplicitCaptureCreditAndNeverInventsABattleReward()
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                monster.Id = "retained-legendary";
                var capture = new ScenarioNode { Id = "capture", Kind = ScenarioNodeKind.Encounter, LocationId = "refuge",
                    EncounterId = "retained-target", EncounterGoal = ScenarioEncounterGoal.Capture, Transitions = new[] { Edge("finish", "done") } };
                var quest = new ScenarioQuestDefinition { Id = "retained-quest", WorldId = World, Enabled = true, Kind = ScenarioQuestKind.Capture,
                    EntryNodeId = capture.Id, Nodes = new[] { capture, new ScenarioNode { Id = "done", Kind = ScenarioNodeKind.Complete } } };
                _world.ScenarioEncounters = new[] { new ScenarioEncounterDefinition { Id = capture.EncounterId, WorldId = World, LocationId = capture.LocationId,
                    QuestId = quest.Id, StageId = capture.Id, Monster = monster, RespawnPolicy = ScenarioEncounterRespawnPolicy.RetryUntilCaptured } };
                SetQuests(quest);
                var seed = new WorldProgress();
                typeof(WorldProgress).GetMethod("InitializeMonsterExperience", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(seed, new object[] { monster.Id, 1 });
                Assert.That(ScenarioConditions.Evaluate(new ScenarioCondition { Kind = ScenarioConditionKind.OwnsMonster, Key = monster.Id }, seed), Is.False);
                Assert.That(ScenarioConditions.Evaluate(new ScenarioCondition { Kind = ScenarioConditionKind.MonsterPreviouslyAcquired, Key = monster.Id }, seed), Is.True);
                var blocked = ScenarioSimulation.Explore(_catalog, quest.Id, seed);
                Assert.That(blocked.Passed, Is.False);
                Assert.That(blocked.Issues.Any(x => x.Contains("already acquired")), Is.True);
                capture.AcceptPriorAcquisition = true;
                Invalidate();
                var credited = ScenarioSimulation.Explore(_catalog, quest.Id, seed);
                Assert.That(credited.Passed, Is.True, string.Join("\n", credited.Issues));
                Assert.That(credited.TerminalStates.Single().GetScenarioStatus(quest.Id), Is.EqualTo(ScenarioQuestStatus.Completed));
                capture.RewardId = "battle-only";
                _world.ScenarioRewards = new[] { new ScenarioReward { Id = "battle-only", MonsterExperience = 8, ExperienceMode = RewardMonsterExperienceMode.Contributors } };
                Invalidate();
                Assert.That(ScenarioValidation.Validate(_catalog).Any(x => x.Contains("without a guaranteed battle result")), Is.True);
            }
            finally { UnityEngine.Object.DestroyImmediate(monster); }
        }

        private static ScenarioQuestDefinition BranchingQuest() => new ScenarioQuestDefinition
        {
            Id = "branch", WorldId = World, Enabled = true, EntryNodeId = "choose", Kind = ScenarioQuestKind.Main,
            Nodes = new[]
            {
                new ScenarioNode { Id = "choose", Kind = ScenarioNodeKind.Choice, LocationId = "junction", Transitions = new[]
                {
                    new ScenarioTransition { Id = "left", ChoiceText = "Left", ToNodeId = "join", GrantedFlags = new[] { "left-chosen" } },
                    new ScenarioTransition { Id = "right", ChoiceText = "Right", ToNodeId = "join", GrantedFlags = new[] { "right-chosen" } }
                } },
                new ScenarioNode { Id = "join", Kind = ScenarioNodeKind.Interact, LocationId = "junction", GrantedFlags = new[] { "at-join" },
                    Transitions = new[] { new ScenarioTransition { Id = "continue", ToNodeId = "done", Conditions = new ScenarioRequirements
                    { All = new[] { Flag("at-join") }, Any = new[] { Flag("left-chosen"), Flag("right-chosen") } } } } },
                new ScenarioNode { Id = "done", Kind = ScenarioNodeKind.Complete, WorldUnlockIds = new[] { "tideglass-coast" } }
            }
        };

        private static ScenarioQuestDefinition TerminalQuest(string id, ScenarioQuestKind kind) => new ScenarioQuestDefinition
        { Id = id, WorldId = World, Enabled = true, Kind = kind, EntryNodeId = "done", Nodes = new[] { new ScenarioNode { Id = "done", Kind = ScenarioNodeKind.Complete } } };
        private static ScenarioTransition Edge(string id, string target) => new ScenarioTransition { Id = id, ChoiceText = id, ToNodeId = target };
        private static ScenarioCondition Flag(string key) => new ScenarioCondition { Kind = ScenarioConditionKind.Flag, Key = key };
        private void SetQuests(params ScenarioQuestDefinition[] quests) { _world.Scenarios = quests; Invalidate(); }
        private void Invalidate() => typeof(RealmAdventureCatalog).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_catalog, null);
    }
}
