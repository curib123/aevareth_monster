using System;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class ScenarioSpawnTests
    {
        [Test]
        public void PrimarySlotUsesPriorityThenStableIdAcrossDifferentCharacters()
        {
            var first = Spawn("actor-a", ScenarioSpawnRole.PrimaryNpc, 5);
            var other = Spawn("actor-b", ScenarioSpawnRole.PrimaryNpc, 5);
            var lower = Spawn("actor-c", ScenarioSpawnRole.PrimaryNpc, 4);
            var optional = Spawn("side-actor", ScenarioSpawnRole.OptionalNpc, 100);
            first.Identity = "first-character";
            other.Identity = "different-character";
            Assert.That(ScenarioSpawnSelector.SelectPrimary(new[] { lower, other, optional, first }, _ => true), Is.SameAs(first));
            Assert.That(ScenarioSpawnSelector.SelectPrimary(new[] { first, optional, other, lower }, _ => true), Is.SameAs(first));
            other.Priority = 6;
            Assert.That(ScenarioSpawnSelector.SelectPrimary(new[] { first, other, optional }, _ => true), Is.SameAs(other));
            Assert.That(optional.Enabled, Is.True, "Choosing the main NPC must not mutate an optional actor's eligibility.");
        }

        [Test]
        public void DisabledAndIneligibleActorsCannotReserveThePrimarySlot()
        {
            var disabled = Spawn("disabled", ScenarioSpawnRole.PrimaryNpc, 100);
            disabled.Enabled = false;
            var locked = Spawn("locked", ScenarioSpawnRole.PrimaryNpc, 99);
            var eligible = Spawn("eligible", ScenarioSpawnRole.PrimaryNpc, 0);
            var optional = Spawn("optional", ScenarioSpawnRole.OptionalNpc, 200);
            var definitions = new[] { disabled, locked, eligible, optional };
            Assert.That(ScenarioSpawnSelector.SelectPrimary(definitions, spawn => spawn != locked), Is.SameAs(eligible));
            Assert.That(ScenarioSpawnSelector.SelectPrimary(definitions, _ => false), Is.Null);
            Assert.That(ScenarioSpawnSelector.SelectPrimary(definitions, null), Is.Null);
        }

        [Test]
        public void OnceEncounterKeepsTheSameOccurrenceAndStaysResolvedOnRevisit()
        {
            var encounter = Encounter(ScenarioEncounterRespawnPolicy.Once);
            string firstVisit = ScenarioEncounterLifecycle.OccurrenceId(encounter);
            Assert.That(ScenarioEncounterLifecycle.OccurrenceId(encounter), Is.EqualTo(firstVisit));
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(encounter, firstVisit, true, false, false), Is.True);
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(encounter, firstVisit, true, true, false), Is.False);
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(encounter, "a-new-visit", true, false, false), Is.False);
        }

        [Test]
        public void StageScopedEncounterResetsOnlyForAnExplicitDifferentQuestStage()
        {
            var encounter = Encounter(ScenarioEncounterRespawnPolicy.OncePerQuestStage);
            encounter.QuestId = "quest-a";
            string first = ScenarioEncounterLifecycle.OccurrenceId(encounter, "stage-one");
            string next = ScenarioEncounterLifecycle.OccurrenceId(encounter, "stage-two");
            Assert.That(next, Is.Not.EqualTo(first));
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(encounter, first, true, true, false), Is.False);
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(encounter, next, true, false, false), Is.True);
            Assert.That(ScenarioEncounterLifecycle.OccurrenceId(encounter), Is.Empty);
            encounter.StageId = "stage-one";
            Assert.That(ScenarioEncounterLifecycle.OccurrenceId(encounter, "stage-two"), Is.Empty);
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(encounter, next, true, false, false), Is.False);
        }

        [Test]
        public void LegendaryDefeatAllowsCaptureRetryButCapturedClaimAlwaysSuppressesIt()
        {
            var encounter = Encounter(ScenarioEncounterRespawnPolicy.RetryUntilCaptured);
            encounter.CaptureOpportunityId = "unique-opportunity";
            string occurrence = ScenarioEncounterLifecycle.OccurrenceId(encounter);
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(encounter, occurrence, true, true, false), Is.True);
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(encounter, occurrence, true, true, true), Is.False);
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(encounter, occurrence, true, false, true), Is.False,
                "A retained capture claim must still suppress a released legendary.");
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(encounter, occurrence, true, false, false, false), Is.False);
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(encounter, occurrence, false, false, false), Is.False);
        }

        [Test]
        public void TrainingNeedsAnExplicitCounterAndDoesNotReplayTheSameResolvedAttempt()
        {
            var encounter = Encounter(ScenarioEncounterRespawnPolicy.RepeatableTraining);
            Assert.That(ScenarioEncounterLifecycle.OccurrenceId(encounter), Is.Empty);
            Assert.That(ScenarioEncounterLifecycle.OccurrenceId(encounter, trainingOccurrence: -1), Is.Empty);
            string first = ScenarioEncounterLifecycle.OccurrenceId(encounter, trainingOccurrence: 1);
            string next = ScenarioEncounterLifecycle.OccurrenceId(encounter, trainingOccurrence: 2);
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(encounter, first, true, false, false), Is.True);
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(encounter, first, true, true, false), Is.False);
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(encounter, next, true, false, false), Is.True);
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(encounter, encounter.Id + ":training:0", true, false, false), Is.False);
        }

        [Test]
        public void EarlierOrdinaryCaptureDoesNotBlockANewStageOrTrainingOccurrence()
        {
            var staged = Encounter(ScenarioEncounterRespawnPolicy.OncePerQuestStage);
            staged.QuestId = "quest";
            string currentStage = ScenarioEncounterLifecycle.OccurrenceId(staged, "first");
            string nextStage = ScenarioEncounterLifecycle.OccurrenceId(staged, "second");
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(staged, currentStage, true, true, true), Is.False);
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(staged, nextStage, true, false, true), Is.True);
            var training = Encounter(ScenarioEncounterRespawnPolicy.RepeatableTraining);
            string currentTraining = ScenarioEncounterLifecycle.OccurrenceId(training, trainingOccurrence: 1);
            string nextTraining = ScenarioEncounterLifecycle.OccurrenceId(training, trainingOccurrence: 2);
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(training, currentTraining, true, true, true), Is.False);
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(training, nextTraining, true, false, true), Is.True,
                "The session separately enforces permanent Legendary claims; ordinary training remains repeatable.");
        }

        [Test]
        public void InvalidDisabledOrUnscopedEncountersFailClosed()
        {
            var encounter = Encounter(ScenarioEncounterRespawnPolicy.Once);
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(encounter, "", true, false, false), Is.False);
            encounter.Enabled = false;
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(encounter, encounter.Id, true, false, false), Is.False);
            encounter.Enabled = true;
            encounter.RespawnPolicy = (ScenarioEncounterRespawnPolicy)999;
            Assert.That(ScenarioEncounterLifecycle.OccurrenceId(encounter), Is.Empty);
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(encounter, encounter.Id, true, false, false), Is.False);
        }

        [Test]
        public void TrainingCompletionUsesABoundedMonotoneWatermarkAcrossSaveRoundTrips()
        {
            var progress = new WorldProgress();
            for (int occurrence = 1; occurrence <= 1000; occurrence++)
                RecordEncounter(progress, "practice", "practice:training:" + occurrence, true, false);
            RecordEncounter(progress, "practice", "practice:training:12", true, false);
            RecordEncounter(progress, "practice", "practice:training:1001", false, false);
            var records = (System.Collections.IDictionary)typeof(WorldProgress)
                .GetField("_scenarioEncounters", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(progress);
            Assert.That(records.Count, Is.Zero, "Repeat training must not add one saved receipt row per completed fight.");
            var restored = RestoreScenarioProgress((WorldProgress)InvokeProgress(progress, "Copy"));
            Assert.That(restored.GetScenarioCounter("encounter-resolved:practice"), Is.EqualTo(1000));
            Assert.That(restored.HasScenarioEncounterResolved("practice", "practice:training:1"), Is.True);
            Assert.That(restored.HasScenarioEncounterResolved("practice", "practice:training:1000"), Is.True);
            Assert.That(restored.HasScenarioEncounterResolved("practice", "practice:training:1001"), Is.False);
            Assert.That(restored.HasScenarioEncounterResolved("other", "other:training:1"), Is.False);
        }

        [Test]
        public void CaptureClaimSurvivesReleaseLegacyExplorationResetAndAStaleOutcome()
        {
            var progress = new WorldProgress();
            RecordEncounter(progress, "legendary", "legendary", true, false);
            var updated = (WorldProgress)InvokeProgress(progress, "Copy");
            RecordEncounter(updated, "legendary", "legendary", true, true);
            Assert.That(progress.HasScenarioEncounterCaptured("legendary"), Is.False,
                "Preparing a capture must not mutate the published progress before commit.");
            RecordEncounter(updated, "legendary", "legendary", false, false);
            InvokeProgress(updated, "Capture", "legendary-species");
            InvokeProgress(updated, "RemoveCapturedMonster", "legendary-species");
            InvokeProgress(updated, "ClearExplorationProgress", (object)Array.Empty<string>());
            var restored = RestoreScenarioProgress(updated);
            Assert.That(restored.HasScenarioEncounterCaptured("legendary"), Is.True);
            Assert.That(restored.HasScenarioEncounterResolved("legendary", "legendary"), Is.True);
            Assert.That(ScenarioEncounterLifecycle.CanSpawn(new ScenarioEncounterDefinition
                { Id = "legendary", RespawnPolicy = ScenarioEncounterRespawnPolicy.RetryUntilCaptured }, "legendary", true,
                restored.HasScenarioEncounterResolved("legendary", "legendary"), restored.HasScenarioEncounterCaptured("legendary")), Is.False);
        }

        [Test]
        public void ScenarioEncounterCannotBeResolvedWithoutAnAuthoritativeBattle()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var world = ScriptableObject.CreateInstance<RealmWorldStory>();
            var catalog = ScriptableObject.CreateInstance<RealmAdventureCatalog>();
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                map.Id = world.WorldId = "verdant-reach";
                monster.Id = "fixture-monster";
                var location = new MapNodeDefinition { Id = "battle-location", Trigger = NodeTrigger.Wild,
                    ScenarioEncounterId = "fixture-encounter", RewardCoins = 123, GrantedStoryFlag = "retired-battle-flag" };
                map.Nodes = new[] { location };
                var quest = new ScenarioQuestDefinition
                {
                    Id = "fixture-quest", Enabled = true, Kind = ScenarioQuestKind.Main, WorldId = map.Id,
                    Title = "Fixture quest", EntryNodeId = "battle", Nodes = new[]
                    {
                        new ScenarioNode { Id = "battle", Kind = ScenarioNodeKind.Encounter, LocationId = location.Id,
                            EncounterId = location.ScenarioEncounterId, Transitions = new[]
                            { new ScenarioTransition { Id = "finish", ToNodeId = "done" } } },
                        new ScenarioNode { Id = "done", Kind = ScenarioNodeKind.Complete }
                    }
                };
                world.Scenarios = new[] { quest };
                world.ScenarioEncounters = new[] { new ScenarioEncounterDefinition
                    { Id = location.ScenarioEncounterId, WorldId = map.Id, LocationId = location.Id,
                        QuestId = quest.Id, StageId = "battle", Monster = monster } };
                catalog.ScenariosEnabled = true;
                Set(catalog, "_worldStories", new[] { world });
                var session = new WorldSession();
                Set(session, "_adventureCatalog", catalog);
                Set(session, "_scenarioMaps", new[] { map });
                Set(session, "_recoveryCatalog", new[] { monster });
                InvokeProgress(session.Progress, "SetScenarioProgress", quest.Id, ScenarioQuestStatus.Active, "battle");
                typeof(WorldProgress).GetProperty("MainScenarioId").SetValue(session.Progress, quest.Id);
                Assert.That(session.VisitNode(map, location.Id, 1), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
                var published = session.Progress;
                Assert.That(session.ResolveEncounter(true, false), Is.False);
                Assert.That(session.ResolveEncounter(true, true), Is.False);
                Assert.That(session.LastError, Does.Contain("authoritative"));
                Assert.That(session.Progress, Is.SameAs(published));
                Assert.That(session.Progress.Coins, Is.EqualTo(0));
                Assert.That(session.Progress.GetScenarioNode(quest.Id), Is.EqualTo("battle"));
                Assert.That(session.Progress.HasScenarioEncounterResolved(location.ScenarioEncounterId, location.ScenarioEncounterId), Is.False);
                Assert.That(session.Progress.HasStoryFlag(location.GrantedStoryFlag), Is.False);
                Assert.That(session.Encounter, Is.Not.Null, "Rejected synthetic outcomes must keep the encounter available for a real battle.");
            }
            finally { Object.DestroyImmediate(catalog); Object.DestroyImmediate(world); Object.DestroyImmediate(map); Object.DestroyImmediate(monster); }
        }

        [Test]
        public void FixedMonsterBypassesPoolRandomnessAndEmptyBindingKeepsLegacyFallback()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var fixedMonster = ScriptableObject.CreateInstance<MonsterDefinition>();
            var other = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                map.Id = "fixed-encounter-test";
                fixedMonster.Id = "fixed-monster";
                other.Id = "other-monster";
                var node = new MapNodeDefinition
                {
                    Id = "fixed-location", Trigger = NodeTrigger.Wild, FixedMonster = fixedMonster,
                    WildPool = new[] { other }
                };
                map.Nodes = new[] { node };
                var session = new WorldSession();
                for (int seed = 0; seed < 16; seed++)
                    Assert.That(session.GetWildPreview(map, node, seed), Is.SameAs(fixedMonster));
                node.FixedMonster = null;
                Assert.That(session.GetWildPreview(map, node, 42), Is.SameAs(other));
                node.ScenarioEncounterId = "missing-definition";
                Assert.That(session.GetWildPreview(map, node, 42), Is.Null,
                    "A broken scenario binding must never silently use the legacy random pool.");
                node.ScenarioEncounterId = null;
                node.FixedMonster = fixedMonster;
                session.ExplorationContent = false;
                Assert.That(session.GetWildPreview(map, node, 42), Is.Null, "The current empty-world mode must remain empty.");
            }
            finally { Object.DestroyImmediate(map); Object.DestroyImmediate(fixedMonster); Object.DestroyImmediate(other); }
        }

        [Test]
        public void MissingScenarioActorHidesItsVisualAndDisablesItsTrigger()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var ownerObject = new GameObject("Scenario owner");
            ownerObject.SetActive(false);
            var actorObject = new GameObject("Missing scenario actor");
            actorObject.transform.SetParent(ownerObject.transform);
            try
            {
                map.Id = "spawn-binding-test";
                map.Nodes = new[] { new MapNodeDefinition { Id = "npc", Trigger = NodeTrigger.Npc } };
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", new WorldSession { ExplorationContent = false });
                Set(owner, "_currentMap", map);
                var trigger = actorObject.AddComponent<BoxCollider2D>();
                var presentation = ownerObject.AddComponent<PlatformerStoryPresentation>();
                Set(presentation, "_owner", owner);
                Set(presentation, "_actors", new[] { new PlatformerStoryPresentation.Actor
                {
                    Visual = actorObject, Trigger = trigger, WorldId = map.Id, LocationId = "npc",
                    ScenarioSpawnId = "missing-actor"
                } });
                typeof(PlatformerStoryPresentation).GetMethod("Refresh", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(presentation, Array.Empty<object>());
                Assert.That(actorObject.activeSelf, Is.False);
                Assert.That(trigger.enabled, Is.False);
            }
            finally { Object.DestroyImmediate(ownerObject); Object.DestroyImmediate(map); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void StandaloneGameplaySurvivesStoryAndScenarioModeChanges(bool scenariosEnabled)
        {
            using (var fixture = new ScenarioFixture())
            {
                var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
                var ownerObject = new GameObject("Standalone course owner");
                ownerObject.SetActive(false);
                try
                {
                    fixture.Catalog.ScenariosEnabled = scenariosEnabled;
                    var session = fixture.Session;
                    session.ExplorationContent = false;
                    monster.Id = "gameplay-monster";
                    monster.MaxHp = 20;
                    monster.Attack = 5;
                    var wild = new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild,
                        StandaloneWildEncounter = true, FixedMonster = monster };
                    var trainer = new MapNodeDefinition { Id = "trainer", Trigger = NodeTrigger.Trainer,
                        StandaloneGameplay = true, TrainerMonster = monster };
                    var chest = new MapNodeDefinition { Id = "chest", Trigger = NodeTrigger.Treasure, StandaloneGameplay = true,
                        AllowReplay = false, RewardCoins = 17, GrantedStoryFlag = "retained-story-flag" };
                    var legacy = new MapNodeDefinition { Id = "legacy", Trigger = NodeTrigger.Trainer, TrainerMonster = monster };
                    var broken = new MapNodeDefinition { Id = "broken", Trigger = NodeTrigger.Wild, StandaloneGameplay = true,
                        ScenarioEncounterId = "missing-definition", FixedMonster = monster };
                    var map = fixture.Map;
                    map.Nodes = new[] { map.Nodes[0], map.Nodes[1], map.Nodes[2], wild, trainer, chest, legacy, broken };
                    session.SelectMap(map);
                    var owner = ownerObject.AddComponent<WorldMapScreen>();
                    Set(owner, "_session", session);
                    Set(owner, "_currentMap", map);
                    foreach (var node in new[] { wild, trainer, chest })
                    {
                        Assert.That(owner.TryGetPlatformerActorState(map.Id, node.Id, out bool visible, out bool reachable), Is.True);
                        Assert.That(visible && reachable, Is.True, node.Id);
                    }
                    Assert.That(session.HasNodeEvent(map, legacy), Is.False);
                    Assert.That(session.HasNodeEvent(map, broken), Is.False);
                    Assert.That(session.CompleteNode(map, chest), Is.False, "Treasure requires its reached location.");
                    foreach (var node in new[] { wild, trainer })
                    {
                        Reach(node);
                        Assert.That(session.VisitNode(map, node.Id, 12), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
                        Assert.That(session.Encounter.Enemy, Is.SameAs(monster));
                        Assert.That(session.CompleteNode(map, node), Is.False, "Only battle can complete a gameplay encounter.");
                        session.CancelEncounter();
                    }
                    Reach(chest);
                    Assert.That(session.VisitNode(map, chest.Id, 12), Is.EqualTo(NodeVisitResult.Empty), session.LastError);
                    Assert.That(session.Progress.Coins, Is.EqualTo(17));
                    Assert.That(session.Progress.HasStoryFlag(chest.GrantedStoryFlag), Is.False);
                    Assert.That(session.HasNodeEvent(map, chest), Is.False);
                    Assert.That(session.CompleteNode(map, chest), Is.True);
                    Assert.That(session.Progress.Coins, Is.EqualTo(17));

                    void Reach(MapNodeDefinition node)
                    {
                        Assert.That(session.TryBeginPlatformerTravel(map, node.Id), Is.True, session.LastError);
                        Assert.That(session.ArriveAtNode(), Is.True, session.LastError);
                    }
                }
                finally { Object.DestroyImmediate(ownerObject); Object.DestroyImmediate(monster); }
            }
        }

        [Test]
        public void StandaloneDivineRequiresDiscoveryAndCaptureWithoutJoiningOrdinaryPools()
        {
            using (var fixture = new ScenarioFixture())
            {
                var wild = ScriptableObject.CreateInstance<MonsterDefinition>();
                var divine = ScriptableObject.CreateInstance<MonsterDefinition>();
                var other = ScriptableObject.CreateInstance<MapDefinition>();
                try
                {
                    fixture.Catalog.ScenariosEnabled = false;
                    var session = fixture.Session;
                    session.ExplorationContent = false;
                    wild.Id = "ordinary-wild"; wild.Element = MapElement.Grass; wild.MaxHp = 60; wild.Attack = 60;
                    wild.SkillProgression = new[] { BattleSkills.ForElement(MapElement.Grass)[0].Id };
                    divine.Id = "hidden-divine"; divine.Kind = MonsterKind.Divine; divine.Element = MapElement.Grass;
                    divine.MaxHp = 4; divine.Attack = 1;
                    divine.SkillProgression = wild.SkillProgression;
                    var ordinary = new MapNodeDefinition { Id = "grass-habitat", Trigger = NodeTrigger.Wild, StandaloneGameplay = true };
                    var shrine = new MapNodeDefinition { Id = "hidden-shrine" };
                    var challenge = new MapNodeDefinition
                    {
                        Id = "hidden-challenge", Trigger = NodeTrigger.Wild, StandaloneGameplay = true, RequiresCapture = true,
                        FixedMonster = divine, RespawnPolicy = WildRespawnPolicy.Revisit, Level = 1,
                        GameplayRequirements = new ScenarioRequirements
                        {
                            All = new[] { new ScenarioCondition { Kind = ScenarioConditionKind.DiscoveredLocation, Key = shrine.Id } }
                        }
                    };
                    var map = fixture.Map;
                    map.Nodes = new[] { map.Nodes[0], ordinary, shrine, challenge };
                    other.Id = "divine-revisit";
                    other.Nodes = new[] { new MapNodeDefinition { Id = "entry" } };
                    Assert.That(session.TryEnterWorld(map), Is.True, session.LastError);
                    map.EncounterPool = new[] { divine, wild };
                    Assert.That(session.GetWildPreview(map, ordinary, 12), Is.SameAs(wild));
                    map.EncounterPool = new[] { divine };
                    Assert.That(session.GetWildPreview(map, ordinary, 12), Is.Null);
                    ordinary.FixedMonster = divine;
                    Assert.That(session.GetWildPreview(map, ordinary, 12), Is.Null, "An ordinary fixed site cannot expose a Divine.");
                    Assert.That(session.HasNodeEvent(map, challenge), Is.False);
                    Assert.That(session.TryBeginPlatformerTravel(map, challenge.Id), Is.False);
                    Assert.That(session.TryBeginPlatformerTravel(map, shrine.Id) && session.ArriveAtNode(), Is.True, session.LastError);
                    Assert.That(session.GetWildPreview(map, challenge, 12), Is.SameAs(divine));
                    Assert.That(session.TryBeginPlatformerTravel(map, challenge.Id) && session.ArriveAtNode(), Is.True, session.LastError);
                    Assert.That(session.VisitNode(map, challenge.Id, 12), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
                    var battle = session.CreateBattle(wild.Id, new[] { wild, divine }, 42);
                    for (int turn = 0; turn < 8 && !battle.IsOver; turn++)
                        Assert.That(session.TryBattleAttack(battle), Is.True, session.LastError);
                    Assert.That(battle.Victory && !battle.Captured, Is.True);
                    Assert.That(session.Progress.HasGameplayDefeat(map.Id, divine.Id), Is.True);
                    Assert.That(session.Progress.HasAcquiredScenarioMonster(divine.Id), Is.False);
                    Assert.That(session.HasNodeEvent(map, challenge), Is.False);
                    Assert.That(session.TryEnterWorld(other) && session.TryEnterWorld(map), Is.True, session.LastError);
                    Assert.That(session.HasNodeEvent(map, challenge), Is.True, "Defeat leaves a later opportunity to capture.");
                    InvokeProgress(session.Progress, "Capture", divine.Id);
                    Assert.That(session.HasNodeEvent(map, challenge), Is.False, "An already acquired Divine does not offer duplicates.");
                }
                finally { Object.DestroyImmediate(other); Object.DestroyImmediate(divine); Object.DestroyImmediate(wild); }
            }
        }

        [Test]
        public void EmptyScenarioActorBindingPreservesExistingPassageState()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var ownerObject = new GameObject("Legacy owner");
            ownerObject.SetActive(false);
            try
            {
                map.Id = "legacy-spawn-binding-test";
                var passage = new MapNodeDefinition { Id = "passage", Trigger = NodeTrigger.Portal };
                map.Nodes = new[] { passage };
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", new WorldSession { ExplorationContent = false });
                Set(owner, "_currentMap", map);
                Assert.That(owner.TryGetPlatformerActorState(map.Id, passage.Id, out bool originalVisible,
                    out bool originalTrigger), Is.True);
                Assert.That(owner.TryGetPlatformerActorState(map.Id, passage.Id, string.Empty, out bool visible,
                    out bool needed), Is.True);
                Assert.That(visible, Is.EqualTo(originalVisible));
                Assert.That(needed, Is.EqualTo(originalTrigger));
            }
            finally { Object.DestroyImmediate(ownerObject); Object.DestroyImmediate(map); }
        }

        [Test]
        public void ScenarioGuidanceKeepsTheMainCursorAndNeverFallsBackToTheRetiredCampaign()
        {
            using (var fixture = new ScenarioFixture())
            {
                Assert.That(CampaignJournal.TryGetDestinationFor(fixture.Session, out string world, out string location), Is.True);
                Assert.That(world, Is.EqualTo(fixture.Map.Id));
                Assert.That(location, Is.EqualTo("main"));
                Assert.That(ExplorationGuidance.NextStep(fixture.Session, fixture.Map)?.Id, Is.EqualTo("main"));
                fixture.SetStatus(fixture.Main.Id, ScenarioQuestStatus.Completed, "done");
                Assert.That(CampaignJournal.TryGetDestinationFor(fixture.Session, out _, out _), Is.False);
                Assert.That(ExplorationGuidance.NextStep(fixture.Session, fixture.Map), Is.Null,
                    "An independent optional quest must not become the primary HUD objective.");
                Assert.That(ExplorationGuidance.ShouldReturnHome(fixture.Session, fixture.Map), Is.False);
            }
        }


        [Test]
        public void ScenarioChronicleShowsOnlyEarnedScenarioPages()
        {
            using (var fixture = new ScenarioFixture())
            {
                ScenarioEffects.TryApply(fixture.Session.Progress, new[] { AdventureFlags.Done("verdant-reach-star-1") }, null, null, out _);
                Assert.That(StoryChronicle.EntriesFor(fixture.Session), Is.Empty, "Old campaign flags cannot populate the new journal.");
                Assert.That(StoryChronicle.EmptyTextFor(fixture.Session), Does.Not.Contain("Lira"));
                fixture.SetStatus(fixture.Side.Id, ScenarioQuestStatus.Completed, "done");
                var entries = StoryChronicle.EntriesFor(fixture.Session);
                Assert.That(entries.Count, Is.EqualTo(1));
                Assert.That(entries[0].Title, Is.EqualTo(fixture.Side.Title));
                Assert.That(entries[0].Text, Is.EqualTo(fixture.Side.Summary));
                fixture.SetStatus(fixture.Main.Id, ScenarioQuestStatus.Failed, "done");
                entries = StoryChronicle.EntriesFor(fixture.Session);
                Assert.That(entries.Count, Is.EqualTo(2));
                Assert.That(entries[0].Text, Does.Contain("without completion"));
                Assert.That(StoryChronicle.RecapFor(fixture.Session), Does.Not.Contain("latest"),
                    "Definition order must not be described as the player's completion chronology.");
            }
        }

        [Test]
        public void PresentationSelectsOnePrimaryAndCleansItsTriggersWhenTheStageChanges()
        {
            using (var fixture = new ScenarioFixture())
            {
                var ownerObject = new GameObject("Scenario presentation fixture");
                ownerObject.SetActive(false);
                try
                {
                    var lower = Spawn("lower", ScenarioSpawnRole.PrimaryNpc, 1);
                    var selected = Spawn("selected", ScenarioSpawnRole.PrimaryNpc, 2);
                    var optional = Spawn("optional", ScenarioSpawnRole.OptionalNpc, 9);
                    foreach (var spawn in new[] { lower, selected, optional })
                    {
                        spawn.WorldId = fixture.Map.Id; spawn.StageId = "first"; spawn.Identity = spawn.Id;
                        spawn.QuestId = spawn == optional ? fixture.Side.Id : fixture.Main.Id;
                        spawn.LocationId = spawn == optional ? "side" : "main";
                    }
                    fixture.World.ScenarioSpawns = new[] { lower, selected, optional };
                    var owner = ownerObject.AddComponent<WorldMapScreen>();
                    Set(owner, "_session", fixture.Session); Set(owner, "_currentMap", fixture.Map);
                    var actors = new[] { Actor(ownerObject, lower), Actor(ownerObject, selected),
                        Actor(ownerObject, selected), Actor(ownerObject, optional) };
                    var presentation = ownerObject.AddComponent<PlatformerStoryPresentation>();
                    Set(presentation, "_owner", owner); Set(presentation, "_actors", actors);
                    Refresh(presentation);
                    Assert.That(actors[0].Visual.activeSelf, Is.False);
                    Assert.That(actors[1].Visual.activeSelf, Is.True);
                    Assert.That(actors[2].Visual.activeSelf, Is.False, "Duplicate scene bindings must not duplicate the primary NPC.");
                    Assert.That(actors[3].Visual.activeSelf, Is.True, "An optional quest keeps its independent actor.");
                    Assert.That(actors[2].Trigger.enabled, Is.False);
                    Assert.That(typeof(PlatformerStoryPoint).GetField("_scenarioSpawnId", BindingFlags.Instance | BindingFlags.NonPublic)
                        .GetValue(actors[1].Trigger.GetComponent<PlatformerStoryPoint>()), Is.EqualTo(selected.Id),
                        "The existing trigger must query the same spawn as its presentation.");

                    fixture.SetStatus(fixture.Main.Id, ScenarioQuestStatus.Active, "next");
                    typeof(WorldSession).GetProperty("Progress").SetValue(fixture.Session, (WorldProgress)InvokeProgress(fixture.Session.Progress, "Copy"));
                    Refresh(presentation);
                    for (int i = 0; i < 3; i++)
                    {
                        Assert.That(actors[i].Visual.activeSelf, Is.False);
                        Assert.That(actors[i].Trigger.enabled, Is.False, "Hidden prior-stage actors cannot intercept exploration.");
                    }
                    Assert.That(actors[3].Visual.activeSelf, Is.True);
                    Assert.That(actors[3].Trigger.enabled, Is.True);
                    Assert.That(owner.TryGetPlatformerActorState(fixture.Map.Id, "main", out bool unboundVisible, out bool unboundTrigger), Is.True);
                    Assert.That(unboundVisible, Is.False);
                    Assert.That(unboundTrigger, Is.False, "New mode must not reactivate an old actor lacking an explicit spawn binding.");
                }
                finally { Object.DestroyImmediate(ownerObject); }
            }
        }

        private sealed class ScenarioFixture : IDisposable
        {
            public readonly MapDefinition Map = ScriptableObject.CreateInstance<MapDefinition>();
            public readonly RealmWorldStory World = ScriptableObject.CreateInstance<RealmWorldStory>();
            public readonly RealmAdventureCatalog Catalog = ScriptableObject.CreateInstance<RealmAdventureCatalog>();
            public readonly WorldSession Session = new WorldSession();
            public readonly ScenarioQuestDefinition Main = Quest("main-quest", ScenarioQuestKind.Main, "main");
            public readonly ScenarioQuestDefinition Side = Quest("side-quest", ScenarioQuestKind.Side, "side");

            public ScenarioFixture()
            {
                Map.Id = World.WorldId = "verdant-reach";
                Map.Nodes = new[]
                {
                    new MapNodeDefinition { Id = "entry", NeighborNodeIds = new[] { "main", "side" } },
                    new MapNodeDefinition { Id = "main", NeighborNodeIds = new[] { "entry" } },
                    new MapNodeDefinition { Id = "side", NeighborNodeIds = new[] { "entry" } }
                };
                var hidden = Quest("hidden-quest", ScenarioQuestKind.Capture, "side");
                hidden.Enabled = false;
                World.Scenarios = new[] { Main, Side, hidden };
                Catalog.ScenariosEnabled = true;
                Set(Catalog, "_worldStories", new[] { World });
                Set(Session, "_adventureCatalog", Catalog);
                SetStatus(Main.Id, ScenarioQuestStatus.Active, "first");
                SetStatus(Side.Id, ScenarioQuestStatus.Active, "first");
                typeof(WorldProgress).GetProperty("MainScenarioId").SetValue(Session.Progress, Main.Id);
                typeof(WorldProgress).GetProperty("TrackedScenarioId").SetValue(Session.Progress, Side.Id);
            }

            public void SetStatus(string id, ScenarioQuestStatus status, string node) =>
                typeof(WorldProgress).GetMethod("SetScenarioProgress", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(Session.Progress, new object[] { id, status, node });

            public void Dispose() { Object.DestroyImmediate(Catalog); Object.DestroyImmediate(World); Object.DestroyImmediate(Map); }

            private static ScenarioQuestDefinition Quest(string id, ScenarioQuestKind kind, string location) => new ScenarioQuestDefinition
            {
                Id = id, WorldId = "verdant-reach", Title = id + " title", Summary = id + " summary", Enabled = true, Kind = kind,
                EntryNodeId = "first", Nodes = new[]
                {
                    new ScenarioNode { Id = "first", Objective = "Fixture objective", LocationId = location, Kind = ScenarioNodeKind.Talk,
                        Transitions = new[] { new ScenarioTransition { Id = "continue", ToNodeId = "next" } } },
                    new ScenarioNode { Id = "next", Objective = "Next fixture objective", LocationId = location, Kind = ScenarioNodeKind.Talk,
                        Transitions = new[] { new ScenarioTransition { Id = "finish", ToNodeId = "done" } } },
                    new ScenarioNode { Id = "done", Kind = ScenarioNodeKind.Complete }
                }
            };
        }

        private static PlatformerStoryPresentation.Actor Actor(GameObject owner, ScenarioSpawnDefinition spawn)
        {
            var visual = new GameObject(spawn.Id); visual.transform.SetParent(owner.transform);
            var trigger = visual.AddComponent<BoxCollider2D>();
            var point = visual.AddComponent<PlatformerStoryPoint>();
            Set(point, "_worldId", spawn.WorldId); Set(point, "_locationId", spawn.LocationId);
            return new PlatformerStoryPresentation.Actor { Visual = visual, Trigger = trigger,
                ScenarioSpawnId = spawn.Id, WorldId = spawn.WorldId, LocationId = spawn.LocationId };
        }

        private static void Refresh(PlatformerStoryPresentation presentation) =>
            typeof(PlatformerStoryPresentation).GetMethod("Refresh", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(presentation, Array.Empty<object>());

        private static void RecordEncounter(WorldProgress progress, string id, string occurrence, bool resolved, bool captured) =>
            InvokeProgress(progress, "RecordScenarioEncounter", id, occurrence, resolved, captured);

        private static WorldProgress RestoreScenarioProgress(WorldProgress progress)
        {
            object saved = InvokeProgress(progress, "ExportScenarios");
            var restored = new WorldProgress();
            InvokeProgress(restored, "InitializeScenarios", saved);
            return restored;
        }

        private static object InvokeProgress(WorldProgress progress, string method, params object[] arguments) =>
            typeof(WorldProgress).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(progress, arguments);

        private static ScenarioSpawnDefinition Spawn(string id, ScenarioSpawnRole role, int priority) =>
            new ScenarioSpawnDefinition { Id = id, Role = role, Priority = priority };

        private static ScenarioEncounterDefinition Encounter(ScenarioEncounterRespawnPolicy policy) =>
            new ScenarioEncounterDefinition { Id = "fixed-encounter", RespawnPolicy = policy };

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
