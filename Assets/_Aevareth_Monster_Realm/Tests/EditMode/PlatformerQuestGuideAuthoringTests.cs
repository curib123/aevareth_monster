using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerQuestGuideAuthoringTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string CoursePath = Root + "Prefabs/VerdantCourse.prefab";
        private GameObject course;

        [SetUp]
        public void SetUp() => course = PrefabUtility.LoadPrefabContents(CoursePath);

        [TearDown]
        public void TearDown()
        {
            if (course != null) PrefabUtility.UnloadPrefabContents(course);
        }

        private static IEnumerable<string> AllCourses() => AssetDatabase.FindAssets("t:Prefab", new[] { Root + "Prefabs" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<PlatformerAdventureView>() != null)
            .OrderBy(path => path, StringComparer.Ordinal);

        private static IEnumerable<string> AllScenes() => AssetDatabase.FindAssets("t:Scene", new[] { Root + "Scenes/Platformer" })
            .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path, StringComparer.Ordinal);

        [Test]
        public void SavedCourseOwnsSmallNonBlockingTranslucentWayfarerCompass() => AssertGuidance(course.GetComponent<PlatformerAdventureView>());

        [Test]
        public void CoursePresenterBindsTheSavedCompassWithoutRebuildingUi()
        {
            var view = course.GetComponent<PlatformerAdventureView>();
            var guide = course.GetComponentInChildren<PlatformerQuestGuide>(true);
            Assert.That(guide, Is.Not.Null);
            Assert.That(Field(view, "_questGuide"), Is.SameAs(guide));
        }

        [Test]
        public void GuidanceCoverageMatchesEveryRegisteredWorldIncludingOrigin()
        {
            var prefabs = AllCourses().ToArray();
            Assert.That(prefabs.Length, Is.EqualTo(RealmAdventureCatalog.Load().Worlds.Length));
            Assert.That(AllScenes().Count(), Is.EqualTo(prefabs.Length));
            Assert.That(prefabs, Does.Contain(Root + "Prefabs/AevarethOriginRealmCourse.prefab"));
            var atlas = EditorSceneManager.OpenPreviewScene(Root + "Scenes/World Map/World Map.unity");
            try
            {
                var owner = atlas.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var registry = new SerializedObject(owner).FindProperty("_courseScenes");
                var registered = Enumerable.Range(0, registry.arraySize)
                    .Select(index => AssetDatabase.GetAssetPath(registry.GetArrayElementAtIndex(index).FindPropertyRelative("Template").objectReferenceValue));
                Assert.That(registered, Is.EquivalentTo(prefabs));
            }
            finally { EditorSceneManager.ClosePreviewScene(atlas); }
        }

        [TestCaseSource(nameof(AllCourses))]
        public void EveryWorldOwnsTheSameSmallBoundCompassInItsSavedCourse(string path)
        {
            var saved = PrefabUtility.LoadPrefabContents(path);
            try { AssertGuidance(saved.GetComponent<PlatformerAdventureView>()); }
            finally { PrefabUtility.UnloadPrefabContents(saved); }
        }

        [TestCaseSource(nameof(AllScenes))]
        public void EverySavedCourseSceneKeepsItsGuideAndQuestionMarkBinding(string path)
        {
            var scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                AssertGuidance(view);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void ExplicitRestoreCreatesMissingGuidanceOnceAndFollowsTheWholeObjectiveCard()
        {
            foreach (var existing in course.GetComponentsInChildren<PlatformerQuestGuide>(true))
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            foreach (var existing in course.GetComponentsInChildren<PlatformerQuestMarker>(true))
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            var view = course.GetComponent<PlatformerAdventureView>();
            var panel = (PlatformerObjectivePanel)Field(view, "_objectivePanel");
            string panelBefore = EditorJsonUtility.ToJson(panel);
            var player = course.GetComponentInChildren<PlatformerMotor>(true);
            string playerBefore = EditorJsonUtility.ToJson(player);
            var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
            Assert.That(Restore(view), Is.True);
            var guide = course.GetComponentInChildren<PlatformerQuestGuide>(true);
            var marker = course.GetComponentInChildren<PlatformerQuestMarker>(true);
            AssertGuidance(view);
            Assert.That(Restore(view), Is.False, "Repeated explicit authoring must not duplicate objects or rewrite the same properties.");
            Assert.That(course.GetComponentInChildren<PlatformerQuestGuide>(true), Is.SameAs(guide));
            Assert.That(course.GetComponentInChildren<PlatformerQuestMarker>(true), Is.SameAs(marker));
            Assert.That(EditorJsonUtility.ToJson(panel), Is.EqualTo(panelBefore));
            Assert.That(EditorJsonUtility.ToJson(player), Is.EqualTo(playerBefore));
            Assert.That(course.GetComponentsInChildren<PlatformerStoryPoint>(true), Is.EqualTo(points));

            var panelRect = (RectTransform)panel.transform;
            float originalGuideY = ((RectTransform)guide.transform).anchoredPosition.y;
            panelRect.sizeDelta += new Vector2(0f, 40f);
            Assert.That(Restore(view), Is.True);
            Assert.That(((RectTransform)guide.transform).anchoredPosition.y, Is.EqualTo(originalGuideY - 40f).Within(.01f));
            AssertGuidance(view);
            Assert.That(Restore(view), Is.False);
        }

        [Test]
        public void RetiredStoryCleanupPreservesObjectiveTextArrowAndQuestionMark()
        {
            var view = course.GetComponent<PlatformerAdventureView>();
            Restore(view);
            var guide = course.GetComponentInChildren<PlatformerQuestGuide>(true);
            var marker = course.GetComponentInChildren<PlatformerQuestMarker>(true);
            var panel = (PlatformerObjectivePanel)Field(view, "_objectivePanel");
            var objective = (Text)Field(panel, "_objective");
            typeof(ExplorationContentReset).GetMethod("Clean", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null,
                new object[] { view, ExplorationContentReset.PassageLocations(), ExplorationContentReset.KeptLocations(),
                    "Loaded guidance fixture", false, null, null });
            Assert.That(guide != null && marker != null && objective != null, Is.True);
            Assert.That(Field(view, "_questGuide"), Is.SameAs(guide));
            Assert.That(guide.Marker, Is.SameAs(marker));
            Assert.That(Field(panel, "_objective"), Is.SameAs(objective));
        }

        [Test]
        public void AuthoredQuestionMarkShowsAboveBoundsAndClearsWithoutRenderingAFrame()
        {
            var view = course.GetComponent<PlatformerAdventureView>();
            Restore(view);
            var marker = course.GetComponentInChildren<PlatformerQuestMarker>(true);
            var bounds = new Bounds(new Vector3(9f, 3f, 0f), new Vector3(2f, 2f, 0f));
            marker.PreviewAt(bounds);
            Assert.That(marker.HasArtwork && marker.IsShowing, Is.True);
            Assert.That(marker.Anchor, Is.EqualTo(new Vector2(9f, 4f)));
            var artwork = marker.Icon != null && marker.Icon.sprite != null ? marker.Icon.transform : marker.Label.transform;
            Assert.That(artwork.position.x, Is.EqualTo(9f).Within(.01f));
            Assert.That(artwork.position.y, Is.GreaterThan(bounds.max.y));
            marker.ClearTarget();
            Assert.That(marker.IsShowing, Is.False);
        }

        private static bool Restore(PlatformerAdventureView view)
        {
            var arrow = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/Tutorial/tutorial-wayfarer-arrow.png");
            Assert.That(arrow, Is.Not.Null);
            return (bool)typeof(PlatformerWayfarerGuideAuthoring).GetMethod("ConfigureCourse", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { view, arrow });
        }

        private static void AssertGuidance(PlatformerAdventureView view)
        {
            Assert.That(view, Is.Not.Null);
            var guides = view.GetComponentsInChildren<PlatformerQuestGuide>(true);
            var markers = view.GetComponentsInChildren<PlatformerQuestMarker>(true);
            Assert.That(guides, Has.Length.EqualTo(1), view.name);
            Assert.That(markers, Has.Length.EqualTo(1), view.name);
            var guide = guides[0];
            var marker = markers[0];
            Assert.That(Field(view, "_questGuide"), Is.SameAs(guide));
            Assert.That(guide.Marker, Is.SameAs(marker));
            Assert.That(marker.HasArtwork, Is.True, "The saved question mark needs a sprite or an authored font glyph.");
            if (marker.Label != null)
            {
                Assert.That(marker.Label.text, Is.EqualTo("?"));
                Assert.That(marker.Label.anchor, Is.EqualTo(TextAnchor.LowerCenter));
                Assert.That(marker.Label.GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(marker.Label.font.material));
                Assert.That(marker.Label.GetComponent<MeshRenderer>().sortingOrder, Is.GreaterThanOrEqualTo(12));
            }
            Assert.That(Field(guide, "_player"), Is.SameAs(view.GetComponentInChildren<PlatformerMotor>(true).GetComponent<Rigidbody2D>()));
            var fade = guide.GetComponent<CanvasGroup>();
            Assert.That(Field(guide, "_fade"), Is.SameAs(fade));
            Assert.That(fade.blocksRaycasts || fade.interactable, Is.False);
            var medallion = (Image)Field(guide, "_medallion");
            Assert.That(medallion.enabled || medallion.raycastTarget, Is.False);
            var arrow = (Image)Field(guide, "_arrow");
            Assert.That(arrow.sprite, Is.Not.Null);
            Assert.That(arrow.raycastTarget, Is.False);
            Assert.That(Field(guide, "_direction"), Is.SameAs(arrow.rectTransform));
            Assert.That((float)Field(guide, "_spriteForwardDegrees"), Is.EqualTo(-90f));
            Assert.That((float)Field(guide, "_opacity") - (float)Field(guide, "_pulseAmount"), Is.GreaterThanOrEqualTo(.65f));
            var compass = (RectTransform)guide.transform;
            Assert.That(compass.rect.width, Is.LessThanOrEqualTo(200f));
            Assert.That(arrow.rectTransform.rect.width, Is.GreaterThanOrEqualTo(100f));
            Assert.That(arrow.rectTransform.rect.width * Mathf.Sqrt(2f), Is.LessThanOrEqualTo(compass.rect.width),
                "The arrow must fit its box throughout a turn.");
            var panel = (PlatformerObjectivePanel)Field(view, "_objectivePanel");
            Assert.That(guide.transform.parent, Is.SameAs(panel.transform.parent));
            Assert.That(guide.transform.parent.GetComponent<PlatformerTouchControls>(), Is.Not.Null);
            var card = (RectTransform)panel.transform;
            // A saved HUD canvas has zero scale and size until it renders, so compare offsets from the shared anchor, not world corners.
            Assert.That(card.anchorMin, Is.EqualTo(new Vector2(.5f, 1f)));
            Assert.That(card.anchorMax, Is.EqualTo(card.anchorMin));
            Assert.That(compass.anchorMin, Is.EqualTo(card.anchorMin));
            Assert.That(compass.anchorMax, Is.EqualTo(card.anchorMax));
            Assert.That(compass.anchoredPosition.x + compass.rect.center.x, Is.EqualTo(card.anchoredPosition.x + card.rect.center.x).Within(.01f));
            float cardBottom = card.anchoredPosition.y + card.rect.yMin, guideTop = compass.anchoredPosition.y + compass.rect.yMax;
            Assert.That(cardBottom - guideTop, Is.EqualTo(14f).Within(.01f), "Seat the arrow beneath the complete objective card.");
        }

        private static object Field(object instance, string name) =>
            instance.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(instance);
    }
}
