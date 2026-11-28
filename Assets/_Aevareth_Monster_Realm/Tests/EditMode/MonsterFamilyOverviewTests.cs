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
    public sealed class MonsterFamilyOverviewTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [SetUp]
        public void RequireIsolatedSession() => ValidationSession.RequireSafeStorage();

        [TestCase("Home/Home")]
        [TestCase("World Map/World Map")]
        public void SavedSharedViewsBindFamilyStoryAndHideItForUndiscoveredEntries(string path)
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/" + path + ".unity");
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                var serialized = new SerializedObject(view);
                var story = (Text)serialized.FindProperty("_familyStory").objectReferenceValue;
                var panel = (RectTransform)serialized.FindProperty("_familyStoryPanel").objectReferenceValue;
                var scroll = (ScrollRect)serialized.FindProperty("_detailScroll").objectReferenceValue;
                var habitatPanel = (RectTransform)serialized.FindProperty("_monsterHabitatPanel").objectReferenceValue;
                var habitat = (Text)serialized.FindProperty("_monsterHabitat").objectReferenceValue;
                var habitatArt = (Image)serialized.FindProperty("_monsterHabitatArt").objectReferenceValue;
                var notes = (Text)serialized.FindProperty("_detailBody").objectReferenceValue;
                Assert.That(story, Is.Not.Null, "The story text is authored and bound in the saved scene.");
                Assert.That(panel, Is.Not.Null, "The story panel is authored and bound in the saved scene.");
                Assert.That(habitatPanel, Is.Not.Null, "The habitat panel is authored in the saved scene.");
                Assert.That(habitat, Is.Not.Null, "The habitat text is authored in the saved scene.");
                Assert.That(habitatArt, Is.Not.Null, "The habitat artwork is authored in the saved scene.");
                Assert.That(story.transform.IsChildOf(panel), Is.True);
                Assert.That(panel.parent, Is.SameAs(scroll.content));
                Assert.That(habitatPanel.parent, Is.SameAs(scroll.content));
                Assert.That(habitat.transform.IsChildOf(habitatPanel), Is.True);
                Assert.That(habitatArt.transform.IsChildOf(habitatPanel), Is.True);

                var leafkit = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset");
                var aquafin = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/aquafin.asset");
                Assert.That(leafkit, Is.Not.Null);
                Assert.That(aquafin, Is.Not.Null);
                Assert.That(view.OpenDetail(new WorldSession(), "leafkit", "leafkit", null), Is.True);
                Assert.That(panel.gameObject.activeSelf, Is.True);
                Assert.That(story.text, Is.EqualTo(leafkit.FamilyDescription));
                Assert.That(habitatPanel.gameObject.activeSelf, Is.True);
                Assert.That(habitat.text, Does.Contain("Verdant Reach"));
                Assert.That(habitatArt.sprite, Is.Not.Null);

                view.SelectForm(1);
                Assert.That(panel.gameObject.activeSelf, Is.False, "Previewing an evolution opens its own tab and leaves the story on Overview.");
                Assert.That(habitatPanel.gameObject.activeSelf, Is.False, "Locked forms retain their existing unlock message.");
                Assert.That(notes.text, Does.Contain("Reach Lv."));
                view.SetTab(false);
                Assert.That(panel.gameObject.activeSelf, Is.True, "A locked evolution does not hide its discovered family story.");
                Assert.That(story.text, Is.EqualTo(leafkit.FamilyDescription));
                Assert.That(habitatPanel.gameObject.activeSelf, Is.True);
                view.SetTab(true);
                Assert.That(panel.gameObject.activeSelf, Is.False, "Story belongs to Overview only.");
                Assert.That(habitatPanel.gameObject.activeSelf, Is.False, "Habitat belongs to Overview only.");
                typeof(MonsterCodexView).GetMethod("ShowMonsterTab", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(view, new object[] { 2 });
                Assert.That(panel.gameObject.activeSelf, Is.False, "Story must stay hidden on Growth.");
                Assert.That(habitatPanel.gameObject.activeSelf, Is.False, "Habitat must stay hidden on Growth.");
                view.SetTab(false);
                Assert.That(panel.gameObject.activeSelf, Is.True);
                Assert.That(habitatPanel.gameObject.activeSelf, Is.True);
                view.Close();

                Assert.That(view.OpenDetail(new WorldSession(), "leafkit", "aquafin", null), Is.True);
                Assert.That(panel.gameObject.activeSelf, Is.False, "Undiscovered monsters cannot reveal family lore.");
                Assert.That(habitatPanel.gameObject.activeSelf, Is.False, "Undiscovered monsters cannot reveal habitats.");
                view.Close();
                Assert.That(view.OpenDetail(new WorldSession(), "aquafin", "aquafin", null), Is.True);
                Assert.That(panel.gameObject.activeSelf, Is.True);
                Assert.That(story.text, Is.EqualTo(aquafin.FamilyDescription), "Switching monsters must refresh family lore.");
                view.Close();
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase(360, 640)]
        [TestCase(720, 1280)]
        [TestCase(1080, 2400)]
        public void FamilyStoriesFitAndOverviewRemainsScrollableAtPortraitSizes(int width, int height)
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            RenderTexture target = null;
            Camera camera = null;
            try
            {
                var scene = EditorSceneManager.OpenScene(Root + "Scenes/Home/Home.unity", OpenSceneMode.Single);
                var canvas = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>(true)).First(item => item.isRootCanvas);
                camera = canvas.worldCamera;
                Assert.That(camera, Is.Not.Null);
                target = new RenderTexture(width, height, 24);
                target.Create();
                camera.targetTexture = target;
                camera.aspect = width / (float)height;
                var scaler = canvas.GetComponent<CanvasScaler>();
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Sqrt(width / scaler.referenceResolution.x * height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                canvas.GetComponent<HomeLayout>()?.ApplyLayout();
                canvas.GetComponent<HomeHubScreen>()?.ApplyLayout();
                var view = canvas.GetComponentInChildren<MonsterCodexView>(true);
                Assert.That(view.OpenDetail(new WorldSession(), "leafkit", "leafkit", null), Is.True);
                var serialized = new SerializedObject(view);
                var story = (Text)serialized.FindProperty("_familyStory").objectReferenceValue;
                var panel = (RectTransform)serialized.FindProperty("_familyStoryPanel").objectReferenceValue;
                var grid = (RectTransform)serialized.FindProperty("_statsGrid").objectReferenceValue;
                var notes = (RectTransform)serialized.FindProperty("_monsterFieldNotesPanel").objectReferenceValue;
                var scroll = (ScrollRect)serialized.FindProperty("_detailScroll").objectReferenceValue;
                var notesText = (Text)serialized.FindProperty("_detailBody").objectReferenceValue;
                var habitat = (RectTransform)serialized.FindProperty("_monsterHabitatPanel").objectReferenceValue;
                var habitatText = (Text)serialized.FindProperty("_monsterHabitat").objectReferenceValue;
                var monsters = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" })
                    .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<MonsterDefinition>).ToArray();
                foreach (var monster in monsters)
                {
                    story.text = monster.FamilyDescription;
                    view.ApplyLayout();
                    Canvas.ForceUpdateCanvases();
                    Rect text = RelativeRect(panel, story.rectTransform);
                    Assert.That(text.xMin, Is.GreaterThanOrEqualTo(panel.rect.xMin - 2), monster.Id);
                    Assert.That(text.xMax, Is.LessThanOrEqualTo(panel.rect.xMax + 2), monster.Id);
                    Assert.That(text.yMin, Is.GreaterThanOrEqualTo(panel.rect.yMin - 2), monster.Id);
                    Assert.That(text.yMax, Is.LessThanOrEqualTo(panel.rect.yMax + 2), monster.Id);
                    Assert.That(story.preferredHeight, Is.LessThanOrEqualTo(story.rectTransform.rect.height + 2),
                        monster.Id + " story text must fit its authored region.");
                    Rect storyBounds = RelativeRect(scroll.content, panel), gridBounds = RelativeRect(scroll.content, grid);
                    Assert.That(storyBounds.yMin, Is.GreaterThanOrEqualTo(gridBounds.yMax - 2), "Story and stats must not overlap.");
                }
                scroll.verticalNormalizedPosition = 0;
                Canvas.ForceUpdateCanvases();
                Assert.That(RelativeRect(scroll.viewport, notes).Overlaps(scroll.viewport.rect), Is.True,
                    "The final field notes remain reachable.");
                Assert.That(RelativeRect(scroll.viewport, habitat).Overlaps(scroll.viewport.rect), Is.True,
                    "The habitat remains reachable beside field notes.");
                Rect habitatBounds = RelativeRect(scroll.content, habitat);
                Rect notesBounds = RelativeRect(scroll.content, notes);
                Rect notesTextBounds = RelativeRect(scroll.content, notesText.rectTransform);
                Assert.That(habitatBounds.xMax, Is.LessThanOrEqualTo(notesBounds.xMin + 2), "Habitat and field notes must not overlap.");
                Assert.That(notesTextBounds.xMin, Is.GreaterThanOrEqualTo(notesBounds.xMin - 2));
                Assert.That(notesTextBounds.xMax, Is.LessThanOrEqualTo(notesBounds.xMax + 2));
                Assert.That(notesTextBounds.yMin, Is.GreaterThanOrEqualTo(notesBounds.yMin - 2));
                Assert.That(notesTextBounds.yMax, Is.LessThanOrEqualTo(notesBounds.yMax + 2));
                Assert.That(notesText.preferredHeight, Is.LessThanOrEqualTo(notesText.rectTransform.rect.height + 2),
                    "Field notes must fit their authored region.");
                Rect habitatTextBounds = RelativeRect(habitat, habitatText.rectTransform);
                Assert.That(habitatTextBounds.xMin, Is.GreaterThanOrEqualTo(habitat.rect.xMin - 2));
                Assert.That(habitatTextBounds.xMax, Is.LessThanOrEqualTo(habitat.rect.xMax + 2));
                Assert.That(habitatTextBounds.yMin, Is.GreaterThanOrEqualTo(habitat.rect.yMin - 2));
                Assert.That(habitatTextBounds.yMax, Is.LessThanOrEqualTo(habitat.rect.yMax + 2));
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
