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
