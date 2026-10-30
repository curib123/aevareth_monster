using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerStoryPresentationTests
    {
        [Test]
        public void CompletedCharacterAndTriggerHideButANewPhaseCanBringThemBack()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var ownerObject = new GameObject("Owner");
            var course = new GameObject("Course");
            ownerObject.SetActive(false);
            course.SetActive(false);
            try
            {
                map.Id = "actor-test";
                var first = new MapNodeDefinition { Id = "first", Trigger = NodeTrigger.Npc };
                var second = new MapNodeDefinition { Id = "second", Trigger = NodeTrigger.Npc };
                map.Nodes = new[] { first, second };
                var session = new WorldSession();
                session.SelectMap(map);
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", session);
                Set(owner, "_currentMap", map);
                var player = new GameObject("Player").transform;
                player.SetParent(course.transform);
                var firstVisual = new GameObject("First"); firstVisual.transform.SetParent(course.transform);
                var secondVisual = new GameObject("Second"); secondVisual.transform.SetParent(course.transform);
                secondVisual.transform.localPosition = Vector3.right * 20f;
                var firstTrigger = new GameObject("First trigger").AddComponent<BoxCollider2D>(); firstTrigger.transform.SetParent(course.transform);
                var secondTrigger = new GameObject("Second trigger").AddComponent<BoxCollider2D>(); secondTrigger.transform.SetParent(course.transform);
                var presenter = course.AddComponent<PlatformerStoryPresentation>();
                Set(presenter, "_owner", owner);
                Set(presenter, "_player", player);
                Set(presenter, "_actors", new[] {
                    new PlatformerStoryPresentation.Actor { Visual = firstVisual, Trigger = firstTrigger, WorldId = map.Id, LocationId = first.Id, Identity = "lira" },
                    new PlatformerStoryPresentation.Actor { Visual = secondVisual, Trigger = secondTrigger, WorldId = map.Id, LocationId = second.Id, Identity = "lira" }
                });
                Invoke(presenter, "OnEnable");
                Assert.That(firstVisual.activeSelf, Is.True);
                Assert.That(secondVisual.activeSelf, Is.False, "Only the nearest available copy of a character is shown.");
                player.position = Vector3.right * 20f;
                Invoke(presenter, "LateUpdate");
                Assert.That(firstVisual.activeSelf, Is.False);
                Assert.That(secondVisual.activeSelf, Is.True);
                player.position = Vector3.zero;

                Assert.That(session.CompleteNode(map, first), Is.True);
                Invoke(presenter, "LateUpdate");
                Assert.That(firstVisual.activeSelf, Is.False);
                Assert.That(firstTrigger.enabled, Is.False);
                Assert.That(secondVisual.activeSelf, Is.True);

                first.StoryPhases = new[] { new NodeStoryPhase { Id = "later", GrantedStoryFlag = "later-done" } };
                session.SelectMap(map);
                Invoke(presenter, "LateUpdate");
                Assert.That(firstVisual.activeSelf, Is.True);
                Assert.That(firstTrigger.enabled, Is.True);
                Assert.That(secondVisual.activeSelf, Is.False);
            }
            finally { Object.DestroyImmediate(course); Object.DestroyImmediate(ownerObject); Object.DestroyImmediate(map); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ResolvedWildCreatureHidesUntilItsHabitatIsRevisited(bool capture)
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            var ownerObject = new GameObject("Owner");
            var course = new GameObject("Course");
            ownerObject.SetActive(false);
            course.SetActive(false);
            try
            {
                monster.Id = "actor-wild";
                map.Id = "wild-actor-test";
                var wild = new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild, WildPool = new[] { monster } };
                var path = new MapNodeDefinition { Id = "path", Trigger = NodeTrigger.None };
                map.Nodes = new[] { wild, path };
                var session = new WorldSession();
                session.SelectMap(map);
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", session); Set(owner, "_currentMap", map);
                var visual = new GameObject("Wild creature"); visual.transform.SetParent(course.transform);
                var trigger = new GameObject("Wild trigger").AddComponent<BoxCollider2D>(); trigger.transform.SetParent(course.transform);
                var presenter = course.AddComponent<PlatformerStoryPresentation>();
                Set(presenter, "_owner", owner);
                Set(presenter, "_actors", new[] { new PlatformerStoryPresentation.Actor {
                    Visual = visual, Trigger = trigger, WorldId = map.Id, LocationId = wild.Id } });
                Invoke(presenter, "OnEnable");
                Assert.That(visual.activeSelf, Is.True);
                Assert.That(session.VisitNode(map, wild.Id, 2), Is.EqualTo(NodeVisitResult.Battle));
                Assert.That(session.ResolveEncounter(true, capture), Is.True, session.LastError);
                Invoke(presenter, "LateUpdate");
                Assert.That(visual.activeSelf, Is.False);
                Assert.That(trigger.enabled, Is.True, "The habitat trigger is needed for a later encounter.");
                Assert.That(session.TryBeginPlatformerTravel(map, path.Id), Is.True);
                Assert.That(session.ArriveAtNode(), Is.True);
                Invoke(presenter, "LateUpdate");
                Assert.That(visual.activeSelf, Is.True);
            }
            finally { Object.DestroyImmediate(course); Object.DestroyImmediate(ownerObject); Object.DestroyImmediate(monster); Object.DestroyImmediate(map); }
        }

        [Test]
        public void SavedWorldSceneBindsStoryCharactersAndEncounterCreatures()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity", OpenSceneMode.Additive);
            try
            {
                var course = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var type = typeof(WorldMapScreen).Assembly.GetType("Aevareth.UI.PlatformerStoryPresentation");
                Assert.That(type, Is.Not.Null, "Characters and wild creatures need saved progress-aware presentation bindings.");
                var presenter = course.GetComponent(type);
                Assert.That(presenter, Is.Not.Null);
                var fields = new SerializedObject(presenter);
                var owner = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                Assert.That(fields.FindProperty("_owner").objectReferenceValue, Is.EqualTo(owner));
                Assert.That(fields.FindProperty("_player").objectReferenceValue,
                    Is.EqualTo(course.GetComponentInChildren<PlatformerMotor>(true).transform));
                var actors = fields.FindProperty("_actors");
                Assert.That(actors.arraySize, Is.GreaterThanOrEqualTo(20));
                for (int i = 0; i < actors.arraySize; i++)
                {
                    var actor = actors.GetArrayElementAtIndex(i);
                    Assert.That(actor.FindPropertyRelative("Visual").objectReferenceValue, Is.Not.Null, "visual " + i);
                    Assert.That(actor.FindPropertyRelative("Trigger").objectReferenceValue, Is.Not.Null, "trigger " + i);
                    var trigger = actor.FindPropertyRelative("Trigger").objectReferenceValue as Collider2D;
                    var point = trigger.GetComponent<PlatformerStoryPoint>();
                    string world = actor.FindPropertyRelative("WorldId").stringValue;
                    string location = actor.FindPropertyRelative("LocationId").stringValue;
                    Assert.That(point, Is.Not.Null, "story point " + i);
                    Assert.That(point.Matches(world, location), Is.True, "location " + i);
                    string alternate = actor.FindPropertyRelative("AlternativeLocationId").stringValue;
                    if (!string.IsNullOrEmpty(alternate)) Assert.That(point.Matches(world, alternate), Is.True, "alternative " + i);
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        private static void Invoke(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    }
}
