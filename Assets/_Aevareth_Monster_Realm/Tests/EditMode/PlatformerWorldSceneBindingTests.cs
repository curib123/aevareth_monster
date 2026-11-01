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
        [Test]
        public void VerdantAndTideglassHaveIndependentAuthoredPlatformerScenes()
        {
            const string root = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/";
            foreach (var entry in new[] { ("Verdant Reach.unity", "verdant-reach"), ("Tideglass Coast.unity", "tideglass-coast") })
            {
                string path = root + entry.Item1;
                Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(path), Is.Not.Null, path);
                Assert.That(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == path), Is.True, path);
                var scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    var view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                    Assert.That(view.CourseCamera, Is.Not.Null, path);
                    Assert.That(view.SupportsLocation(entry.Item2, "arrival"), Is.True, path);
                    if (entry.Item2 == "tideglass-coast")
                    {
                        Assert.That(view.GetComponentsInChildren<PlatformerStoryPoint>(true), Is.Empty);
                        Assert.That(view.SupportsLocation(entry.Item2, "guardian"), Is.False);
                        var fields = new SerializedObject(view);
                        Assert.That(fields.FindProperty("_worldsButton").objectReferenceValue, Is.Not.Null);
                        Assert.That(view.GetComponentInChildren<AevarethSafeArea>(true), Is.Not.Null);
                    }
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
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
                    Assert.That(available.Invoke(owner, new object[] { map }), Is.EqualTo((map.Id == "verdant-reach" || map.Id == "tideglass-coast")), map.Id);
                }
                unsupported.Id = "verdant-reach";
                unsupported.Nodes = new[] { new MapNodeDefinition { Id = "root-warden" } };
                var session = new WorldSession();
                session.SelectMap(unsupported);
                typeof(WorldMapScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, session);
                Assert.That(available.Invoke(owner, new object[] { unsupported }), Is.False, "An unsupported checkpoint must remain saved, rather than teleporting to the entry.");
                Assert.That(session.Progress.CurrentMapId, Is.EqualTo(unsupported.Id));
                Assert.That(session.GetCurrentNode(unsupported).Id, Is.EqualTo("root-warden"));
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
                var passage = new MapNodeDefinition { Id = "passage", Trigger = NodeTrigger.Portal, TargetWorldId = "tideglass-coast", GrantedStoryFlag = "passage-story" };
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
                Assert.That(entries.arraySize, Is.EqualTo(2));
                foreach (int i in Enumerable.Range(0, entries.arraySize))
                {
                    var entry = entries.GetArrayElementAtIndex(i);
                    Assert.That(entry.FindPropertyRelative("Map").objectReferenceValue, Is.Not.Null);
                    Assert.That(entry.FindPropertyRelative("Template").objectReferenceValue, Is.Not.Null);
                    string path = entry.FindPropertyRelative("ScenePath").stringValue;
                    Assert.That(EditorBuildSettings.scenes.Any(item => item.enabled && item.path == path), Is.True, path);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
