using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Empty exploration keeps its courses open while preserving each player's saved progress.</summary>
    public sealed class ExplorationContentResetTests
    {
        private const string Data = "Assets/_Aevareth_Monster_Realm/Data/Adventure/";
        private const string VerdantScene = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity";

        private static MapDefinition[] Maps() => PostgameRules.WorldIds
            .Select(id => AssetDatabase.LoadAssetAtPath<MapDefinition>(Data + "Maps/" + id + ".asset")).ToArray();

        [Test]
        public void WorldsOpenInStoryOrderAndNoLocationHoldsAnEventLockOrObjective()
        {
            var world = new WorldSession { ExplorationContent = false };
            foreach (var map in Maps())
            {
                Assert.That(map, Is.Not.Null);
                // A new journey opens the first chapter; each later one opens once its predecessor is reached.
                Assert.That(world.IsWorldUnlocked(map), Is.EqualTo(string.IsNullOrEmpty(map.RequiredWorldId)), map.Id);
                foreach (var node in map.Nodes)
                {
                    string key = map.Id + "/" + node.Id;
                    Assert.That(world.HasNodeEvent(map, node), Is.False, key);
                    Assert.That(world.GetAdventureActivity(map, node), Is.Null, key);
                    Assert.That(world.GetActiveStoryPhase(map, node), Is.Null, key);
                    Assert.That(world.IsUnlocked(map, node), Is.True, key);
                }
            }
            Assert.That(world.GetQuestObjective(), Is.Empty);
        }

        [Test]
        public void DisablingExplorationContentPreservesSavedStoryAndCheckpoints()
        {
            var starter = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Data + "Monsters/leafkit.asset");
            var directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "aevareth-reset-" + Guid.NewGuid().ToString("N")));
            try
            {
                string path = Path.Combine(directory.FullName, "world.json");
                string[] kept = { "adventure-system-initialized", AdventureFlags.Initialized, FallingStarStory.MigratedFlag,
                    "local-investigations-introduced", "sanctuary-first-rest" };
                string[] story = { AdventureFlags.Done("verdant-reach-star-1"), "wild-captured/verdant-reach/wild-meadow",
                    "atlas-unlock-seen-tideglass-coast", FallingStarStory.RestoredFlag };
                File.WriteAllText(path, "{\"version\":16,\"coins\":321,\"crystals\":7," +
                    "\"currentMapId\":\"emberfall-peaks\",\"currentNodes\":[{\"mapId\":\"emberfall-peaks\",\"nodeId\":\"shrine\"}]," +
                    "\"capturedMonsterIds\":[\"leafkit\"],\"completedNodes\":[\"verdant-reach/guardian\",\"emberfall-peaks/keeper\"]," +
                    "\"depletedWildNodes\":[\"emberfall-peaks/roaming-wild-1\"]," +
                    "\"storyFlags\":[\"" + string.Join("\",\"", kept.Concat(story)) + "\"]}");
                string original = File.ReadAllText(path);
                WorldProgress Load()
                {
                    var loaded = new WorldSession(path) { ExplorationContent = false };
                    Assert.That(loaded.TryInitializeAdventure(RealmAdventureCatalog.Load(), CommerceCatalog.Load(), starter.Id,
                        new[] { starter }), Is.True, loaded.LastError);
                    return loaded.Progress;
                }
                var progress = Load();
                Assert.That(progress.CompletedNodes, Is.EquivalentTo(new[] { "verdant-reach/guardian", "emberfall-peaks/keeper" }));
                Assert.That(progress.DepletedWildNodes, Is.EquivalentTo(new[] { "emberfall-peaks/roaming-wild-1" }));
                Assert.That(progress.StoryFlags, Is.EquivalentTo(kept.Concat(story)));
                Assert.That(progress.HasStoryFlag(WorldSession.ExplorationResetFlag), Is.False);
                Assert.That(progress.Coins, Is.EqualTo(321));
                Assert.That(progress.Crystals, Is.EqualTo(7));
                Assert.That(progress.CapturedMonsterIds, Does.Contain("leafkit"));
                Assert.That(progress.CurrentMapId, Is.EqualTo("emberfall-peaks"));
                Assert.That(progress.GetCurrentNodeId("emberfall-peaks"), Is.EqualTo("shrine"));
                Assert.That(Load().StoryFlags, Is.EquivalentTo(progress.StoryFlags), "Reloading empty exploration preserves the same story state.");
                Assert.That(File.ReadAllText(path), Is.EqualTo(original), "Disabling content must not rewrite a legacy save.");
            }
            finally { directory.Delete(true); }
        }

        [Test]
        public void ANewJourneyGoesStraightIntoTheFirstWorld()
        {
            var profile = new JourneyProfile("wanderer", "leafkit", "Aelia", 21, JourneyOnboardingStage.Introduction);
            Assert.That(profile.SkipFirstJourney().OnboardingStage, Is.EqualTo(JourneyOnboardingStage.Complete));
            Assert.That(profile.SkipFirstJourney().ShouldOfferHomeTutorial, Is.True, "The Home tutorial is still owed.");
            Assert.Throws<InvalidOperationException>(() => new JourneyProfile("wanderer").SkipFirstJourney());
        }

        [Test]
        public void SavedCoursesKeepOnlyTerrainSceneryPassagesTheirEntriesAndThePlayer()
        {
            var passages = ExplorationContentReset.PassageLocations();
            var kept = ExplorationContentReset.KeptLocations();
            var entries = new HashSet<string>();
            var prefabs = ExplorationContentReset.CoursePrefabs().Where(path => PlatformerCourseAudit.CoursePrefabs.Take(10).Contains(Path.GetFileName(path))).ToArray();
            Assert.That(prefabs, Has.Length.EqualTo(10));
            foreach (string path in prefabs)
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                try { AssertEmpty(root.GetComponent<PlatformerAdventureView>(), passages, kept, entries, path); }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            var scene = EditorSceneManager.OpenScene(VerdantScene, OpenSceneMode.Additive);
            try
            {
                var views = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).ToArray();
                Assert.That(views, Has.Length.EqualTo(1));
                AssertEmpty(views[0], passages, kept, entries, VerdantScene);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
            foreach (var map in Maps())
                Assert.That(entries, Does.Contain(map.Id + "/" + map.Nodes.First(node => !string.IsNullOrWhiteSpace(node.Id)).Id),
                    map.Id + " keeps the trigger and checkpoint where it starts.");
        }

        private static void AssertEmpty(PlatformerAdventureView view, HashSet<string> passages, HashSet<string> kept,
            HashSet<string> entries, string source)
        {
            Assert.That(view, Is.Not.Null, source);
            foreach (var type in ExplorationContentReset.ContentComponents)
                Assert.That(view.GetComponentsInChildren(type, true), Is.Empty, source + " still has a " + type.Name);
            foreach (string group in ExplorationContentReset.StoryGroups)
                Assert.That(view.transform.Find(group), Is.Null, source + " still has " + group);
            var presentation = view.GetComponent<PlatformerStoryPresentation>();
            var actors = presentation != null ? new SerializedObject(presentation).FindProperty("_actors") : null;
            for (int i = 0; i < (actors?.arraySize ?? 0); i++)
            {
                var actor = actors.GetArrayElementAtIndex(i);
                string world = actor.FindPropertyRelative("WorldId").stringValue, location = actor.FindPropertyRelative("LocationId").stringValue;
                Assert.That(ExplorationContentReset.IsPassage(passages, world, location) ||
                    ExplorationContentReset.IsPassage(passages, world, actor.FindPropertyRelative("AlternativeLocationId").stringValue),
                    source + " keeps a character at " + location);
                Assert.That(actor.FindPropertyRelative("Visual").objectReferenceValue, Is.Not.Null, source + " keeps its passage art at " + location);
            }
            foreach (var point in view.GetComponentsInChildren<PlatformerStoryPoint>(true))
            {
                Assert.That(ExplorationContentReset.IsKeptPoint(kept, point), source + " keeps the story trigger " + point.name);
                var fields = new SerializedObject(point);
                if (fields.FindProperty("_checkpoint").objectReferenceValue != null)
                    entries.Add(fields.FindProperty("_worldId").stringValue + "/" + fields.FindProperty("_locationId").stringValue);
            }
            Assert.That(view.GetComponentsInChildren<PlatformerAvatar>(true), Has.Length.EqualTo(1), source + " keeps its chibi.");
            Assert.That(view.GetComponentsInChildren<PlatformerParallax>(true), Is.Not.Empty, source + " keeps its scenery.");
        }
    }
}
