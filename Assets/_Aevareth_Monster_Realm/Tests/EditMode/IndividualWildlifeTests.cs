using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class IndividualWildlifeTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void TerminalIndividualKeepsItsSpeciesAndSingleOutcomeAcrossReentryAndDisk(bool capture)
        {
            string directory = Path.Combine(Path.GetTempPath(), "AevarethIndividualWildlife", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "world.json");
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var a = ScriptableObject.CreateInstance<MonsterDefinition>();
            var b = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                a.Id = "fern"; b.Id = "moss"; map.Id = "individual-test";
                var wild = new MapNodeDefinition { Id = "fern-pool", Trigger = NodeTrigger.Wild, AllowReplay = false, RewardCoins = 7 };
                var other = new MapNodeDefinition { Id = "other-pool", Trigger = NodeTrigger.Wild, AllowReplay = false };
                map.Nodes = new[] { wild, other }; map.EncounterPool = new[] { a, b };
                var session = new WorldSession(path);
                Assert.That(session.TryEnterWorld(map), Is.True, session.LastError);
                var original = session.GetWildPreview(map, wild, 10);
                Assert.That(session.VisitNode(map, wild.Id, 20), Is.EqualTo(NodeVisitResult.Battle));
                Assert.That(session.Encounter.Enemy, Is.SameAs(original));
                session.CancelEncounter();
                session = new WorldSession(path);
                Assert.That(session.VisitNode(map, wild.Id, 321), Is.EqualTo(NodeVisitResult.Battle));
                Assert.That(session.Encounter.Enemy, Is.SameAs(original));
                Assert.That(session.ResolveEncounter(true, capture), Is.True, session.LastError);
                Assert.That(session.ResolveEncounter(true, capture), Is.False);
                session = new WorldSession(path);
                Assert.That(session.TryEnterWorld(map), Is.True);
                Assert.That(session.Progress.GetIndividualOutcome(map.Id, wild.Id), Is.EqualTo(capture ? WildOutcome.Captured : WildOutcome.Defeated));
                Assert.That(session.HasNodeEvent(map, wild), Is.False);
                Assert.That(session.VisitNode(map, wild.Id, 234), Is.EqualTo(NodeVisitResult.Empty));
                Assert.That(session.HasNodeEvent(map, other), Is.True);
                Assert.That(session.Progress.Coins, Is.EqualTo(7));
                Assert.That(session.CompleteNode(map, other), Is.True, session.LastError);
                session = new WorldSession(path);
                Assert.That(session.Progress.GetIndividualOutcome(map.Id, other.Id), Is.EqualTo(WildOutcome.PreviouslyResolved),
                    "A legacy completed checkpoint can record an unknown historical outcome.");
                Assert.That(session.HasNodeEvent(map, other), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(a); Object.DestroyImmediate(b); Object.DestroyImmediate(map);
                if (File.Exists(path)) File.Delete(path);
                foreach (var backup in Directory.GetFiles(directory)) File.Delete(backup);
                Directory.Delete(directory);
            }
        }

        [TestCase(WildOutcome.PreviouslyResolved, true)]
        [TestCase(WildOutcome.Defeated, true)]
        [TestCase(WildOutcome.Captured, true)]
        [TestCase(WildOutcome.PreviouslyResolved, false)]
        public void ResolvedMeadowCreditsTheStoryInOrderWithoutAnotherEncounterOrReward(WildOutcome outcome, bool springDone)
        {
            const string region = "verdant-reach";
            const string root = "Assets/_Aevareth_Monster_Realm/Data/Adventure/";
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(root + "Maps/" + region + ".asset");
            var starter = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(root + "Monsters/leafkit.asset");
            var catalog = RealmAdventureCatalog.Load();
            var commerce = CommerceCatalog.Load();
            var team = new[] { starter };
            var meadow = map.Nodes.Single(n => n.Id == "wild-meadow");
            var spring = catalog.FindActivity(FallingStarStory.BeatId(region, 2));
            var directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "aevareth-meadow-" + Guid.NewGuid().ToString("N")));
            try
            {
                string path = Path.Combine(directory.FullName, "world.json");
                var flags = new System.Collections.Generic.List<string>
                {
                    "adventure-system-initialized", FallingStarStory.MigratedFlag, "local-investigations-introduced",
                    AdventureFlags.Done(FallingStarStory.BeatId(region, 1))
                };
                if (springDone) flags.Add(AdventureFlags.Done(spring.Id));
                if (outcome == WildOutcome.Captured) flags.Add("wild-captured/verdant-reach/wild-meadow");
                if (outcome == WildOutcome.Defeated) flags.Add("wild-defeated/verdant-reach/wild-meadow");
                File.WriteAllText(path, "{\"version\":12,\"coins\":123,\"currentMapId\":\"verdant-reach\"," +
                    "\"currentNodes\":[{\"mapId\":\"verdant-reach\",\"nodeId\":\"" + (springDone ? meadow.Id : spring.NodeId) + "\"}]," +
                    "\"completedNodes\":[\"verdant-reach/wild-meadow\"],\"storyFlags\":[\"" + string.Join("\",\"", flags) + "\"]}");
                WorldSession Load()
                {
                    var loaded = new WorldSession(path);
                    Assert.That(loaded.TryInitializeAdventure(catalog, commerce, starter.Id, team), Is.True, loaded.LastError);
                    return loaded;
                }
                var world = Load();
                Assert.That(world.IsAdventureComplete(meadow.AdventureId), Is.EqualTo(springDone));
                Assert.That(world.HasNodeEvent(map, meadow), Is.False);
                Assert.That(world.GetWildPreview(map, meadow, 10), Is.Null);
                if (!springDone)
                {
                    world.GetAdventureActivity(map, map.Nodes.Single(n => n.Id == spring.NodeId));
                    Assert.That(world.TryResolveAdventureActivity(catalog, spring.Id, FallingStarStory.ContinueChoice,
                        starter.Id, team, "restore-spring"), Is.True, world.LastError);
                }
                else Assert.That(world.VisitNode(map, meadow.Id, 10), Is.EqualTo(NodeVisitResult.Empty));

                world = Load();
                Assert.That(world.IsAdventureComplete(meadow.AdventureId), Is.True);
                Assert.That(world.Progress.HasStoryFlag(AdventureFlags.Choice(meadow.AdventureId, FallingStarStory.VictoryChoice)), Is.True);
                Assert.That(world.Progress.GetIndividualOutcome(region, meadow.Id), Is.EqualTo(outcome));
                Assert.That(world.Progress.CapturedMonsterIds, Is.Empty, "A previously released individual stays released.");
                Assert.That(world.Progress.Coins, Is.EqualTo(123 + (springDone ? 0 : spring.RewardCoins)));
                Assert.That(ExplorationGuidance.Destination(world, map)?.AdventureId, Is.EqualTo(FallingStarStory.BeatId(region, 4)));
            }
            finally { directory.Delete(true); }
        }

        [TestCaseSource(nameof(Worlds))]
        public void CourseBindsFiniteWildlifeReservePatrolAndRegionalFlight(string id)
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(root + "Data/Adventure/Maps/" + id + ".asset");
            var common = map.Nodes.Where(n => n.Trigger == NodeTrigger.Wild && !n.Legendary).ToArray();
            var reserve = common.Single(n => n.PracticeReserve);
            Assert.That(common.Count(n => n.IsFiniteWild), Is.EqualTo(common.Length - 1));
            Assert.That(reserve.AllowReplay, Is.True);
            var scene = EditorSceneManager.OpenPreviewScene(root + "Scenes/Platformer/" + map.DisplayName + ".unity");
            try
            {
                var course = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(p => p.Matches(id, reserve.Id));
                var sign = (GameObject)new SerializedObject(point).FindProperty("_practiceSign").objectReferenceValue;
                Assert.That(sign, Is.Not.Null); Assert.That(sign.activeSelf, Is.False);
                Assert.That(course.GetComponentsInChildren<PlatformerResidentPatrol>(true), Is.Not.Empty);
                var flights = course.GetComponentInChildren<PlatformerAmbientFlights>(true);
                Assert.That(flights, Is.Not.Null);
                var slots = new SerializedObject(flights).FindProperty("_flights");
                Assert.That(slots.arraySize, Is.InRange(2, 4));
                for (int i = 0; i < slots.arraySize; i++)
                {
                    var frames = slots.GetArrayElementAtIndex(i).FindPropertyRelative("Frames");
                    Assert.That(frames.arraySize, Is.EqualTo(4));
                    for (int j = 0; j < 4; j++) Assert.That(frames.GetArrayElementAtIndex(j).objectReferenceValue, Is.Not.Null);
                }
                if (id == "venomfen-marsh")
                    foreach (string slot in LocalAdventure.MarshEncounters)
                    {
                        Assert.That(course.SupportsLocation(id, slot), Is.True);
                        var node = map.Nodes.Single(n => n.Id == slot);
                        Assert.That(node.IsFiniteWild && node.HideUntilUnlocked, Is.True);
                        Assert.That(node.GrantedStoryFlag, Is.EqualTo(slot + "-cleared"));
                    }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static string[] Worlds => RealmAdventureContent.WorldIds;
    }
}
