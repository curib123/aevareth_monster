using System.Linq;
using Aevareth.UI;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class VerdantCoursePrefabTests
    {
        [Test]
        public void BeginnerMovementGuidanceIsAuthoredAndLeavesTheGestureSurfaceInteractive()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var course = new SerializedObject(prefab.GetComponent<PlatformerAdventureView>());
            var tutorial = course.FindProperty("_movementTutorial").objectReferenceValue as FirstWorldTutorialView;
            Assert.That(tutorial, Is.Not.Null);
            var fields = new SerializedObject(tutorial);
            var panel = fields.FindProperty("_movementPanel").objectReferenceValue as GameObject;
            Assert.That(panel, Is.Not.Null);
            Assert.That(panel.activeSelf, Is.False);
            Assert.That(panel.GetComponent<Image>().raycastTarget, Is.False);
            Assert.That(fields.FindProperty("_movementLabel").objectReferenceValue, Is.Not.Null);
            var skip = fields.FindProperty("_skipMovement").objectReferenceValue as Button;
            Assert.That(skip, Is.Not.Null);
            Assert.That(skip.transform.IsChildOf(panel.transform), Is.True);
            var arrow = fields.FindProperty("_movementArrow").objectReferenceValue as TutorialArrowPresenter;
            Assert.That(arrow, Is.Not.Null);
            Assert.That(arrow.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
            var lessons = fields.FindProperty("_movementLessons");
            Assert.That(lessons.arraySize, Is.EqualTo(5));
            foreach (int index in Enumerable.Range(0, lessons.arraySize))
                Assert.That(lessons.GetArrayElementAtIndex(index).FindPropertyRelative("Highlight").objectReferenceValue, Is.Not.Null);
        }

        [Test]
        public void WayfarerHudKeepsAuthoredControlsAndModalBoundInSafeAreas()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            Assert.That(prefab, Is.Not.Null);
            var canvas = prefab.transform.Find("Platformer HUD");
            Assert.That(canvas, Is.Not.Null);
            var safe = canvas.Find("Safe Controls");
            var overlay = canvas.Find("Safe Wayfarer HUD");
            Assert.That(safe, Is.Not.Null);
            Assert.That(overlay, Is.Not.Null);
            Assert.That(safe.GetComponent<AevarethSafeArea>(), Is.Not.Null);
            Assert.That(overlay.GetComponent<AevarethSafeArea>(), Is.Not.Null);
            Assert.That(safe.GetComponent<CanvasGroup>(), Is.Not.Null);
            var surface = safe.Find("Gesture Surface");
            Assert.That(surface, Is.Not.Null);
            Assert.That(surface.GetSiblingIndex(), Is.EqualTo(0));
            Assert.That(surface.GetComponent<Image>().raycastTarget, Is.True);
            Assert.That(surface.GetComponent<Image>().color.a, Is.Zero);

            var view = new SerializedObject(prefab.GetComponent<PlatformerAdventureView>());
            var pause = view.FindProperty("_pauseButton").objectReferenceValue as Button;
            var pauseRoot = view.FindProperty("_pauseRoot").objectReferenceValue as GameObject;
            var backdrop = view.FindProperty("_pauseBackdropButton").objectReferenceValue as Button;
            var objective = view.FindProperty("_objectivePanel").objectReferenceValue as PlatformerObjectivePanel;
            Assert.That(pause, Is.Not.Null);
            Assert.That(pause.transform.IsChildOf(safe), Is.True);
            Assert.That(pauseRoot, Is.Not.Null);
            Assert.That(pauseRoot.activeSelf, Is.False);
            Assert.That(pauseRoot.transform.IsChildOf(overlay), Is.True);
            Assert.That(pauseRoot.transform.IsChildOf(safe), Is.False);
            Assert.That(backdrop, Is.Not.Null);
            Assert.That(backdrop.transform.IsChildOf(pauseRoot.transform), Is.True);
            Assert.That(objective, Is.Not.Null);
            Assert.That(objective.transform.IsChildOf(safe), Is.True);
            var objectiveFields = new SerializedObject(objective);
            Assert.That(objectiveFields.FindProperty("_worldName").objectReferenceValue, Is.Not.Null);
            Assert.That(objectiveFields.FindProperty("_objective").objectReferenceValue, Is.Not.Null);
            var worldPanel = (RectTransform)objective.transform;
            Assert.That(worldPanel.GetComponent<Image>().type, Is.EqualTo(Image.Type.Simple));
            var titleRect = (RectTransform)((Text)objectiveFields.FindProperty("_worldName").objectReferenceValue).transform;
            var objectiveRect = (RectTransform)((Text)objectiveFields.FindProperty("_objective").objectReferenceValue).transform;
            Assert.That(titleRect.anchoredPosition.y - titleRect.sizeDelta.y * .5f,
                Is.GreaterThan(objectiveRect.anchoredPosition.y + objectiveRect.sizeDelta.y * .5f), "Title and objective must not overlap.");
            foreach (var textRect in new[] { titleRect, objectiveRect })
                Assert.That(Mathf.Abs(textRect.anchoredPosition.y) + textRect.sizeDelta.y * .5f,
                    Is.LessThanOrEqualTo(worldPanel.sizeDelta.y * .5f - 24f), "Text must stay within the opaque parchment face.");
            Assert.That(pauseRoot.transform.Find("Navigation Panel").GetComponent<Image>().type, Is.EqualTo(Image.Type.Simple));
            Assert.That(view.FindProperty("_journalButton").objectReferenceValue, Is.Null);

            foreach (string field in new[] { "_homeButton", "_worldsButton", "_codexButton" })
            {
                var button = view.FindProperty(field).objectReferenceValue as Button;
                Assert.That(button, Is.Not.Null, field);
                Assert.That(button.transform.IsChildOf(pauseRoot.transform), Is.True, field);
                Assert.That(button.GetComponentsInChildren<Text>(true), Is.Empty, field);
                Assert.That(button.transform.Find("Icon").GetComponent<Image>().sprite, Is.Not.Null, field);
                Assert.That(((RectTransform)button.transform).sizeDelta.x, Is.GreaterThanOrEqualTo(160f), field);
            }
            Assert.That(pause.GetComponentsInChildren<Text>(true), Is.Empty);
            Assert.That(pause.transform.Find("Icon").GetComponent<Image>().sprite, Is.Not.Null);
            foreach (string name in new[] { "Left", "Right", "Jump" })
            {
                var control = safe.Find(name);
                Assert.That(control, Is.Not.Null, name);
                Assert.That(control.gameObject.activeSelf, Is.False, name + " is replaced by the invisible gesture surface.");
                Assert.That(control.GetComponent<PlatformerTouchButton>(), Is.Not.Null, name);
                Assert.That(control.GetComponentsInChildren<Text>(true), Is.Empty, name);
                Assert.That(control.Find("Icon").GetComponent<Image>().sprite, Is.Not.Null, name);
                Assert.That(((RectTransform)control).sizeDelta.x, Is.GreaterThanOrEqualTo(160f), name);
                Assert.That(((RectTransform)control).sizeDelta.y, Is.GreaterThanOrEqualTo(160f), name);
            }
        }

        [Test]
        public void EveryAuthoredCheckpointIsOnSolidGroundAndOutsideOtherStoryTriggers()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var player = prefab.GetComponentInChildren<PlatformerMotor>(true).GetComponent<CapsuleCollider2D>();
            float halfWidth = player.size.x * .5f;
            var terrain = prefab.GetComponentsInChildren<BoxCollider2D>(true).Where(c => !c.isTrigger).ToArray();
            var points = prefab.GetComponentsInChildren<PlatformerStoryPoint>(true);
            foreach (var point in points)
            {
                var checkpoint = (Transform)new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue;
                Assert.That(checkpoint, Is.Not.Null, point.name);
                bool safe = terrain.Any(c =>
                {
                    var center = c.transform.TransformPoint(c.offset);
                    float half = Mathf.Abs(c.size.x * c.transform.lossyScale.x) * .5f;
                    float top = c.transform.TransformPoint(c.offset + Vector2.up * c.size.y * .5f).y;
                    return checkpoint.position.x >= center.x - half + halfWidth && checkpoint.position.x <= center.x + half - halfWidth &&
                        Mathf.Abs(checkpoint.position.y - top) < .1f;
                });
                Assert.That(safe, Is.True, point.name + " checkpoint needs stable ground.");
                foreach (var other in points.Where(p => p != point))
                {
                    var trigger = other.GetComponent<BoxCollider2D>();
                    Assert.That(Mathf.Abs(checkpoint.position.x - other.transform.position.x),
                        Is.GreaterThan(trigger.size.x * .5f + halfWidth), point.name + " overlaps " + other.name);
                }
            }
        }

        [Test]
        public void TrailGuideFitsInsideATallPortraitViewFromTheSavedInteractionCheckpoint()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity");
            try
            {
                var course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var guide = course.GetComponentsInChildren<PlatformerStoryPoint>(true)
                    .Single(point => point.Matches("verdant-reach", "gameplay-guide-001"));
                var artwork = new SerializedObject(guide).FindProperty("_tapArtwork").objectReferenceValue as SpriteRenderer;
                Assert.That(guide.RequiresTap, Is.True);
                Assert.That(artwork, Is.Not.Null);
                Assert.That(artwork.sprite, Is.Not.Null);
                Assert.That(guide.RestoreCheckpoint(), Is.True);

                var camera = course.CourseCamera;
                camera.aspect = 540f / 1200f;
                var follow = camera.GetComponent<PlatformerCamera>();
                typeof(PlatformerCamera).GetField("_camera", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(follow, camera);
                follow.SnapToTarget();
                var lower = camera.WorldToViewportPoint(artwork.bounds.min);
                var upper = camera.WorldToViewportPoint(artwork.bounds.max);
                Assert.That(lower.z, Is.GreaterThan(0));
                Assert.That(lower.x, Is.InRange(0f, 1f));
                Assert.That(lower.y, Is.InRange(0f, 1f));
                Assert.That(upper.x, Is.InRange(0f, 1f));
                Assert.That(upper.y, Is.InRange(0f, 1f));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void AuthoredCourseBindsPlayerCameraSceneryAndTouchControls()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            Assert.That(prefab, Is.Not.Null);
            var motor = prefab.GetComponentInChildren<PlatformerMotor>(true);
            var follow = prefab.GetComponentInChildren<PlatformerCamera>(true);
            var parallax = prefab.GetComponentInChildren<PlatformerParallax>(true);
            var controls = prefab.GetComponentInChildren<PlatformerTouchControls>(true);
            Assert.That(motor, Is.Not.Null);
            Assert.That(follow, Is.Not.Null);
            Assert.That(parallax, Is.Not.Null);
            Assert.That(controls, Is.Not.Null);
            Assert.That(new SerializedObject(follow).FindProperty("_target").objectReferenceValue, Is.EqualTo(motor.transform));
            var parallaxFields = new SerializedObject(parallax);
            Assert.That(parallaxFields.FindProperty("_camera").objectReferenceValue, Is.EqualTo(follow.transform));
            var layers = parallaxFields.FindProperty("_layers");
            Assert.That(layers.arraySize, Is.GreaterThanOrEqualTo(13));
            for (int i = 0; i < layers.arraySize; i++)
                Assert.That(layers.GetArrayElementAtIndex(i).FindPropertyRelative("Transform").objectReferenceValue, Is.Not.Null);
            var fields = new SerializedObject(controls);
            Assert.That(fields.FindProperty("_motor").objectReferenceValue, Is.EqualTo(motor));
            Assert.That(fields.FindProperty("_camera").objectReferenceValue, Is.EqualTo(follow.GetComponent<Camera>()));
            Assert.That(fields.FindProperty("_presentation").objectReferenceValue, Is.EqualTo(controls.GetComponent<CanvasGroup>()));
            Assert.That(controls.GetComponent<CanvasGroup>(), Is.Not.Null);
            foreach (string field in new[] { "_left", "_right", "_jump" })
                Assert.That(fields.FindProperty(field).objectReferenceValue, Is.Not.Null);
            var respawn = prefab.GetComponentInChildren<PlatformerRespawn>(true);
            Assert.That(respawn, Is.Not.Null);
            var respawnFields = new SerializedObject(respawn);
            Assert.That(respawnFields.FindProperty("_player").objectReferenceValue, Is.EqualTo(motor.GetComponent<Rigidbody2D>()));
            Assert.That(respawnFields.FindProperty("_controls").objectReferenceValue, Is.EqualTo(controls));
            Assert.That(respawnFields.FindProperty("_spawn").objectReferenceValue, Is.Not.Null);
            Assert.That(prefab.GetComponentInChildren<AevarethSafeArea>(true), Is.Not.Null);
            Assert.That(prefab.GetComponentsInChildren<BoxCollider2D>(true).Count(), Is.GreaterThanOrEqualTo(3));
            var adventure = prefab.GetComponent<PlatformerAdventureView>();
            Assert.That(adventure, Is.Not.Null);
            var storyFields = new SerializedObject(adventure);
            Assert.That(prefab.transform.Find("Platformer HUD/Safe Controls/Feedback Notice"), Is.Null);
            Assert.That(storyFields.FindProperty("_controls").objectReferenceValue, Is.EqualTo(controls));
            Assert.That(storyFields.FindProperty("_camera").objectReferenceValue, Is.EqualTo(follow));
            var points = storyFields.FindProperty("_storyPoints");
            foreach (string id in new[] { "arrival", "guardian", "world-passage" })
                Assert.That(adventure.SupportsLocation("verdant-reach", id), Is.True, id);
            for (int i = 0; i < points.arraySize; i++)
            {
                var point = points.GetArrayElementAtIndex(i).objectReferenceValue as PlatformerStoryPoint;
                Assert.That(point, Is.Not.Null);
                Assert.That(point.GetComponent<BoxCollider2D>().isTrigger, Is.True);
                var pointFields = new SerializedObject(point);
                Assert.That(pointFields.FindProperty("_worldId").stringValue, Is.EqualTo("verdant-reach"));
                Assert.That(pointFields.FindProperty("_locationId").stringValue, Is.Not.Empty);
                Assert.That(pointFields.FindProperty("_player").objectReferenceValue, Is.EqualTo(motor.GetComponent<Rigidbody2D>()));
                Assert.That(pointFields.FindProperty("_checkpoint").objectReferenceValue, Is.Not.Null);
                Assert.That(pointFields.FindProperty("_respawn").objectReferenceValue, Is.EqualTo(respawn));
            }
            var passage = prefab.GetComponentsInChildren<SpriteRenderer>(true).Single(r => r.name == "Verdant Passage Landmark");
            Assert.That(AssetDatabase.GetAssetPath(passage.sprite), Does.EndWith("verdant-passage.png"));
        }
    }
}
