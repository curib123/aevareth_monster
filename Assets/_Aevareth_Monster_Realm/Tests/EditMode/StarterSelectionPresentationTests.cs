using System.Linq;
using System.Reflection;
using Aevareth.Core;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class StarterSelectionPresentationTests
    {
        private Scene _scene;
        private ChoiceSelectionScreen _screen;
        private ChoiceSelectionLayout _layout;
        private RectTransform _safe;

        [SetUp] public void OpenSavedStarterScene()
        {
            _scene = EditorSceneManager.OpenPreviewScene(StarterInsightAuthoring.ScenePath);
            _screen = _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ChoiceSelectionScreen>(true)).Single();
            _layout = _screen.GetComponent<ChoiceSelectionLayout>();
            _safe = Read<RectTransform>(_layout, "_safeArea");
        }

        [TearDown] public void ClosePreview()
        { if (_scene.IsValid() && _scene.isLoaded) EditorSceneManager.ClosePreviewScene(_scene); }

        [Test] public void SavedDetailsHideTheWholeBrowseStateAndPreviewWithoutCreatingAProfile()
        {
            RequireAuthored();
            var panel = Read<GameObject>(_screen, "_starterDetailsPanel");
            var browse = ReadArray<GameObject>(_screen, "_starterBrowseOnly");
            var carousel = Read<CompanionCarousel>(_screen, "_companionCarousel");
            Assert.That(panel.activeSelf, Is.False, "The saved screen opens in the compact browse state.");
            Assert.That(browse.Distinct().Count(), Is.EqualTo(browse.Length), "Visibility snapshots require unique objects.");
            foreach (var required in new[] { carousel.gameObject, Read<Button>(_screen, "_starterDetailsButton").gameObject,
                Read<Button>(_screen, "_confirmButton").gameObject, Read<Text>(_screen, "_carouselHint").gameObject })
                Assert.That(browse, Does.Contain(required), required.name + " must hide with browsing.");
            Assert.That(browse.All(item => !panel.transform.IsChildOf(item.transform)), Is.True);
            var original = browse.Select(item => item.activeSelf).ToArray();
            var app = AppRoot.Instance;
            _screen.PreviewChoice(1);
            Assert.That(Read<Text>(_screen, "_carouselHint").text, Is.EqualTo("2 / 3"));
            _screen.PreviewStarterDetails(true);
            Assert.That(_screen.StarterDetailsOpen, Is.True);
            Assert.That(panel.activeInHierarchy, Is.True);
            Assert.That(browse.All(item => !item.activeSelf), Is.True);
            Assert.That(carousel.isActiveAndEnabled, Is.False, "Carousel LateUpdate must not reactivate hidden arrows.");
            Assert.That(Read<Button>(_screen, "_starterDetailsCloseButton").IsActive(), Is.True);
            foreach (var text in DetailTexts())
                Assert.That(text.gameObject.activeInHierarchy && text.transform.IsChildOf(panel.transform), Is.True, text.name);
            _screen.PreviewStarterDetails(false);
            Assert.That(_screen.StarterDetailsOpen, Is.False);
            Assert.That(browse.Select(item => item.activeSelf), Is.EqualTo(original));
            Assert.That(_screen.SelectedId, Is.EqualTo("aquafin"));
            Assert.That(AppRoot.Instance, Is.SameAs(app), "Inspection previews must not create or replace a player profile.");
        }

        [TestCase(360, 640)]
        [TestCase(1080, 1920)]
        [TestCase(1080, 2400)]
        [TestCase(1536, 2048)]
        public void SavedBrowseAndDetailsFitThePortraitWithoutOverlappingControls(int width, int height)
        {
            RequireAuthored();
            var canvas = _screen.GetComponent<Canvas>();
            var camera = canvas.worldCamera;
            var previousTarget = camera.targetTexture;
            var target = new RenderTexture(width, height, 24);
            try
            {
                camera.targetTexture = target;
                _layout.ApplyLayout(); Canvas.ForceUpdateCanvases();
                var details = Read<Button>(_screen, "_starterDetailsButton");
                var confirm = Read<Button>(_screen, "_confirmButton");
                var carousel = Read<CompanionCarousel>(_screen, "_companionCarousel");
                var browseActions = new[] { details, confirm };
                Assert.That(carousel.PreviousArrow.gameObject.activeSelf, Is.False);
                Assert.That(carousel.NextArrow.gameObject.activeSelf, Is.False);
                foreach (var action in browseActions) AssertTouchTarget(action);
                AssertDisjoint(browseActions.Select(action => action.transform).ToArray());
                var choices = ReadArray<Button>(_screen, "_choiceButtons");
                foreach (var choice in choices)
                    Assert.That(choice.navigation.selectOnDown, Is.SameAs(confirm), "The established Down-to-confirm route remains.");
                Assert.That(details.navigation.mode, Is.EqualTo(Navigation.Mode.Explicit));

                for (int index = 0; index < choices.Length; index++)
                {
                    _screen.PreviewChoice(index);
                    _screen.PreviewStarterDetails(true);
                    _layout.ApplyLayout(); Canvas.ForceUpdateCanvases();
                    var panel = (RectTransform)Read<GameObject>(_screen, "_starterDetailsPanel").transform;
                    AssertInside(_safe, panel);
                    var close = Read<Button>(_screen, "_starterDetailsCloseButton");
                    AssertTouchTarget(close);
                    var portrait = Read<Image>(_screen, "_starterDetailsPortrait");
                    var content = DetailTexts().Select(text => text.transform)
                        .Concat(ReadArray<Image>(_screen, "_skillIcons").Select(icon => icon.transform))
                        .Concat(new[] { portrait.transform }).ToArray();
                    foreach (var item in content)
                    {
                        AssertInside(panel, item);
                        Assert.That(Bounds(_safe, item).Overlaps(Bounds(_safe, close.transform)), Is.False, item.name + " overlaps Close.");
                    }
                    AssertDisjoint(content);
                    _screen.PreviewStarterDetails(false);
                }
            }
            finally { camera.targetTexture = previousTarget; Object.DestroyImmediate(target); }
        }

        [Test] public void ExplicitStarterMigrationRerunPreservesBindingsAndInspectorTuning()
        {
            RequireAuthored();
            var title = Read<Text>(_screen, "_starterDetailsTitle");
            title.fontSize = 43;
            var objects = _screen.GetComponentsInChildren<Transform>(true);
            var layout = new SerializedObject(Read<GildedLayout>(_layout, "_gildedLayout"));
            var positions = layout.FindProperty("_placements");
            var before = Enumerable.Range(0, positions.arraySize).Select(index => positions.GetArrayElementAtIndex(index).rectValue).ToArray();
            var upgrade = typeof(StarterInsightAuthoring).GetMethod("UpgradeScene", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(upgrade, Is.Not.Null);
            Assert.That(upgrade.Invoke(null, new object[] { _scene }), Is.EqualTo(false));
            Assert.That(_screen.GetComponentsInChildren<Transform>(true), Is.EqualTo(objects));
            Assert.That(title.fontSize, Is.EqualTo(43));
            layout.Update(); positions = layout.FindProperty("_placements");
            Assert.That(Enumerable.Range(0, positions.arraySize).Select(index => positions.GetArrayElementAtIndex(index).rectValue), Is.EqualTo(before));
        }

        private Text[] DetailTexts() => ReadArray<Text>(_screen, "_statValues")
            .Concat(ReadArray<Text>(_screen, "_skillNames")).Concat(ReadArray<Text>(_screen, "_skillLevels"))
            .Concat(new[] { Read<Text>(_screen, "_starterDetailsTitle"), Read<Text>(_screen, "_starterDetailsLevel"),
                Read<Text>(_screen, "_insightAdvice"), Read<Text>(_screen, "_elementSkill") }).ToArray();

        private void RequireAuthored()
        {
            Assert.That(Read<GameObject>(_screen, "_starterDetailsPanel"), Is.Not.Null,
                "Run StarterInsightAuthoring.ApplyBatch in a closed test-session Editor; source changes do not migrate the saved scene.");
            foreach (var field in new[] { "_starterDetailsButton", "_starterDetailsCloseButton", "_starterDetailsTitle",
                "_starterDetailsLevel", "_starterDetailsPortrait" })
                Assert.That(new SerializedObject(_screen).FindProperty(field).objectReferenceValue, Is.Not.Null, field);
        }

        private void AssertTouchTarget(Button button)
        {
            Assert.That(button, Is.Not.Null);
            AssertInside(_safe, button.transform);
            Rect bounds = Bounds(_safe, button.transform);
            Assert.That(bounds.width, Is.GreaterThanOrEqualTo(144f - .1f), button.name);
            Assert.That(bounds.height, Is.GreaterThanOrEqualTo(144f - .1f), button.name);
            Assert.That(button.GetComponentsInChildren<Graphic>(true).Any(graphic => graphic.enabled && graphic.raycastTarget), Is.True, button.name);
        }

        private void AssertDisjoint(Transform[] items)
        {
            for (int i = 0; i < items.Length; i++)
                for (int j = i + 1; j < items.Length; j++)
                {
                    // Abutting cells (the four stat values) share an edge; ignore float rounding at that edge.
                    Rect a = Bounds(_safe, items[i]), b = Bounds(_safe, items[j]);
                    float width = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), height = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    Assert.That(width > .5f && height > .5f, Is.False, $"{items[i].name} overlaps {items[j].name} by {width} x {height}");
                }
        }

        private static T Read<T>(Object owner, string name) where T : Object =>
            new SerializedObject(owner).FindProperty(name).objectReferenceValue as T;

        private static T[] ReadArray<T>(Object owner, string name) where T : Object
        {
            var values = new SerializedObject(owner).FindProperty(name);
            return Enumerable.Range(0, values.arraySize).Select(index => values.GetArrayElementAtIndex(index).objectReferenceValue as T).ToArray();
        }

        private static Rect Bounds(RectTransform space, Transform target)
        {
            var corners = new Vector3[4]; ((RectTransform)target).GetWorldCorners(corners);
            Vector2 min = space.InverseTransformPoint(corners[0]), max = space.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static void AssertInside(RectTransform space, Transform target)
        {
            Rect bounds = Bounds(space, target);
            Assert.That(bounds.xMin, Is.GreaterThanOrEqualTo(space.rect.xMin - .5f), target.name);
            Assert.That(bounds.xMax, Is.LessThanOrEqualTo(space.rect.xMax + .5f), target.name);
            Assert.That(bounds.yMin, Is.GreaterThanOrEqualTo(space.rect.yMin - .5f), target.name);
            Assert.That(bounds.yMax, Is.LessThanOrEqualTo(space.rect.yMax + .5f), target.name);
        }
    }
}
