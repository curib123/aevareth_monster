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
                    new PlatformerStoryPresentation.Actor { Visual = secondVisual, Trigger = secondTrigger, WorldId = map.Id, LocationId = second.Id, Identity = "Lira, Grove Keeper" }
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

        [Test]
        public void ResidentCrossfadeShowsOneBodyAndGivesVisibleQuestActorPriority()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var ownerObject = new GameObject("Owner");
            var course = new GameObject("Course");
            var texture = new Texture2D(16, 16);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, 16f, 16f), Vector2.one * .5f, 16f, 0, SpriteMeshType.FullRect);
            ownerObject.SetActive(false);
            try
            {
                map.Id = "resident-visibility-test";
                var node = new MapNodeDefinition { Id = "quest-actor", Trigger = NodeTrigger.Npc };
                map.Nodes = new[] { node };
                var session = new WorldSession();
                session.SelectMap(map);
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", session);
                Set(owner, "_currentMap", map);

                var camera = new GameObject("Camera").AddComponent<Camera>();
                camera.transform.SetParent(course.transform);
                camera.transform.position = Vector3.back * 10f;
                camera.orthographic = true;
                camera.orthographicSize = 5f;
                camera.aspect = 1f;

                SpriteRenderer CreateArtwork(string name, Transform parent, float x)
                {
                    var artwork = new GameObject(name).AddComponent<SpriteRenderer>();
                    artwork.transform.SetParent(parent);
                    artwork.transform.localPosition = Vector3.right * x;
                    artwork.sprite = sprite;
                    return artwork;
                }

                var actor = CreateArtwork("Quest actor", course.transform, 30f);
                var trigger = actor.gameObject.AddComponent<BoxCollider2D>();
                var working = CreateArtwork("Working resident", course.transform, -2f);
                var restored = CreateArtwork("Restored resident", course.transform, 2f);
                var tools = CreateArtwork("Work tools", restored.transform, 0f);
                var neighbor = CreateArtwork("Other resident", course.transform, -3f);
                working.color = new Color(1f, 1f, 1f, .6f);
                restored.color = tools.color = new Color(1f, 1f, 1f, .4f);

                var presenter = course.AddComponent<PlatformerStoryPresentation>();
                Set(presenter, "_owner", owner);
                Set(presenter, "_residentCamera", camera);
                Set(presenter, "_actors", new[] { new PlatformerStoryPresentation.Actor
                {
                    Visual = actor.gameObject, Trigger = trigger, WorldId = map.Id, LocationId = node.Id, Identity = "LIRA"
                } });
                var register = typeof(PlatformerStoryPresentation).GetMethod("RegisterResidentVisual",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                register.Invoke(presenter, new object[] { "Lira, Grove Keeper", working.transform, working });
                register.Invoke(presenter, new object[] { "lira", restored.transform, restored });
                register.Invoke(presenter, new object[] { "lira", restored.transform, tools });
                register.Invoke(presenter, new object[] { "Neighbor", neighbor.transform, neighbor });
                Invoke(presenter, "OnEnable");

                Invoke(presenter, "RefreshResidentVisibility");
                Assert.That(working.forceRenderingOff, Is.False);
                Assert.That(restored.forceRenderingOff && tools.forceRenderingOff, Is.True);
                Assert.That(neighbor.forceRenderingOff, Is.False, "Different residents can share the same artwork.");

                working.color = new Color(1f, 1f, 1f, .3f);
                restored.color = tools.color = new Color(1f, 1f, 1f, .7f);
                Invoke(presenter, "RefreshResidentVisibility");
                Assert.That(working.forceRenderingOff, Is.True, "Only the more visible stage body is drawn during the handoff.");
                Assert.That(restored.forceRenderingOff || tools.forceRenderingOff, Is.False);

                actor.transform.position = Vector3.right * 5.25f;
                Invoke(presenter, "RefreshResidentVisibility");
                Assert.That(actor.forceRenderingOff, Is.False);
                Assert.That(working.forceRenderingOff && restored.forceRenderingOff && tools.forceRenderingOff, Is.True,
                    "A quest actor's sprite can enter the view before its pivot.");
                Assert.That(working.enabled && restored.enabled && tools.enabled, Is.True, "Stage animation still owns renderer enablement.");
                Assert.That(trigger.enabled, Is.True);
                Assert.That(presenter.TryGetVisibleBounds(map.Id, node.Id, out _), Is.True, "The quest marker still tracks the actor.");

                actor.transform.position = Vector3.right * 30f;
                working.gameObject.SetActive(false);
                Invoke(presenter, "RefreshResidentVisibility");
                Assert.That(restored.forceRenderingOff || tools.forceRenderingOff, Is.False);
                Assert.That(trigger.enabled, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(course);
                Object.DestroyImmediate(ownerObject);
                Object.DestroyImmediate(map);
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
            }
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
            var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity", OpenSceneMode.Additive);
            try
            {
                var course = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var type = typeof(WorldMapScreen).Assembly.GetType("Aevareth.UI.PlatformerStoryPresentation");
                Assert.That(type, Is.Not.Null, "Characters and wild creatures need saved progress-aware presentation bindings.");
                var presenter = course.GetComponent(type);
                Assert.That(presenter, Is.Not.Null);
                var fields = new SerializedObject(presenter);
                Assert.That(fields.FindProperty("_owner").objectReferenceValue, Is.Null, "The loaded course binds the current owner at runtime.");
                Assert.That(fields.FindProperty("_player").objectReferenceValue,
                    Is.EqualTo(course.GetComponentInChildren<PlatformerMotor>(true).transform));
                var actors = fields.FindProperty("_actors");
                var map = RealmAdventureCatalog.Load().Worlds.Single(item => item.Id == "verdant-reach");
                var locations = Enumerable.Range(0, actors.arraySize).Select(index => actors.GetArrayElementAtIndex(index)
                    .FindPropertyRelative("LocationId").stringValue);
                Assert.That(locations, Is.EquivalentTo(map.Nodes.Where(node => !node.IsRetired && (node.StandaloneGameplay ||
                    node.StandaloneWildEncounter || node.PostgameGameplay || node.Id == map.GuardianChallengeNodeId ||
                    node.Trigger == NodeTrigger.Portal)).Select(node => node.Id)));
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
