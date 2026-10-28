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
        public void SmallPhoneExplorationProvidesReadableCurrentAndFocusedLocationFeedback()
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
                // The compact idle strip intentionally has no status glyphs. Measure
                // readable feedback while a real message is shown and laid out.
                field.ShowFeedback("Tap GO NEXT to continue your adventure.");field.ApplyLayout();Canvas.ForceUpdateCanvases();
                foreach (var text in new[] { title, status })
                {
                    text.cachedTextGenerator.Invalidate(); text.SetAllDirty(); Canvas.ForceUpdateCanvases();
                    float pixelsPerUnit = Bounds(text.rectTransform).height / text.rectTransform.rect.height;
                    float fontPixels = text.cachedTextGenerator.fontSizeUsedForBestFit / text.pixelsPerUnit * pixelsPerUnit;
                    TestContext.WriteLine(text.name + " actual font pixels=" + fontPixels + " text=" + text.text);
                    Assert.That(fontPixels, Is.GreaterThanOrEqualTo(12), "Navigation feedback must remain readable on a 360px phone.");
                    Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(text.rectTransform.rect.height + 1), "The complete guidance must fit.");
                }
                var next = map.Nodes.First(node => node.Id != map.Nodes[0].Id && !string.IsNullOrEmpty(node.Title));
                field.SetFocusedNode(next.Id);
                Assert.That(title.text, Does.Contain(next.Title), "A keyboard/touch inspected map caption must also have a fixed readable readout.");
                field.ClearFocusedNode(next.Id);
                Assert.That(title.text, Does.Contain(map.Nodes[0].Title));
                foreach (string guid in AssetDatabase.FindAssets("t:MapDefinition", new[] { Root + "/Data/Adventure/Maps" }))
                {
                    var realm = AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                    screen.PreviewMap(realm); field.ApplyLayout();
                    var longest = realm.Nodes.OrderByDescending(node => node.Title.Length).First();
                    field.SetFocusedNode(longest.Id);
                    field.ShowFeedback("Flampio · 1234/1234 HP. You are at " + longest.Title + ". Tap the glowing NEXT stop.");
                    field.ApplyLayout();title.SetAllDirty(); status.SetAllDirty(); Canvas.ForceUpdateCanvases();
                    Assert.That(title.text, Does.Contain(longest.Title));
                    Assert.That(title.preferredHeight, Is.LessThanOrEqualTo(title.rectTransform.rect.height + 1), realm.Id + " full location title");
                    Assert.That(status.preferredHeight, Is.LessThanOrEqualTo(status.rectTransform.rect.height + 1), realm.Id + " full navigation guidance");
                }
                var action = (Button)fields.FindProperty("_exploreButton").objectReferenceValue;
                Assert.That(Bounds((RectTransform)fields.FindProperty("_feedbackRoot").objectReferenceValue).Overlaps(Bounds((RectTransform)action.transform)), Is.False);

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
