using System.Linq;
using System.Collections;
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
                    Assert.That(available.Invoke(owner, new object[] { map }), Is.EqualTo(map.Id == "verdant-reach"), map.Id);
                }
                unsupported.Id = "verdant-reach";
                unsupported.Nodes = new[] { new MapNodeDefinition { Id = "root-warden" } };
                var session = new WorldSession();
                session.SelectMap(unsupported);
                typeof(WorldMapScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, session);
                Assert.That(available.Invoke(owner, new object[] { unsupported }), Is.False, "An unsupported checkpoint must remain saved, rather than teleporting to the entry.");
                Assert.That(session.Progress.CurrentMapId, Is.EqualTo(unsupported.Id));
                Assert.That(session.GetCurrentNode(unsupported).Id, Is.EqualTo("root-warden"));
            }
            finally { Object.DestroyImmediate(unsupported); EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void CourseCoverageRequiresEveryWorldLocation()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity", OpenSceneMode.Additive);
            var world = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                var owner = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var coverage = typeof(WorldMapScreen).GetMethod("HasPlatformerCheckpointCoverage", BindingFlags.Instance | BindingFlags.NonPublic);
                world.Id = "verdant-reach";
                world.Nodes = new[] { new MapNodeDefinition { Id = "arrival" }, new MapNodeDefinition { Id = "keeper" } };
                Assert.That(coverage.Invoke(owner, new object[] { world }), Is.True);
                world.Nodes = new[] { world.Nodes[0], world.Nodes[1], new MapNodeDefinition { Id = "root-warden" } };
                Assert.That(coverage.Invoke(owner, new object[] { world }), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(world);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void UnbuiltPassageDoesNotChangeWorldOrLeaveTravelRunning()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity", OpenSceneMode.Additive);
            var source = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                var owner = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var passage = new MapNodeDefinition { Id = "passage", Trigger = NodeTrigger.Portal, TargetWorldId = "tideglass-coast" };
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
                Assert.That(session.Progress.HasCompleted(source.Id, passage.Id), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(source);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void PassageToAnUnbuiltWorldStopsBeforeStartingTravel()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity", OpenSceneMode.Additive);
            try
            {
                var owner = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var passage = new MapNodeDefinition { TargetWorldId = "tideglass-coast" };
                var routine = (IEnumerator)typeof(WorldMapScreen).GetMethod("TravelThroughPortal", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(owner, new object[] { passage });
                Assert.That(routine.MoveNext(), Is.False, "An unfinished destination must be rejected before travel or a save transaction starts.");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void SavedWorldSceneContainsTheInactiveCourseBoundToItsAdventureOwner()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity", OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var owner = roots.SelectMany(r => r.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var courses = roots.SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).ToArray();
                Assert.That(courses.Length, Is.EqualTo(1));
                var course = courses[0];
                Assert.That(course.gameObject.activeSelf, Is.False, "The Atlas opens the saved course when a supported world is selected.");
                Assert.That(PrefabUtility.IsPartOfPrefabInstance(course), Is.True);
                Assert.That(new SerializedObject(course).FindProperty("_owner").objectReferenceValue, Is.EqualTo(owner));
                Assert.That(new SerializedObject(owner).FindProperty("_verdantCourse").objectReferenceValue, Is.EqualTo(course));
                var courseFields = new SerializedObject(course);
                Assert.That(courseFields.FindProperty("_controls").objectReferenceValue, Is.Not.Null);
                foreach (string field in new[] { "_pauseButton", "_pauseBackdropButton", "_homeButton", "_worldsButton", "_codexButton", "_objectivePanel" })
                    Assert.That(courseFields.FindProperty(field).objectReferenceValue, Is.Not.Null, field);
                Assert.That(courseFields.FindProperty("_journalButton").objectReferenceValue, Is.Null);
                var modal = (GameObject)courseFields.FindProperty("_pauseRoot").objectReferenceValue;
                Assert.That(modal, Is.Not.Null);
                Assert.That(modal.activeSelf, Is.False);
                var safeControls = course.transform.Find("Platformer HUD/Safe Controls");
                var safeOverlay = course.transform.Find("Platformer HUD/Safe Wayfarer HUD");
                Assert.That(safeControls, Is.Not.Null);
                Assert.That(safeOverlay, Is.Not.Null);
                Assert.That(modal.transform.IsChildOf(safeOverlay), Is.True);
                Assert.That(modal.transform.IsChildOf(safeControls), Is.False);
                Assert.That(((Component)courseFields.FindProperty("_pauseButton").objectReferenceValue).transform.IsChildOf(safeControls), Is.True);
                Assert.That(((Component)courseFields.FindProperty("_objectivePanel").objectReferenceValue).transform.IsChildOf(safeControls), Is.True);
                foreach (string field in new[] { "_homeButton", "_worldsButton", "_codexButton", "_pauseBackdropButton" })
                    Assert.That(((Component)courseFields.FindProperty(field).objectReferenceValue).transform.IsChildOf(modal.transform), Is.True, field);
                var points = courseFields.FindProperty("_storyPoints");
                Assert.That(points.arraySize, Is.GreaterThanOrEqualTo(60));
                for (int i = 0; i < points.arraySize; i++)
                    Assert.That(points.GetArrayElementAtIndex(i).objectReferenceValue, Is.Not.Null);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
