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
    public sealed class PlatformerWorldSceneBindingTests
    {
        private const string AtlasPath = "Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity";
        private static readonly string[] WorldIds = RealmAdventureContent.WorldIds;
        private static readonly string[] GeneratedWorldIds = RealmAdventureContent.WorldIds.Skip(1).ToArray();

        [TestCaseSource(nameof(WorldIds))]
        public void EveryWorldHasACompleteAuthoredPlatformerSceneAndRestorableCheckpoints(string worldId)
        {
            var atlas = EditorSceneManager.OpenPreviewScene(AtlasPath);
            try
            {
                var owner = atlas.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var entry = CourseEntry(owner, worldId);
                var map = (MapDefinition)entry.FindPropertyRelative("Map").objectReferenceValue;
                var template = (PlatformerAdventureView)entry.FindPropertyRelative("Template").objectReferenceValue;
                string path = entry.FindPropertyRelative("ScenePath").stringValue;
                Assert.That(template, Is.Not.Null, worldId);
                Assert.That(EditorUtility.IsPersistent(template), Is.True, worldId + " needs a saved template asset.");
                Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(path), Is.Not.Null, path);
                Assert.That(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == path), Is.True, path);
                var scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    var view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                    Assert.That(view.CourseCamera, Is.Not.Null, path);
                    var fields = new SerializedObject(view);
                    Assert.That(fields.FindProperty("_placeholderWorldId").stringValue, Is.Empty, path);
                    Assert.That(fields.FindProperty("_placeholderEntryId").stringValue, Is.Empty, path);
                    Assert.That(fields.FindProperty("_worldsButton").objectReferenceValue, Is.Not.Null, path);
                    Assert.That(view.GetComponentInChildren<AevarethSafeArea>(true), Is.Not.Null, path);
                    var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
                    Assert.That(points, Is.Not.Empty, path + " must contain its own story triggers.");
                    foreach (var node in map.Nodes)
                    {
                        string context = worldId + "/" + node.Id;
                        // Verdant owns its story presenter and additive discoveries in the saved scene.
                        // Generated worlds own the same content in their registered course prefab.
                        if (worldId != "verdant-reach")
                            Assert.That(template.SupportsLocation(worldId, node.Id), Is.True, context + " is absent from the saved template.");
                        Assert.That(view.SupportsLocation(worldId, node.Id), Is.True, context + " is absent from the saved scene.");
                        var matching = points.Where(point => point.Matches(worldId, node.Id)).ToArray();
                        Assert.That(matching.Length, Is.EqualTo(1), context + " needs one unambiguous checkpoint.");
                        var point = matching.Single();
                        var pointFields = new SerializedObject(point);
                        var checkpoint = pointFields.FindProperty("_checkpoint").objectReferenceValue as Transform;
                        var player = pointFields.FindProperty("_player").objectReferenceValue as Rigidbody2D;
                        Assert.That(checkpoint, Is.Not.Null, context);
                        Assert.That(player, Is.Not.Null, context);
                        Assert.That(player.transform.IsChildOf(view.transform), Is.True, context + " must bind its own course player.");
                        Assert.That(pointFields.FindProperty("_respawn").objectReferenceValue, Is.Not.Null, context);
                        Assert.That(point.GetComponent<BoxCollider2D>().isTrigger, Is.True, context);
                        Assert.That(point.RestoreCheckpoint(), Is.True, context);
                        Assert.That(player.position, Is.EqualTo((Vector2)checkpoint.position), context);
                    }
                    Assert.That(view.SupportsLocation(worldId, "future-unauthored-checkpoint"), Is.False, path);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            finally { EditorSceneManager.ClosePreviewScene(atlas); }
        }

        [TestCaseSource(nameof(GeneratedWorldIds))]
        public void GeneratedSceneryCoversThePortraitCameraAfterFarCheckpointBattleReturn(string worldId)
        {
            var atlas = EditorSceneManager.OpenPreviewScene(AtlasPath);
            try
            {
                var owner = atlas.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                string path = CourseEntry(owner, worldId).FindPropertyRelative("ScenePath").stringValue;
                var scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    var course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                    course.gameObject.SetActive(true);
                    var camera = course.CourseCamera;
                    var follow = camera.GetComponent<PlatformerCamera>();
                    const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                    camera.aspect = 480f / 900f;
                    typeof(PlatformerCamera).GetField("_camera", flags).SetValue(follow, camera);
                    follow.SnapToTarget();
                    var scenery = course.GetComponentsInChildren<SpriteRenderer>(true).Where(renderer => renderer.name == "World Distant Scenery" ||
                        renderer.transform.parent != null && renderer.transform.parent.name == "Far Parallax").ToArray();
                    Assert.That(scenery, Is.Not.Empty, worldId + " must have its saved far scenery.");
                    foreach (var tile in scenery)
                        Assert.That(tile.gameObject.scene, Is.EqualTo(scene), worldId + " must bind scenery in its own saved scene.");
                    var parallax = course.GetComponent<PlatformerParallax>();
                    var parallaxFields = new SerializedObject(parallax);
                    Assert.That(parallaxFields.FindProperty("_camera").objectReferenceValue, Is.SameAs(camera.transform), worldId);
                    var layers = parallaxFields.FindProperty("_layers");
                    for (int i = 0; i < layers.arraySize; i++)
                    {
                        var layer = layers.GetArrayElementAtIndex(i).FindPropertyRelative("Transform").objectReferenceValue as Transform;
                        Assert.That(layer, Is.Not.Null, worldId);
                        Assert.That(layer.gameObject.scene, Is.EqualTo(scene), worldId + " must retain scene-owned layer references.");
                        Assert.That(layer.IsChildOf(course.transform), Is.True, worldId);
                    }
                    typeof(PlatformerParallax).GetMethod("OnEnable", flags).Invoke(parallax, null);
                    float startX = camera.transform.position.x;
                    var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).OrderBy(item => item.transform.position.x).Last();
                    Assert.That(point.RestoreCheckpoint(), Is.True, worldId);
                    var player = new SerializedObject(point).FindProperty("_player").objectReferenceValue as Rigidbody2D;
                    Assert.That(player, Is.Not.Null, worldId);
                    Assert.That(player.gameObject.scene, Is.EqualTo(scene), worldId);
                    typeof(PlatformerAdventureView).GetMethod("RestoreBattlePosition", flags).Invoke(course, new object[] { player.position });
                    typeof(PlatformerParallax).GetMethod("LateUpdate", flags).Invoke(parallax, null);
                    Assert.That(camera.transform.position.x - startX, Is.GreaterThan(50f), worldId + " must exercise a distant saved checkpoint.");
                    float halfHeight = camera.orthographicSize, halfWidth = halfHeight * camera.aspect;
                    var bounds = scenery[0].bounds;
                    foreach (var tile in scenery.Skip(1)) bounds.Encapsulate(tile.bounds);
                    Assert.That(bounds.min.x, Is.LessThanOrEqualTo(camera.transform.position.x - halfWidth + .01f), worldId + " background misses the left edge.");
                    Assert.That(bounds.max.x, Is.GreaterThanOrEqualTo(camera.transform.position.x + halfWidth - .01f), worldId + " background misses the right edge.");
                    Assert.That(bounds.min.y, Is.LessThanOrEqualTo(camera.transform.position.y - halfHeight + .01f), worldId + " background misses the lower edge.");
                    Assert.That(bounds.max.y, Is.GreaterThanOrEqualTo(camera.transform.position.y + halfHeight - .01f), worldId + " background misses the upper edge.");
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            finally { EditorSceneManager.ClosePreviewScene(atlas); }
        }

        [Test]
        public void ReturnPositionUsesTheMotorsAuthoredRigidbody()
        {
            var motorObject = new GameObject("Motor", typeof(Rigidbody2D), typeof(PlatformerMotor));
            var bodyObject = new GameObject("Authored Body", typeof(Rigidbody2D));
            var controlsObject = new GameObject("Controls", typeof(PlatformerTouchControls));
            try
            {
                var motor = motorObject.GetComponent<PlatformerMotor>();
                var controls = controlsObject.GetComponent<PlatformerTouchControls>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(PlatformerMotor).GetField("_body", flags).SetValue(motor, bodyObject.GetComponent<Rigidbody2D>());
                typeof(PlatformerTouchControls).GetField("_motor", flags).SetValue(controls, motor);
                Assert.That(typeof(PlatformerTouchControls).GetProperty("PlayerBody", flags).GetValue(controls),
                    Is.SameAs(bodyObject.GetComponent<Rigidbody2D>()));
            }
            finally
            {
                Object.DestroyImmediate(controlsObject); Object.DestroyImmediate(motorObject); Object.DestroyImmediate(bodyObject);
            }
        }

        [Test]
        public void SavedWorldSceneHasNoRetiredTopDownAdventure()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity");
            try
            {
                var legacy = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                    .Where(owner => owner != null && new[] { "AdventureFieldView", "AdventureFieldCamera", "FieldNodeView", "FieldNodeButton", "MapNodeView", "MapScrollInput" }.Contains(owner.GetType().Name))
                    .Select(owner => owner.GetType().Name + "/" + owner.name).ToArray();
                Assert.That(legacy, Is.Empty, string.Join("\n", legacy));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void SavedWorldSceneUsesTheSharedDialogueWithoutTheLegacyEncounterOverlay()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity");
            try
            {
                var roots = scene.GetRootGameObjects();
                var owner = roots.SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var dialogue = new SerializedObject(owner).FindProperty("_storyDialogue").objectReferenceValue as StoryDialogueView;
                Assert.That(dialogue, Is.Not.Null, "The saved map must bind its existing conversation panel.");
                Assert.That(roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                    .Where(item => item.name == "Encounter Overlay"), Is.Empty);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void AtlasAvailabilityRequiresAnAuthoredSavedCheckpoint()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity");
            var unsupported = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                var owner = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var available = typeof(WorldMapScreen).GetMethod("CanEnterPlatformerWorld");
                Assert.That(available, Is.Not.Null, "Atlas entry needs a content-availability check before committing world travel.");
                var maps = new SerializedObject(owner).FindProperty("_maps");
                for (int i = 0; i < maps.arraySize; i++)
                {
                    var map = (MapDefinition)maps.GetArrayElementAtIndex(i).objectReferenceValue;
                    Assert.That(available.Invoke(owner, new object[] { map }), Is.True, map.Id);
                }
                unsupported.Id = "verdant-reach";
                unsupported.Nodes = new[] { new MapNodeDefinition { Id = "future-unauthored-checkpoint" } };
                var session = new WorldSession();
                session.SelectMap(unsupported);
                typeof(WorldMapScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, session);
                Assert.That(available.Invoke(owner, new object[] { unsupported }), Is.False, "An unsupported checkpoint must remain saved, rather than teleporting to the entry.");
                Assert.That(session.Progress.CurrentMapId, Is.EqualTo(unsupported.Id));
                Assert.That(session.GetCurrentNode(unsupported).Id, Is.EqualTo("future-unauthored-checkpoint"));
                string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "aevareth-unsupported-" + System.Guid.NewGuid().ToString("N") + ".json");
                const string document = "{\"version\":13,\"currentMapId\":\"verdant-reach\",\"currentNodes\":[{\"mapId\":\"verdant-reach\",\"nodeId\":\"future-checkpoint\"}]}";
                try
                {
                    System.IO.File.WriteAllText(path, document);
                    var unknown = new WorldSession(path);
                    typeof(WorldMapScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, unknown);
                    var verdant = (MapDefinition)maps.GetArrayElementAtIndex(0).objectReferenceValue;
                    Assert.That(available.Invoke(owner, new object[] { verdant }), Is.False, "A checkpoint absent from current content must not fall back to arrival.");
                    Assert.That(unknown.Progress.GetCurrentNodeId(verdant.Id), Is.EqualTo("future-checkpoint"));
                    Assert.That(System.IO.File.ReadAllText(path), Is.EqualTo(document));
                }
                finally { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); }
            }
            finally { Object.DestroyImmediate(unsupported); EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void UnbuiltPassageDoesNotChangeWorldOrLeaveTravelRunning()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity", OpenSceneMode.Additive);
            var source = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                var owner = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var passage = new MapNodeDefinition { Id = "passage", Trigger = NodeTrigger.Portal, TargetWorldId = "future-unauthored-world", GrantedStoryFlag = "passage-story" };
                source.Id = "passage-test";
                source.Nodes = new[] { passage };
                var session = new WorldSession();
                session.SelectMap(source);
                Assert.That(session.VisitNode(source, passage.Id, 0), Is.EqualTo(NodeVisitResult.Portal));
                typeof(WorldMapScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, session);
                typeof(WorldMapScreen).GetField("_currentMap", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, source);
                typeof(WorldMapScreen).GetMethod("DispatchNode", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(owner, new object[] { passage, false });
                Assert.That(owner.IsSelectingWorld, Is.False);
                Assert.That(session.Progress.CurrentMapId, Is.EqualTo(source.Id));
                Assert.That(session.Progress.HasCompleted(source.Id, passage.Id), Is.True, "The passage milestone is saved without a world transfer.");
                Assert.That(session.Progress.HasStoryFlag("passage-story"), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(source);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void AtlasReferencesIndependentCourseScenesAndAuthoredTemplates()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity");
            try
            {
                var roots = scene.GetRootGameObjects();
                var owner = roots.SelectMany(r => r.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                Assert.That(roots.SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)), Is.Empty);
                var fields = new SerializedObject(owner);
                var entries = fields.FindProperty("_courseScenes");
                Assert.That(entries.arraySize, Is.EqualTo(WorldIds.Length));
                var worldIds = new System.Collections.Generic.HashSet<string>();
                var templates = new System.Collections.Generic.HashSet<string>();
                var scenes = new System.Collections.Generic.HashSet<string>();
                foreach (int i in Enumerable.Range(0, entries.arraySize))
                {
                    var entry = entries.GetArrayElementAtIndex(i);
                    var map = entry.FindPropertyRelative("Map").objectReferenceValue as MapDefinition;
                    var template = entry.FindPropertyRelative("Template").objectReferenceValue as PlatformerAdventureView;
                    Assert.That(map, Is.Not.Null);
                    Assert.That(template, Is.Not.Null);
                    Assert.That(worldIds.Add(map.Id), Is.True, "A world must be registered once: " + map.Id);
                    Assert.That(templates.Add(AssetDatabase.GetAssetPath(template)), Is.True, map.Id + " must own an independent template.");
                    var templateFields = new SerializedObject(template);
                    Assert.That(templateFields.FindProperty("_placeholderWorldId").stringValue, Is.Empty, map.Id);
                    Assert.That(templateFields.FindProperty("_placeholderEntryId").stringValue, Is.Empty, map.Id);
                    string path = entry.FindPropertyRelative("ScenePath").stringValue;
                    Assert.That(scenes.Add(path), Is.True, map.Id + " must own an independent course scene.");
                    Assert.That(EditorBuildSettings.scenes.Any(item => item.enabled && item.path == path), Is.True, path);
                }
                Assert.That(worldIds, Is.EquivalentTo(WorldIds));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static SerializedProperty CourseEntry(WorldMapScreen owner, string worldId)
        {
            var entries = new SerializedObject(owner).FindProperty("_courseScenes");
            for (int i = 0; i < entries.arraySize; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i);
                var map = entry.FindPropertyRelative("Map").objectReferenceValue as MapDefinition;
                if (map != null && map.Id == worldId) return entry;
            }
            Assert.Fail(worldId + " has no registered authored course.");
            return null;
        }
    }
}
