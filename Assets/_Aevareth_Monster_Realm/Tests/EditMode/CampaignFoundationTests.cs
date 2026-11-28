using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class CampaignFoundationTests
    {
        private string _directory, _path;
        private MapDefinition[] _worlds;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-campaign-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "world.json");
            _worlds = RealmAdventureCatalog.Load().Worlds;
            Assert.That(_worlds, Has.Length.EqualTo(25));
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_directory, true);

        [Test]
        public void EveryChapterRequiresAnAuthoritativeBossVictoryBeforeItsForwardPassage()
        {
            var session = Open();
            Assert.That(_worlds.Where(session.IsWorldUnlocked), Is.EqualTo(new[] { _worlds[0] }));
            Assert.That(session.TryEnterWorld(_worlds[0]), Is.True, session.LastError);
            var lead = ScriptableObject.CreateInstance<MonsterDefinition>();
            lead.Id = "campaign-fixture-lead";
            lead.DisplayName = "Campaign Lead";
            lead.MaxHp = 25000;
            lead.Attack = 5000;
            lead.Defence = 100;
            lead.SkillProgression = new[] { "grass-leaf-dart" };
            try
            {
                for (int index = 0; index < _worlds.Length - 1; index++)
                {
                    var current = _worlds[index];
                    var next = _worlds[index + 1];
                    var passage = current.Nodes.Single(node => node.Trigger == NodeTrigger.Portal && node.TargetWorldId == next.Id);
                    var boss = current.Nodes.Single(node => node.Id == current.GuardianChallengeNodeId);
                    Assert.That(session.IsWorldCompleted(current), Is.False, current.Id);
                    Assert.That(session.IsWorldUnlocked(next), Is.False, next.Id);
                    Assert.That(session.TryEnterWorld(next), Is.False, next.Id);
                    Assert.That(Invoke(session, "TryUsePortal", current, passage, next, true), Is.False, current.Id);
                    Assert.That(session.CompleteNode(current, boss), Is.False, current.Id);

                    Win(current, boss);
                    session = Open();
                    Assert.That(session.Progress.HasGameplayEncounterVictory(current.Id, boss.Id), Is.True, current.Id);
                    var objectives = RealmAdventureCatalog.Load().WorldStories.SingleOrDefault(story => story.WorldId == current.Id)
                        ?.GameplayObjectives.Where(objective => objective.Kind == GameplayObjectiveKind.Main).ToArray();
                    if (objectives?.Length > 0)
                    {
                        Assert.That(session.IsWorldCompleted(current), Is.False, current.Id + " also requires its gameplay objectives.");
                        Assert.That(Invoke(session, "TryUsePortal", current, passage, next, true), Is.False);
                        foreach (var objective in objectives)
                        foreach (var requirement in objective.Requirements.All)
                        {
                            if (requirement.Kind == ScenarioConditionKind.DefeatedEncounter)
                                Win(current, current.Nodes.Single(node => node.Id == requirement.Key));
                            else if (requirement.Kind == ScenarioConditionKind.DistinctWildEncountersAtLeast)
                            {
                                var wilds = current.Nodes.Where(node => node.Trigger == NodeTrigger.Wild && !node.RequiresCapture &&
                                    (node.StandaloneGameplay || node.StandaloneWildEncounter) && session.HasNodeEvent(current, node))
                                    .Take(requirement.Amount).ToArray();
                                Assert.That(wilds, Has.Length.EqualTo(requirement.Amount), current.Id);
                                foreach (var wild in wilds) Win(current, wild);
                            }
                            else Assert.Fail("The campaign simulation must exercise the authored requirement in " + current.Id + ": " + requirement.Kind);
                        }
                        session = Open();
                        Assert.That(objectives.All(objective => session.Progress.HasGameplayObjective(current.Id, objective.Id)), Is.True, current.Id);
                    }
                    Assert.That(session.IsWorldCompleted(current), Is.True, current.Id);
                    Assert.That(session.IsWorldUnlocked(next), Is.True, next.Id);
                    Assert.That(Invoke(session, "TryUsePortal", current, passage, next, true), Is.True,
                        current.Id + ": " + session.LastError);
                    Assert.That(session.Progress.CurrentMapId, Is.EqualTo(next.Id));
                }
            }
            finally { Object.DestroyImmediate(lead); }
            session = Open();
            Assert.That(session.CampaignCompleted, Is.True);
            Assert.That(session.IsWorldUnlocked(_worlds[24]), Is.True);
            Assert.That(session.IsWorldCompleted(_worlds[24]), Is.False);

            void Win(MapDefinition map, MapNodeDefinition node)
            {
                Reach(session, map, node);
                Assert.That(session.VisitNode(map, node.Id, 1), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
                Assert.That(session.ResolveEncounter(true, false), Is.False, map.Id);
                var battle = session.CreateBattle(lead.Id, new[] { lead }, 1);
                for (int turn = 0; turn < 10 && !battle.IsOver; turn++)
                    Assert.That(session.TryBattleAttack(battle), Is.True, map.Id + ": " + session.LastError);
                Assert.That(battle.IsOver && battle.Victory, Is.True, map.Id);
            }
        }

        [Test]
        public void LegacySaveKeepsVisitedWorldsAndOriginalCrossingsByStableId()
        {
            const string oldSave = "{\"version\":17,\"currentMapId\":\"twinfold-confluence\",\"coins\":127," +
                "\"completedNodes\":[\"verdant-reach/guardian\"],\"currentNodes\":[" +
                "{\"mapId\":\"tideglass-coast\",\"nodeId\":\"sigil-passage\"}," +
                "{\"mapId\":\"twinfold-confluence\",\"nodeId\":\"arrival\"}]}";
            File.WriteAllText(_path, oldSave);
            var session = Open();
            Assert.That(session.LastError, Is.Empty);
            Assert.That(session.Progress.CurrentMapId, Is.EqualTo(_worlds[21].Id));
            Assert.That(session.IsWorldUnlocked(_worlds[21]), Is.True);
            Assert.That(session.IsWorldCompleted(_worlds[0]), Is.True);
            Assert.That(session.IsWorldUnlocked(_worlds[2]), Is.True);
            Assert.That(session.IsWorldCompleted(_worlds[2]), Is.False, "A saved passage position is evidence of access.");
            Assert.That(session.Progress.CompletedNodes, Is.EqualTo(new[] { "verdant-reach/guardian" }));
            Assert.That(session.IsWorldUnlocked(_worlds[20]), Is.False);
            Assert.That(session.IsWorldUnlocked(_worlds[22]), Is.False);
            Assert.That(session.IsWorldUnlocked(_worlds[24]), Is.False);
            Assert.That(session.Progress.Endless, Is.Null);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(oldSave));
            Assert.That(session.Save(), Is.True, session.LastError);
            session = Open();
            Assert.That(session.IsWorldUnlocked(_worlds[21]), Is.True);
            Assert.That(session.Progress.GetCurrentNodeId(_worlds[2].Id), Is.EqualTo("sigil-passage"));
            Assert.That(session.Progress.Coins, Is.EqualTo(127));
            Assert.That(session.LoadedSaveVersion, Is.EqualTo(WorldSession.CurrentSaveVersion));
        }

        [Test]
        public void LegacyConcordVictoryAndEarlyScenarioGrantsCannotUnlockTheEndlessWorld()
        {
            string guardians = string.Join(",", PostgameRules.WorldIds.Select(id => "\"" + id + "/guardian\""));
            File.WriteAllText(_path, "{\"version\":17,\"completedNodes\":[" + guardians +
                "],\"scenarios\":{\"unlockedWorlds\":[\"eclipse-eternum\",\"aevareth-origin-realm\"]," +
                "\"completedWorlds\":[\"eclipse-eternum\"]}}");
            var session = Open();
            Assert.That(PostgameRules.LegacyAdventureComplete(session.Progress), Is.True);
            Assert.That(session.IsWorldUnlocked(_worlds[24]), Is.False);
            var scenarioCatalog = Object.Instantiate(RealmAdventureCatalog.Load());
            try
            {
                scenarioCatalog.ScenariosEnabled = true;
                typeof(WorldSession).GetField("_adventureCatalog", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(session, scenarioCatalog);
                Assert.That(session.IsWorldUnlocked(_worlds[23]), Is.False);
                Assert.That(session.IsWorldCompleted(_worlds[23]), Is.False);
                Assert.That(session.CampaignCompleted, Is.False);
                Assert.That(session.IsWorldUnlocked(_worlds[24]), Is.False);
            }
            finally { Object.DestroyImmediate(scenarioCatalog); }
        }

        [Test]
        public void HistoricalBossWinKeepsItsEvidenceWhenTheOldPassageWasNeverUsed()
        {
            const string world = "twinfold-confluence";
            const string boss = "guardian";
            const string saved = "{\"version\":22,\"currentMapId\":\"" + world +
                "\",\"coins\":73,\"completedNodes\":[\"" + world + "/" + boss +
                "\"],\"storyFlags\":[\"atlas-unlock-earned-" + world + "-" + boss + "\"]}";
            File.WriteAllText(_path, saved);
            var session = Open();
            Assert.That(session.Progress.HasGameplayEncounterVictory(world, boss), Is.True);
            Assert.That(session.Progress.CompletedNodes, Is.EqualTo(new[] { world + "/" + boss }));
            Assert.That(session.Progress.Coins, Is.EqualTo(73));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
            Assert.That(session.Save(), Is.True, session.LastError);
            Assert.That(Open().Progress.HasGameplayEncounterVictory(world, boss), Is.True);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AuthenticatedCompletionKeepsAccessAfterAnObjectiveRevision(bool bossVictory)
        {
            var map = _worlds[0];
            Assert.That(RealmAdventureCatalog.Load().WorldStories.Single(story => story.WorldId == map.Id)
                .GameplayObjectives.Any(objective => objective.Id == "verdant-hunt" && objective.Kind == GameplayObjectiveKind.Main), Is.True);
            string proof = bossVictory ? "[\"gameplay-proof/victory/verdant-reach/guardian\"]" : "[]";
            File.WriteAllText(_path, "{\"version\":24,\"currentMapId\":\"verdant-reach\",\"crystals\":20," +
                "\"completedNodes\":[\"verdant-reach/guardian\"],\"commerceClaims\":[\"world-complete:verdant-reach\"]," +
                "\"scenarios\":{\"achievements\":" + proof + "}}");
            var session = Open();
            Assert.That(session.LastError, Is.Empty);
            Assert.That(session.Progress.HasGameplayObjective(map.Id, "verdant-hunt"), Is.False);
            Assert.That(session.IsWorldCompleted(map), Is.EqualTo(bossVictory));
            Assert.That(session.IsWorldUnlocked(_worlds[1]), Is.EqualTo(bossVictory));
            Assert.That(session.Save(), Is.True, session.LastError);
            Assert.That(Open().Progress.Crystals, Is.EqualTo(20));
        }

        [Test]
        public void EndlessCheckpointRoundTripsAndBestDepthSurvivesAnotherRun()
        {
            var origin = _worlds[24];
            var session = Open();
            Assert.That(Invoke(session, "TrySaveEndlessCheckpoint", origin, 179, 15, "fire/bridge"), Is.False);
            string priorFinishes = string.Join(",", _worlds.Take(24).Select(map =>
                "\"" + map.Id + "/" + map.CampaignCompletionNodeId + "\""));
            File.WriteAllText(_path, "{\"version\":22,\"completedNodes\":[" + priorFinishes + "]}");
            session = Open();
            Assert.That(session.TryEnterWorld(origin), Is.True, session.LastError);
            Assert.That(Invoke(session, "TrySaveEndlessCheckpoint", origin, 179, 15, "fire/bridge"), Is.True, session.LastError);
            session = Open();
            Assert.That(session.Progress.Endless, Is.Not.Null, session.LastError);
            Assert.That(session.Progress.Endless.RunSeed, Is.EqualTo(179));
            Assert.That(session.Progress.Endless.Depth, Is.EqualTo(15));
            Assert.That(session.Progress.Endless.CheckpointId, Is.EqualTo("fire/bridge"));
            Assert.That(Invoke(session, "TrySaveEndlessCheckpoint", origin, 195, 3, "ice/landing"), Is.True, session.LastError);
            session = Open();
            Assert.That(session.Progress.Endless.RunSeed, Is.EqualTo(195));
            Assert.That(session.Progress.Endless.Depth, Is.EqualTo(3));
            Assert.That(session.Progress.Endless.BestDepth, Is.EqualTo(15));
            Assert.That(session.CampaignCompleted, Is.True);
            Assert.That(session.IsWorldCompleted(origin), Is.False);
            Assert.That(session.Progress.CompletedNodes, Has.Count.EqualTo(24));
            Assert.That(session.Progress.HasGameplayEncounterVictory(_worlds[23].Id, _worlds[23].GuardianChallengeNodeId), Is.False);
            Assert.That(Invoke(session, "TrySaveEndlessCheckpoint", origin, 0, 100, "bad"), Is.False);
            Assert.That(Open().Progress.Endless.BestDepth, Is.EqualTo(15));
        }

        [Test]
        public void InvalidEndlessSaveIsPreservedForRecovery()
        {
            string document = "{\"version\":" + WorldSession.CurrentSaveVersion +
                ",\"endless\":{\"runSeed\":17,\"depth\":8,\"bestDepth\":5,\"checkpointId\":\"bad\"}}";
            File.WriteAllText(_path, document);
            var session = Open();
            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.Save(), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(document));
        }

        [TestCase(22)]
        [TestCase(23)]
        public void ReachingTheAuthoredConvergenceMilestonePreservesTheCheckpointWithoutUnlockingTheNextWorld(int index)
        {
            WriteFinishes(index);
            var session = Open();
            var map = _worlds[index];
            Assert.That(session.TryEnterWorld(map), Is.True, session.LastError);
            var ownerObject = new GameObject("Convergence owner");
            ownerObject.SetActive(false);
            try
            {
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(WorldMapScreen).GetField("_session", fields).SetValue(owner, session);
                typeof(WorldMapScreen).GetField("_currentMap", fields).SetValue(owner, map);
                Assert.That(owner.TryEnterPlatformerLocation("arrival"), Is.True);
                Assert.That(session.IsWorldCompleted(map), Is.False, "Entering the world is not chapter completion.");
                Assert.That(session.HasNodeEvent(map, CompletionNode(map)), Is.False, "The exploration reset stays quiet.");
                Assert.That(owner.TryEnterPlatformerLocation(map.CampaignCompletionNodeId, null, out bool interaction), Is.True);
                Assert.That(interaction, Is.False);
                Assert.That(session.IsWorldCompleted(map), Is.False);
                Assert.That(Open().IsWorldUnlocked(_worlds[index + 1]), Is.False);
                Assert.That(Open().Progress.GetCurrentNodeId(map.Id), Is.EqualTo(map.CampaignCompletionNodeId));
                Assert.That(owner.TryEnterPlatformerLocation(map.CampaignCompletionNodeId), Is.True, "A restored milestone is safe to revisit.");
            }
            finally { Object.DestroyImmediate(ownerObject); }
        }

        [Test]
        public void EndlessGateCommitsDepthAndLandingTogetherAndPreservesThemWhenSavingFails()
        {
            WriteFinishes(24);
            var session = Open();
            var origin = _worlds[24];
            var gate = origin.Nodes.Single(node => node.Id == "convergence-gate");
            Assert.That(session.TryEnterWorld(origin), Is.True, session.LastError);
            Assert.That(session.TryUsePortal(origin, gate, origin), Is.False, "Only the authored platformer gate loops within a world.");
            Assert.That(Invoke(session, "TryUsePortal", origin, gate, origin, true), Is.True, session.LastError);
            session = Open();
            Assert.That(session.Progress.Endless.Depth, Is.EqualTo(1));
            Assert.That(session.Progress.Endless.RunSeed, Is.EqualTo(SkillLearning.Seed(735, origin.Id)));
            Assert.That(session.Progress.Endless.CheckpointId, Is.EqualTo("arrival"));
            Assert.That(session.Progress.GetCurrentNodeId(origin.Id), Is.EqualTo("arrival"));
            Assert.That(session.IsWorldCompleted(origin), Is.False);
            var ownerObject = new GameObject("Endless gate owner");
            ownerObject.SetActive(false);
            try
            {
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(WorldMapScreen).GetField("_session", fields).SetValue(owner, session);
                typeof(WorldMapScreen).GetField("_currentMap", fields).SetValue(owner, origin);
                typeof(WorldMapScreen).GetField("_maps", fields).SetValue(owner, _worlds);
                var serialized = new SerializedObject(owner);
                var courses = serialized.FindProperty("_courseScenes");
                courses.arraySize = 1;
                var course = courses.GetArrayElementAtIndex(0);
                course.FindPropertyRelative("Map").objectReferenceValue = origin;
                course.FindPropertyRelative("Template").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/_Aevareth_Monster_Realm/Prefabs/AevarethOriginRealmCourse.prefab").GetComponent<PlatformerAdventureView>();
                course.FindPropertyRelative("ScenePath").stringValue = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Aevareth Origin Realm.unity";
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var arguments = new object[] { origin.Id, gate.Id, null, null };
                Assert.That(typeof(WorldMapScreen).GetMethod("TryDescribePlatformerPassage", fields).Invoke(owner, arguments), Is.True);
                Assert.That(arguments[2], Is.EqualTo("Convergence 2"));
                Assert.That(arguments[3].ToString(), Is.EqualTo("Ready"));
            }
            finally { Object.DestroyImmediate(ownerObject); }
            string saved = File.ReadAllText(_path);
            var before = session.Progress;
            File.Delete(_path);
            Directory.CreateDirectory(_path);
            Assert.That(Invoke(session, "TryUsePortal", origin, gate, origin, true), Is.False);
            Assert.That(session.Progress, Is.SameAs(before));
            Assert.That(session.Progress.Endless.Depth, Is.EqualTo(1));
            Directory.Delete(_path);
            File.WriteAllText(_path, saved);
            Assert.That(Invoke(session, "TryUsePortal", origin, gate, origin, true), Is.True, session.LastError);
            session = Open();
            Assert.That(session.Progress.Endless.Depth, Is.EqualTo(2));
            Assert.That(session.Progress.Endless.BestDepth, Is.EqualTo(2));
            Assert.That(session.Progress.Endless.RunSeed, Is.EqualTo(before.Endless.RunSeed));
            Assert.That(session.TryEnterWorld(origin), Is.True, session.LastError);
            Assert.That(Open().Progress.Endless.Depth, Is.EqualTo(2), "Home or Atlas continuation does not advance a run.");
        }

        [Test]
        public void EndlessGateRejectsAnUnfinishedCampaignAndDepthOverflowWithoutChangingTheSave()
        {
            var origin = _worlds[24];
            var gate = origin.Nodes.Single(node => node.Id == "convergence-gate");
            File.WriteAllText(_path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"currentMapId\":\"" + origin.Id + "\"}");
            var session = Open();
            string saved = File.ReadAllText(_path);
            Assert.That(Invoke(session, "TryUsePortal", origin, gate, origin, true), Is.False);
            Assert.That(session.Progress.Endless, Is.Null);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
            WriteFinishes(24);
            session = Open();
            Assert.That(session.TryEnterWorld(origin), Is.True, session.LastError);
            Assert.That(Invoke(session, "TrySaveEndlessCheckpoint", origin, 91, int.MaxValue - 1, "arrival"), Is.True);
            Assert.That(Invoke(session, "TryUsePortal", origin, gate, origin, true), Is.True, session.LastError);
            Assert.That(session.Progress.Endless.Depth, Is.EqualTo(int.MaxValue));
            saved = File.ReadAllText(_path);
            Assert.That(Invoke(session, "TryUsePortal", origin, gate, origin, true), Is.False);
            Assert.That(session.Progress.Endless.BestDepth, Is.EqualTo(int.MaxValue));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
        }

        private void WriteFinishes(int count)
        {
            string finishes = string.Join(",", _worlds.Take(count).Select(map =>
                "\"" + map.Id + "/" + map.CampaignCompletionNodeId + "\""));
            File.WriteAllText(_path, "{\"version\":22,\"skillSeed\":735,\"completedNodes\":[" + finishes + "]}");
        }

        private WorldSession Open() => new WorldSession(_path) { ExplorationContent = false };

        private static MapNodeDefinition CompletionNode(MapDefinition map) => map.Nodes.Single(node => node.Id == map.CampaignCompletionNodeId);

        private static bool Invoke(WorldSession session, string method, params object[] args) =>
            (bool)typeof(WorldSession).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(session, args);

        private static void Reach(WorldSession session, MapDefinition map, MapNodeDefinition node)
        {
            Assert.That(session.TryBeginPlatformerTravel(map, node.Id), Is.True, session.LastError);
            Assert.That(session.ArriveAtNode(), Is.True, session.LastError);
        }
    }
}
