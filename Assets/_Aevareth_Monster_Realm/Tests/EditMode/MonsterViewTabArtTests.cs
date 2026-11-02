using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterViewTabArtTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static readonly string[] Names = { "overview", "skills", "growth" };

        [SetUp]
        public void RequireIsolatedSession() => ValidationSession.RequireSafeStorage();

        [TestCase("Home/Home")]
        [TestCase("World Map/World Map")]
        public void SavedTabsUseDedicatedArtAndKeepTheirSelectionState(string scenePath)
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/" + scenePath + ".unity");
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                var data = new SerializedObject(view);
                var faces = data.FindProperty("_monsterTabFaces");
                var buttons = data.FindProperty("_monsterTabButtons");
                var indicators = data.FindProperty("_monsterTabIndicators");
                var labels = data.FindProperty("_monsterTabLabels");
                Assert.That(faces, Is.Not.Null);
                Assert.That(faces.arraySize, Is.EqualTo(3));
                Assert.That(buttons.arraySize, Is.EqualTo(3));
                Assert.That(indicators.arraySize, Is.EqualTo(3));
                Assert.That(labels.arraySize, Is.EqualTo(3));

                var expected = Names.Select(name => AssetDatabase.LoadAssetAtPath<Sprite>(
                    Root + "Art/UI/MonsterView/monster_tab_" + name + ".png")).ToArray();
                Assert.That(expected.All(sprite => sprite != null), Is.True, "Each tab must have dedicated imported artwork.");
                Assert.That(expected.Distinct().Count(), Is.EqualTo(3));
                for (int i = 0; i < 3; i++)
                {
                    var button = (Button)buttons.GetArrayElementAtIndex(i).objectReferenceValue;
                    Assert.That(button, Is.Not.Null, Names[i]);
                    Assert.That(faces.GetArrayElementAtIndex(i).objectReferenceValue, Is.SameAs(expected[i]), Names[i]);
                    Assert.That(button.image, Is.Not.Null, Names[i]);
                    Assert.That(button.image.sprite, Is.SameAs(expected[i]), Names[i]);
                    Assert.That(button.targetGraphic, Is.SameAs(button.image), Names[i]);
                    foreach (string obsolete in new[] { "Approved Tab Frame", "Gilded Frame", "Tab Icon" })
                    {
                        var child = button.transform.Find(obsolete);
                        Assert.That(child == null || !child.gameObject.activeSelf, Is.True,
                            Names[i] + " should not show the old reusable tab panel or icon.");
                    }
                }

                Assert.That(view.OpenDetail(new WorldSession(), "leafkit", "leafkit", null), Is.True);
                var switchTab = typeof(MonsterCodexView).GetMethod("ShowMonsterTab", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(switchTab, Is.Not.Null);
                for (int selected = 0; selected < 3; selected++)
                {
                    switchTab.Invoke(view, new object[] { selected });
                    for (int i = 0; i < 3; i++)
                    {
                        var button = (Button)buttons.GetArrayElementAtIndex(i).objectReferenceValue;
                        var marker = (GameObject)indicators.GetArrayElementAtIndex(i).objectReferenceValue;
                        var label = (Text)labels.GetArrayElementAtIndex(i).objectReferenceValue;
                        Assert.That(button.image.sprite, Is.SameAs(expected[i]), "Switching tabs must preserve each face.");
                        Assert.That(marker.activeSelf, Is.EqualTo(i == selected), Names[i] + " selected marker");
                        Assert.That(label, Is.Not.Null, Names[i]);
                    }
                    var selectedLabel = (Text)labels.GetArrayElementAtIndex(selected).objectReferenceValue;
                    var otherLabel = (Text)labels.GetArrayElementAtIndex((selected + 1) % 3).objectReferenceValue;
                    Assert.That(selectedLabel.color, Is.Not.EqualTo(otherLabel.color), "Selected tab label remains distinguishable.");
                }

                view.Close();
                Assert.That(view.OpenDetail(new WorldSession(), "leafkit", "aquafin", null), Is.True);
                Assert.That(((Button)buttons.GetArrayElementAtIndex(0).objectReferenceValue).interactable, Is.True);
                Assert.That(((Button)buttons.GetArrayElementAtIndex(1).objectReferenceValue).interactable, Is.False);
                Assert.That(((Button)buttons.GetArrayElementAtIndex(2).objectReferenceValue).interactable, Is.False);
                view.Close();
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase("Home/Home", 360, 640)]
        [TestCase("Home/Home", 720, 1280)]
        [TestCase("Home/Home", 1080, 2400)]
        [TestCase("World Map/World Map", 360, 640)]
        [TestCase("World Map/World Map", 1080, 2400)]
        public void DedicatedButtonsFitThePortraitTabBar(string path, int width, int height)
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            Camera camera = null;
            RenderTexture target = null;
            try
            {
                var scene = EditorSceneManager.OpenScene(Root + "Scenes/" + path + ".unity", OpenSceneMode.Single);
                var canvas = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>(true)).First(item => item.isRootCanvas);
                camera = canvas.worldCamera;
                target = new RenderTexture(width, height, 24);
                target.Create();
                camera.targetTexture = target;
                camera.aspect = width / (float)height;
                var scaler = canvas.GetComponent<CanvasScaler>();
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Sqrt(width / scaler.referenceResolution.x * height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                var view = canvas.GetComponentInChildren<MonsterCodexView>(true);
                Assert.That(view.OpenDetail(new WorldSession(), "leafkit", "leafkit", null), Is.True);
                view.ApplyLayout();
                Canvas.ForceUpdateCanvases();
                var data = new SerializedObject(view);
                var bar = (RectTransform)data.FindProperty("_monsterTabs").objectReferenceValue;
                var buttons = data.FindProperty("_monsterTabButtons");
                Assert.That(bar.rect.height, Is.EqualTo(160f).Within(.1f), "The three tabs have a larger touch height.");
                Assert.That(bar.rect.width, Is.EqualTo(view.Frame.rect.width * .98f).Within(.2f));
                var labels = data.FindProperty("_monsterTabLabels");
                for (int i = 0; i < labels.arraySize; i++)
                    Assert.That(((Text)labels.GetArrayElementAtIndex(i).objectReferenceValue).resizeTextMaxSize, Is.EqualTo(36));
                var rectangles = Enumerable.Range(0, buttons.arraySize).Select(i =>
                    RelativeRect(bar, (RectTransform)((Button)buttons.GetArrayElementAtIndex(i).objectReferenceValue).transform)).ToArray();
                foreach (var rect in rectangles)
                {
                    Assert.That(rect.width, Is.GreaterThan(0));
                    Assert.That(rect.height, Is.GreaterThan(0));
                    Assert.That(rect.xMin, Is.GreaterThanOrEqualTo(bar.rect.xMin - 2));
                    Assert.That(rect.xMax, Is.LessThanOrEqualTo(bar.rect.xMax + 2));
                    Assert.That(rect.yMin, Is.GreaterThanOrEqualTo(bar.rect.yMin - 2));
                    Assert.That(rect.yMax, Is.LessThanOrEqualTo(bar.rect.yMax + 2));
                }
                Assert.That(rectangles[0].xMax, Is.LessThanOrEqualTo(rectangles[1].xMin + 2));
                Assert.That(rectangles[1].xMax, Is.LessThanOrEqualTo(rectangles[2].xMin + 2));
                Assert.That(rectangles[0].width, Is.EqualTo(rectangles[1].width).Within(1));
                Assert.That(rectangles[1].width, Is.EqualTo(rectangles[2].width).Within(1));
                var frame = view.Frame;
                var tabBounds = RelativeRect(frame, bar);
                var hpBounds = RelativeRect(frame, (RectTransform)data.FindProperty("_monsterHpBar").objectReferenceValue);
                var scroll = (ScrollRect)data.FindProperty("_detailScroll").objectReferenceValue;
                var contentBounds = RelativeRect(frame, (RectTransform)scroll.transform);
                Assert.That(tabBounds.Overlaps(hpBounds), Is.False, "Tabs do not cover the HP bar.");
                Assert.That(tabBounds.Overlaps(contentBounds), Is.False, "Tabs do not cover the scroll viewport.");
                view.Close();
            }
            finally
            {
                if (camera != null) { camera.targetTexture = null; camera.ResetAspect(); }
                if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                if (previous.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        private static Rect RelativeRect(RectTransform parent, RectTransform child)
        {
            var corners = new Vector3[4];
            child.GetWorldCorners(corners);
            var points = corners.Select(point => (Vector2)parent.InverseTransformPoint(point)).ToArray();
            return Rect.MinMaxRect(points.Min(point => point.x), points.Min(point => point.y),
                points.Max(point => point.x), points.Max(point => point.y));
        }
    }
}
