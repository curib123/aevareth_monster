using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class ElementalDiscoveryBindingTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static readonly string[] Worlds = RealmAdventureContent.WorldIds;

        [TestCaseSource(nameof(Worlds))]
        public void SavedWorldOwnsEveryElementalTreasure(string worldId)
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + worldId + ".asset");
            Assert.That(map, Is.Not.Null, worldId);
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Platformer/" + map.DisplayName + ".unity");
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
                var controls = (PlatformerTouchControls)new SerializedObject(view).FindProperty("_controls").objectReferenceValue;
                var bindings = new SerializedObject(controls).FindProperty("_tapTargets");
                var tapTargets = Enumerable.Range(0, bindings.arraySize)
                    .Select(index => bindings.GetArrayElementAtIndex(index).objectReferenceValue).ToArray();

                // The original quest locations remain in the map for retained journeys, while current chests have their own saved sites.
                var treasure = map.Nodes.Where(node => node != null && !node.IsRetired && node.StandaloneGameplay &&
                    node.Trigger == NodeTrigger.Treasure && string.IsNullOrEmpty(node.ScenarioEncounterId)).ToArray();
                Assert.That(treasure, Is.Not.Empty, worldId);
                var template = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/PlatformerTreasureChest.prefab")
                    .GetComponent<PlatformerTreasureChest>();
                var catalog = CommerceCatalog.Load();
                var chests = new HashSet<PlatformerTreasureChest>();
                var animators = new HashSet<Animator>();
                var floors = view.GetComponentsInChildren<BoxCollider2D>(true).Where(box =>
                    box.enabled && !box.isTrigger && box.gameObject.activeSelf && box.GetComponentInParent<PlatformerMotor>() == null)
                    .ToArray();

                foreach (var node in treasure)
                {
                    string context = worldId + "/" + node.Id;
                    var matchingPoints = points.Where(item => item.Matches(worldId, node.Id)).ToArray();
                    Assert.That(matchingPoints, Has.Length.EqualTo(1), context);
                    var point = matchingPoints[0];
                    Assert.That(point.RequiresTap, Is.True, context + " requires a deliberate tap.");
                    Assert.That(tapTargets.Count(target => target == point), Is.EqualTo(1), context);
                    Assert.That(node.HasValidTreasureRewards(catalog), Is.True, context + " has valid saved rewards.");

                    var fields = new SerializedObject(point);
                    var artwork = fields.FindProperty("_tapArtwork").objectReferenceValue as SpriteRenderer;
                    Assert.That(artwork, Is.Not.Null, context + " binds a saved tap target.");
                    Assert.That(artwork.sprite, Is.Not.Null, context);
                    Assert.That(artwork.enabled, Is.True, context);
                    Assert.That(artwork.drawMode, Is.EqualTo(SpriteDrawMode.Simple), context);
                    Assert.That(fields.FindProperty("_interactionDistance").floatValue, Is.InRange(1.2f, 3f), context);
                    Assert.That(artwork.gameObject.scene, Is.EqualTo(scene), context);

                    var trigger = point.GetComponent<BoxCollider2D>();
                    Assert.That(trigger.enabled && trigger.isTrigger, Is.True, context);
                    Vector2 tapCenter = (Vector2)trigger.transform.InverseTransformPoint(artwork.bounds.center) - trigger.offset;
                    Assert.That(Mathf.Abs(tapCenter.x), Is.LessThanOrEqualTo(trigger.size.x * .5f + .05f), context);
                    Assert.That(Mathf.Abs(tapCenter.y), Is.LessThanOrEqualTo(trigger.size.y * .5f + .05f), context);

                    var chest = fields.FindProperty("_chest").objectReferenceValue as PlatformerTreasureChest;
                    Assert.That(chest, Is.Not.Null, context);
                    Assert.That(chests.Add(chest), Is.True, context + " has its own mutable chest state.");
                    Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(chest), Is.SameAs(template), context);
                    Assert.That(artwork.transform == chest.transform || artwork.transform.IsChildOf(chest.transform), Is.True, context);
                    var animator = new SerializedObject(chest).FindProperty("_animator").objectReferenceValue as Animator;
                    Assert.That(animator, Is.Not.Null, context);
                    Assert.That(animators.Add(animator), Is.True, context + " has its own animation state.");
                    Assert.That(animator.runtimeAnimatorController, Is.Not.Null, context);
                    var clips = animator.runtimeAnimatorController.animationClips;
                    Assert.That(clips.Select(clip => clip.name), Is.SupersetOf(new[] { "Idle", "Opening", "Opened" }), context);
                    Assert.That(clips.All(clip => clip.length > 0f), Is.True, context);

                    var checkpoint = fields.FindProperty("_checkpoint").objectReferenceValue as Transform;
                    Assert.That(checkpoint, Is.Not.Null, context);
                    Assert.That(floors.Any(floor =>
                    {
                        Vector2 local = (Vector2)floor.transform.InverseTransformPoint(checkpoint.position) - floor.offset;
                        return Mathf.Abs(local.x) <= floor.size.x * .5f &&
                            Mathf.Abs(local.y - floor.size.y * .5f) < .1f;
                    }), Is.True, context + " rests on enabled terrain.");
                    AssertPortraitFraming(view, point, artwork, context);
                }

                foreach (var transform in view.GetComponentsInChildren<Transform>(true))
                    Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject), Is.Zero, transform.name);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
        private static void AssertPortraitFraming(PlatformerAdventureView view, PlatformerStoryPoint point, SpriteRenderer artwork, string context)
        {
            var camera = view.CourseCamera;
            var follow = camera.GetComponent<PlatformerCamera>();
            typeof(PlatformerCamera).GetField("_camera", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(follow, camera);
            Assert.That(point.RestoreCheckpoint(), Is.True, context);
            foreach (float aspect in new[] { 9f / 16f, 9f / 20f, 3f / 4f })
            {
                camera.aspect = aspect;
                follow.SnapToTarget();
                var bounds = artwork.bounds;
                foreach (var corner in new[] { bounds.min, bounds.max })
                {
                    var viewport = camera.WorldToViewportPoint(corner);
                    Assert.That(viewport.x, Is.InRange(0f, 1f), context + " horizontal portrait clearance at " + aspect);
                    Assert.That(viewport.y, Is.InRange(0f, 1f), context + " vertical portrait clearance at " + aspect);
                }
            }
        }
    }
}
