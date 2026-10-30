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
    public sealed class AuditFixesPresentationTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";

        [Test]
        public void SmallPhoneExplorationKeepsRoadGuidesHiddenAndVisibleBalanceReadable()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "/Scenes/World Map/World Map.unity");
            RenderTexture target = null;
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var canvas = screen.GetComponent<Canvas>();
                var camera = canvas.worldCamera;
                target = new RenderTexture(360, 640, 24); target.Create();
                camera.targetTexture = target; camera.aspect = 360f / 640f;
                var scaler = canvas.GetComponent<CanvasScaler>(); scaler.enabled = false;
                canvas.scaleFactor = Mathf.Sqrt(360f / scaler.referenceResolution.x * 640f / scaler.referenceResolution.y);
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/verdant-reach.asset");
                screen.PreviewMap(map);
                var field = screen.GetComponentsInChildren<AdventureFieldView>(true).Single();
                Canvas.ForceUpdateCanvases(); field.ApplyLayout(); Canvas.ForceUpdateCanvases();
                var fields = new SerializedObject(field);
                var title = (Text)fields.FindProperty("_locationTitle").objectReferenceValue;
                var status = (Text)fields.FindProperty("_status").objectReferenceValue;
                var feedback = (RectTransform)fields.FindProperty("_feedbackRoot").objectReferenceValue;
                var navigation = (RectTransform)fields.FindProperty("_navigation").objectReferenceValue;
                var journal = (Button)fields.FindProperty("_objectiveButton").objectReferenceValue;
                var header = ((RectTransform)fields.FindProperty("_gildedHeader").objectReferenceValue).GetComponent<CelestialHeader>();
                var balance = (Text)new SerializedObject(header).FindProperty("_coinBalance").objectReferenceValue;
                // Road-only exploration retains its internal readout, but displays no text-guide footer.
                field.ShowFeedback("Tap GO NEXT to continue your adventure.");field.ApplyLayout();Canvas.ForceUpdateCanvases();
                Assert.That(status.text, Is.EqualTo("Tap GO NEXT to continue your adventure."));
                AssertRoadGuidesHidden();
                Assert.That(balance.gameObject.activeInHierarchy, Is.True, "Measure an authored label that the player can actually see.");
                balance.cachedTextGenerator.Invalidate();balance.SetAllDirty();Canvas.ForceUpdateCanvases();
                float pixelsPerUnit = Bounds(balance.rectTransform).height / balance.rectTransform.rect.height;
                float fontPixels = balance.cachedTextGenerator.fontSizeUsedForBestFit / balance.pixelsPerUnit * pixelsPerUnit;
                TestContext.WriteLine(balance.name + " actual font pixels=" + fontPixels);
                Assert.That(fontPixels, Is.GreaterThanOrEqualTo(12f - .01f), "The visible balance must remain readable on a 360px phone.");
                Assert.That(balance.preferredHeight, Is.LessThanOrEqualTo(balance.rectTransform.rect.height + 1));
                Assert.That(journal.IsActive() && journal.IsInteractable(), Is.True);
                Assert.That(navigation.GetComponentsInChildren<Button>(), Has.Length.EqualTo(3));
                AssertOnPhone((RectTransform)journal.transform);
                AssertOnPhone(navigation);
                Assert.That(Bounds((RectTransform)journal.transform).Overlaps(Bounds(navigation)), Is.False);
                var next = map.Nodes.First(node => node.Id != map.Nodes[0].Id && !string.IsNullOrEmpty(node.Title));
                field.SetFocusedNode(next.Id);
                Assert.That(title.text, Does.Contain(next.Title), "Focus still updates the retained location readout.");
                AssertRoadGuidesHidden();
                field.ClearFocusedNode(next.Id);
                Assert.That(title.text, Does.Contain(map.Nodes[0].Title));
                foreach (string guid in AssetDatabase.FindAssets("t:MapDefinition", new[] { Root + "/Data/Adventure/Maps" }))
                {
                    var realm = AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                    screen.PreviewMap(realm); field.ApplyLayout();
                    var longest = realm.Nodes.OrderByDescending(node => node.Title.Length).First();
                    field.SetFocusedNode(longest.Id);
                    field.ShowFeedback("Flampio · 1234/1234 HP. You are at " + longest.Title + ". Tap the glowing NEXT stop.");
                    field.ApplyLayout();Canvas.ForceUpdateCanvases();
                    Assert.That(title.text, Does.Contain(longest.Title));
                    AssertRoadGuidesHidden();
                }

                void AssertRoadGuidesHidden()
                {
                    Assert.That(feedback.gameObject.activeSelf, Is.False);
                    Assert.That(field.GetComponentsInChildren<Transform>().Any(t =>
                        t.name == "Field Location Nameplate" || t.name == "Field Location Title" || t.name == "Field Location Type"), Is.False);
                }

                void AssertOnPhone(RectTransform rect)
                {
                    Rect bounds = Bounds(rect);
                    Assert.That(bounds.width, Is.GreaterThan(0));Assert.That(bounds.height, Is.GreaterThan(0));
                    Assert.That(bounds.xMin, Is.GreaterThanOrEqualTo(-.5f));Assert.That(bounds.yMin, Is.GreaterThanOrEqualTo(-.5f));
                    Assert.That(bounds.xMax, Is.LessThanOrEqualTo(target.width + .5f));Assert.That(bounds.yMax, Is.LessThanOrEqualTo(target.height + .5f));
                }

                Rect Bounds(RectTransform rect)
                {
                    var corners = new Vector3[4]; rect.GetWorldCorners(corners);
                    Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); if (target != null) { target.Release(); Object.DestroyImmediate(target); } }
        }

        [Test]
        public void LegacyBattlePreviewRestoresOneOpaqueFullscreenBackdropAndKeepsItBehindTheItemDrawer()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "/Scenes/Battle/Battle.unity");
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/verdant-reach.asset");
                var player = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "/Data/Adventure/Monsters/flampio.asset");
                var enemy = map.EncounterPool[0];
                for (int repeat = 0; repeat < 3; repeat++) screen.PreviewBattle(map, enemy, player, true);
                Assert.That(screen.GetComponentsInChildren<Image>().Count(image=>image.enabled&&image.sprite==map.BattleArt),Is.EqualTo(1),"Render the arena painting once.");
                var images = screen.GetComponentsInChildren<Image>(true).Where(image => image.name == "Battle Environment").ToArray();
                Assert.That(images, Has.Length.EqualTo(1), "A saved scene missing its outer painting must recover once at the presentation boundary.");
                var backdrop = images[0];
                Assert.That(backdrop.sprite, Is.SameAs(map.BattleArt));
                Assert.That(backdrop.enabled && backdrop.gameObject.activeInHierarchy, Is.True);
                Assert.That(backdrop.color.a, Is.EqualTo(1));
                Assert.That(backdrop.raycastTarget, Is.False);
                Assert.That(backdrop.transform.GetSiblingIndex(), Is.LessThan(screen.transform.Find("Portrait Content").GetSiblingIndex()));
                var frame = new SerializedObject(screen.GetComponent<PortraitFrame>());
                Assert.That(frame.FindProperty("_background").objectReferenceValue, Is.SameAs(backdrop.rectTransform));
                var drawer = screen.GetComponent<BattleItemView>();
                drawer.Preview(new WorldSession(), new BattleState(player, enemy, false, 0));
                screen.GetComponent<BattleStageLayout>().RefreshItemDrawerLayout();
                Assert.That(drawer.IsOpen, Is.True);
                Assert.That(backdrop.enabled && backdrop.color.a > .99f, Is.True,
                    "Item targeting must retain the outer terrain when its foreground painting is hidden.");
                drawer.Close();
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
