using System.Linq;
using System;
using System.IO;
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
    public sealed class GildedSigilAcceptanceTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private SceneSetup[] _previous;
        [SetUp] public void SetUp() => _previous = EditorSceneManager.GetSceneManagerSetup();
        [TearDown] public void TearDown()
        {
            if (_previous.Any(s => s.isLoaded && s.isActive)) EditorSceneManager.RestoreSceneManagerSetup(_previous);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void HomeAndCodexExposeOnlyTheThreeApprovedDestinations()
        {
            var scene = EditorSceneManager.OpenScene(Root + "/Scenes/Home/Home.unity");
            var docks = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CelestialNavigation>(true)).ToArray();
            Assert.That(docks.Length, Is.GreaterThanOrEqualTo(2));
            foreach (var dock in docks)
            {
                var buttons = new SerializedObject(dock).FindProperty("_buttons");
                Assert.That(buttons.arraySize, Is.EqualTo(3), dock.name);
                var captions = dock.GetComponentsInChildren<Text>(true).Select(t => t.text).ToArray();
                Assert.That(captions, Does.Contain("Home"));
                Assert.That(captions, Does.Contain("Adventure"));
                Assert.That(captions, Does.Contain("Codex"));
                Assert.That(captions, Does.Not.Contain("Companions"));
            }
        }

        [Test]
        public void CharacterSelectionRetainsIdentityFieldsAndApprovedAction()
        {
            var scene = EditorSceneManager.OpenScene(Root + "/Scenes/Character Creation/Character Creation.unity");
            var inputs = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<InputField>(true)).ToArray();
            Assert.That(inputs.Length, Is.EqualTo(2));
            var captions = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Text>(true)).Select(t => t.text).ToArray();
            Assert.That(captions, Does.Contain("Your adventurer"));
            Assert.That(captions, Does.Contain("Save & continue"));
        }

        [Test]
        public void AtlasRetainsCampaignAndOriginWithoutDedicatedCompanionsLauncher()
        {
            var scene = EditorSceneManager.OpenScene(Root + "/Scenes/World Map/World Map.unity");
            var nodes = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<WorldSelectionNodeView>(true)).ToArray();
            var catalog = RealmAdventureCatalog.Load();
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Worlds.Count(world => !world.IsEndless), Is.EqualTo(24));
            Assert.That(catalog.Worlds.Single(world => world.IsEndless).Id, Is.EqualTo("aevareth-origin-realm"));
            Assert.That(nodes.Select(node => node.Map), Is.EquivalentTo(catalog.Worlds));
            var buttons = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Button>(true)).ToArray();
            Assert.That(buttons.Where(b => b.name == "WorldSelectionCompanionsButton").Any(), Is.False);
            Assert.That(buttons.Single(b=>b.name=="MonsterCodexButton").gameObject.activeSelf,Is.True,"Keep the Atlas Codex destination.");
            Assert.That(buttons.Any(b=>b.name=="FieldCompanionsButton"&&b.gameObject.activeSelf),Is.False,"Do not restore the retired Companions launcher.");
        }

        [Test]
        public void AtlasMapReachesHeaderAndRemovedControlsStayHidden()
        {
            var scene=EditorSceneManager.OpenScene(Root+"/Scenes/World Map/World Map.unity");
            var owner=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<WorldMapScreen>(true)).Single();
            var view=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<WorldSelectionView>(true)).Single();
            var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"/Data/Adventure/Maps/verdant-reach.asset");
            owner.PreviewWorldSelection(map);Canvas.ForceUpdateCanvases();view.ApplyLayout();Canvas.ForceUpdateCanvases();
            var fields=new SerializedObject(view);
            foreach(var field in new[]{"_chromeHeader","_recenterButton"})
                Assert.That(fields.FindProperty(field).objectReferenceValue,Is.Null,field);
            var host=view.GetComponentInParent<RealmAdventureHost>(true);
            Assert.That(host,Is.Not.Null);
            var shop=fields.FindProperty("_gildedShopButton").objectReferenceValue as Button;
            Assert.That(fields.FindProperty("_realmJournalButton").objectReferenceValue,Is.Null);
            Assert.That(shop,Is.Not.Null);
            var header=(RectTransform)fields.FindProperty("_gildedHeader").objectReferenceValue;
            Assert.That(shop.transform.IsChildOf(header),Is.True);
            foreach(var name in new[]{"Atlas Header","WorldSelectionRecenterButton","Realm Journal Button","Gilded Realm Guide Element"})
            {
                var control=view.GetComponentsInChildren<Transform>(true).Single(t=>t.name==name);
                Assert.That(control.gameObject.activeSelf,Is.False,name);
            }
            view.SetCinematic(true);view.SetCinematic(false);
            foreach(var name in new[]{"Atlas Header","WorldSelectionRecenterButton","Realm Journal Button"})
                Assert.That(view.GetComponentsInChildren<Transform>(true).Single(t=>t.name==name).gameObject.activeSelf,Is.False,name);
            var viewport=((ScrollRect)fields.FindProperty("_worldScroll").objectReferenceValue).GetComponent<RectTransform>();
            var corners = new Vector3[4];
            header.GetWorldCorners(corners);
            float headerBottom = corners[0].y, headerTop = corners[1].y;
            ((RectTransform)view.transform).GetWorldCorners(corners);
            float frameTop = corners[1].y, frameHeight = frameTop - corners[0].y;
            Assert.That(headerTop, Is.EqualTo(frameTop).Within(.01f), "The shared header starts at the safe frame's top.");
            viewport.GetWorldCorners(corners);
            float expectedMapTop = frameTop - frameHeight * fields.FindProperty("_atlasMapTop").floatValue / 1672f;
            Assert.That(corners[1].y, Is.EqualTo(expectedMapTop).Within(.01f));
            Assert.That(corners[1].y, Is.LessThanOrEqualTo(headerBottom + .01f), "The Atlas viewport must leave the header controls clear.");
            var title=((Text)fields.FindProperty("_title").objectReferenceValue).rectTransform;
            var status=((Text)fields.FindProperty("_status").objectReferenceValue).rectTransform;
            var guide=((Image)fields.FindProperty("_chromeGuide").objectReferenceValue).rectTransform;
            Assert.That(title.anchoredPosition.x, Is.EqualTo(guide.rect.width * .51f).Within(.01f));
            Assert.That(status.anchoredPosition.x,Is.EqualTo(guide.rect.width*.5f).Within(.01f));
        }

        [Test]
        public void AtlasMonsterPortraitsHaveNoBackgroundCircles()
        {
            var scene=EditorSceneManager.OpenScene(Root+"/Scenes/World Map/World Map.unity");
            var view=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<WorldSelectionView>(true)).Single();
            var portraits=new SerializedObject(view).FindProperty("_portraits");
            Assert.That(portraits.arraySize,Is.EqualTo(5));
            for(int i=0;i<portraits.arraySize;i++)
            {
                var portrait=portraits.GetArrayElementAtIndex(i).objectReferenceValue as Image;
                Assert.That(portrait,Is.Not.Null);
                var well=portrait.transform.parent.GetComponent<Image>();
                Assert.That(well.enabled,Is.False,"The portrait must render directly on the guide panel.");
                var face=well.transform.Find("Portrait Circle Interior");
                Assert.That(face,Is.Null);
            }
        }

        [Test]
        public void AtlasCurrentPortraitArtworkFitsTheEnlargedSlots()
        {
            var scene = EditorSceneManager.OpenScene(Root + "/Scenes/World Map/World Map.unity");
            var owner = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<WorldMapScreen>(true)).Single();
            var view = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<WorldSelectionView>(true)).Single();
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/verdant-reach.asset");
            owner.PreviewWorldSelection(map, true);
            Canvas.ForceUpdateCanvases();
            view.ApplyLayout();
            Canvas.ForceUpdateCanvases();

            var fields = new SerializedObject(view);
            var portraits = fields.FindProperty("_portraits");
            var sprites = fields.FindProperty("_gildedGuideSprites");
            var bounds = fields.FindProperty("_gildedGuideRects");
            var guide = ((Image)fields.FindProperty("_chromeGuide").objectReferenceValue).rectTransform;
            var button = (Button)fields.FindProperty("_enterButton").objectReferenceValue;
            Assert.That(button.gameObject.activeSelf && button.interactable, Is.True);
            Assert.That(button.GetComponentInChildren<Text>(true).text, Is.EqualTo("Enter World"));

            var families = map.EncounterPool
                .Where(monster => monster != null && monster.Kind == MonsterKind.Wild && !monster.IsRetired)
                .Select(monster => monster.Id).Distinct().ToArray();
            Assert.That(families, Is.Not.Empty);
            Assert.That(families.Length, Is.LessThanOrEqualTo(portraits.arraySize));
            var sizing = MonsterStageSizing.Load();
            Assert.That(sizing, Is.Not.Null, "Atlas portraits use the shared saved sizing policy.");
            for (int i = 0; i < portraits.arraySize; i++)
            {
                var portrait = (Image)portraits.GetArrayElementAtIndex(i).objectReferenceValue;
                var well = (RectTransform)portrait.transform.parent;
                if (i >= families.Length)
                {
                    Assert.That(well.gameObject.activeSelf || portrait.enabled, Is.False, "Unused portrait slots stay hidden.");
                    Assert.That(portrait.sprite, Is.Null);
                    continue;
                }

                var sprite = map.EncounterPool.First(monster => monster != null && monster.Id == families[i]).Front;
                Assert.That(portrait.enabled && well.gameObject.activeSelf, Is.True);
                Assert.That(portrait.sprite, Is.SameAs(sprite));
                Assert.That(portrait.color, Is.EqualTo(Color.white), "An inspected known family shows its actual artwork.");
                int index = Enumerable.Range(0, sprites.arraySize)
                    .Single(j => sprites.GetArrayElementAtIndex(j).objectReferenceValue == sprite);
                Assert.That(sizing.TryGetForm(sprite, out _), Is.True, families[i] + " must use the shared monster bounds.");
                Rect fallback = bounds.GetArrayElementAtIndex(index).rectValue;
                Rect actual = sizing.VisibleBounds(sprite, fallback);
                Rect expected = MonsterSourcePixels.VisibleRect(sprite);
                Assert.That(actual.x, Is.EqualTo(expected.x).Within(.002f), families[i] + " visible left");
                Assert.That(actual.y, Is.EqualTo(expected.y).Within(.002f), families[i] + " visible bottom");
                Assert.That(actual.width, Is.EqualTo(expected.width).Within(.002f), families[i] + " visible width");
                Assert.That(actual.height, Is.EqualTo(expected.height).Within(.002f), families[i] + " visible height");

                Assert.That(well.rect.width, Is.EqualTo(well.rect.height).Within(.01f));
                Assert.That(well.rect.width, Is.InRange(guide.rect.height * .30f, guide.rect.height * .40f));
                Vector2 artMin = MonsterSilhouetteLayout.PaintedPoint(portrait, expected.min, well);
                Vector2 artMax = MonsterSilhouetteLayout.PaintedPoint(portrait, expected.max, well);
                Assert.That(artMin.x, Is.GreaterThanOrEqualTo(-.001f), families[i] + " left edge leaves its well");
                Assert.That(artMin.y, Is.GreaterThanOrEqualTo(-.001f), families[i] + " bottom edge leaves its well");
                Assert.That(artMax.x, Is.LessThanOrEqualTo(well.rect.width + .001f), families[i] + " right edge exceeds its well");
                Assert.That(artMax.y, Is.LessThanOrEqualTo(well.rect.height + .001f), families[i] + " top edge exceeds its well");
            }

            var tideglass = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/tideglass-coast.asset");
            owner.PreviewWorldSelection(tideglass);
            Assert.That(button.gameObject.activeSelf, Is.True);
            Assert.That(button.interactable, Is.False);
            Assert.That(button.GetComponentInChildren<Text>(true).text, Is.EqualTo("Locked"));
        }

        [Test]
        public void LoadingPresentationIsReusableWithoutAddingAScene()
        {
            Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Resources/Aevareth/UI/GildedLoading.prefab"), Is.Not.Null);
            Assert.That(EditorBuildSettings.scenes.Any(s => s.enabled && s.path.Contains("GildedLoading")), Is.False);
        }

        [TestCase(1080,1920)]
        [TestCase(1080,2400)]
        [TestCase(1920,1080)]
        public void LoadingFirstRenderFillsThePortraitAtEveryHostSize(int width,int height)
        {
            Assume.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(UnityEngine.Rendering.GraphicsDeviceType.Null));
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Resources/Aevareth/UI/GildedLoading.prefab");
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var cameraRoot=new GameObject("Loading first-frame camera",typeof(Camera));
            string path=Path.Combine(Path.GetTempPath(),"gilded-loading-"+Guid.NewGuid().ToString("N")+".png");
            Texture2D readback=null;
            var randomState = UnityEngine.Random.state;
            try
            {
                var camera=cameraRoot.GetComponent<Camera>();camera.orthographic=true;camera.cullingMask=1<<5;camera.transform.position=new Vector3(0,0,-10);
                var canvas=instance.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
                var backdrop = instance.GetComponentInChildren<WorldSceneBackdrop>(true);
                var cover = backdrop.Catalog.Entries.Single(entry => entry.WorldId == "aevareth");
                const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(WorldSceneBackdrop).GetField("_firstSceneId", privateInstance).SetValue(backdrop, cover.WorldId);
                typeof(WorldSceneBackdrop).GetMethod("OnEnable", privateInstance).Invoke(backdrop, null);
                Assert.That(backdrop.CurrentSceneId, Is.EqualTo(cover.WorldId));
                var painting = backdrop.GetComponentsInChildren<Image>(true).Single(image => image.enabled &&
                    image.sprite == cover.Background && image.GetComponentInParent<CanvasGroup>().alpha > 0f);
                var builder=Type.GetType("Aevareth.Editor.StartupSceneBuilder, Aevareth.Editor");
                var method=builder.GetMethod("RenderPreview",BindingFlags.Static|BindingFlags.NonPublic);
                method.Invoke(null, new object[] { canvas, camera, width, height, path, new Action(() =>
                {
                    instance.GetComponent<GildedLayout>().ApplyLayout();
                    Canvas.ForceUpdateCanvases();
                    var corners = new Vector3[4];
                    painting.rectTransform.GetWorldCorners(corners);
                    Vector3 min = camera.WorldToScreenPoint(corners[0]);
                    Vector3 max = camera.WorldToScreenPoint(corners[2]);
                    Assert.That(min.x, Is.LessThanOrEqualTo(1f));
                    Assert.That(min.y, Is.LessThanOrEqualTo(1f));
                    Assert.That(max.x, Is.GreaterThanOrEqualTo(width - 1f));
                    Assert.That(max.y, Is.GreaterThanOrEqualTo(height - 1f));
                }) });
                readback=new Texture2D(2,2);Assert.That(readback.LoadImage(File.ReadAllBytes(path)),Is.True);
                var left = readback.GetPixelBilinear(.05f, .75f);
                var right = readback.GetPixelBilinear(.95f, .75f);
                Assert.That(Mathf.Abs(left.r - right.r) + Mathf.Abs(left.g - right.g) + Mathf.Abs(left.b - right.b), Is.GreaterThan(.18f),
                    "The first loading frame shows world art at both sides of the screen.");
                float portraitWidth=Mathf.Min(width,height*941f/1672f);
                Color sample=readback.GetPixel(Mathf.RoundToInt(width*.5f+portraitWidth*.28f),Mathf.RoundToInt(height*.06f));
                Assert.That(sample.r,Is.GreaterThan(.65f),"The authored parchment plate remains behind loading progress.");
                Assert.That(sample.g,Is.GreaterThan(.55f));
            }
            finally{UnityEngine.Random.state=randomState;if(readback!=null)UnityEngine.Object.DestroyImmediate(readback);UnityEngine.Object.DestroyImmediate(instance);UnityEngine.Object.DestroyImmediate(cameraRoot);if(File.Exists(path))File.Delete(path);}
        }

        [Test]
        public void UndiscoveredGildedCodexSigilsStayConcealedAfterResize()
        {
            var scene=EditorSceneManager.OpenScene(Root+"/Scenes/Home/Home.unity");
            var view=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MonsterCodexView>(true)).Single();
            var session=new Aevareth.Adventure.WorldSession(Path.Combine(Path.GetTempPath(),"gilded-empty-"+Guid.NewGuid().ToString("N")+".json"));
            view.Open(session,"leafkit",null);view.SetFilter(string.Empty,-1,Aevareth.Adventure.CodexDiscovery.Undiscovered);
            var panel=view.GetComponentsInChildren<MonsterCardPanel>().First();
            ((RectTransform)panel.transform).sizeDelta=new Vector2(740,230);panel.FitPortrait();
            Assert.That(panel.GetComponentsInChildren<Image>(true).Where(i=>i.name=="Constellation Glyph"&&i.enabled).Any(),Is.False,"Undiscovered monsters must not reveal their element via the large sigil.");
            Assert.That(panel.GetComponentsInChildren<Text>().Any(t=>t.text=="???"),Is.True);
            view.Close();
        }

        [Test]
        public void GildedLayoutReactsWhenOnlyItsParentCanvasSizeChanges()
        {
            var root=new GameObject("Resize canvas",typeof(RectTransform),typeof(Canvas));
            var frame=new GameObject("Resize portrait",typeof(RectTransform));frame.transform.SetParent(root.transform,false);
            try
            {
                var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;
                var canvasRect=(RectTransform)root.transform;canvasRect.sizeDelta=new Vector2(1080,1920);
                var layout=root.AddComponent<GildedLayout>();var fields=new SerializedObject(layout);
                fields.FindProperty("_root").objectReferenceValue=frame.transform;fields.FindProperty("_canvas").objectReferenceValue=canvas;fields.ApplyModifiedPropertiesWithoutUndo();
                layout.ApplyLayout();Assert.That(frame.transform.localScale.x,Is.EqualTo(1).Within(.001));
                canvasRect.sizeDelta=new Vector2(540,960);layout.SendMessage("LateUpdate");
                Assert.That(frame.transform.localScale.x,Is.EqualTo(.5f).Within(.001),"The portrait's logical size stays constant while its display scale must respond to the parent.");
            }
            finally{UnityEngine.Object.DestroyImmediate(root);}
        }

        [Test]
        public void GildedAtlasDockAndSettingsAreReachableFromWorldSelection()
        {
            var scene=EditorSceneManager.OpenScene(Root+"/Scenes/World Map/World Map.unity");
            var owner=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<WorldMapScreen>(true)).Single();
            var selector=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<WorldSelectionView>(true)).Single();
            var first=selector.GetComponentsInChildren<WorldSelectionNodeView>(true).First();owner.PreviewWorldSelection(first.Map);
            foreach(var name in new[]{"HomeButton","AdventureDockButton","MonsterCodexButton","PresentationSettingsButton"})
            {
                var target=selector.GetComponentsInChildren<Button>().Single(b=>b.name==name);
                var queue=new System.Collections.Generic.Queue<Selectable>();var seen=new System.Collections.Generic.HashSet<Selectable>();queue.Enqueue(first.Button);
                while(queue.Count>0){var current=queue.Dequeue();if(current==null||!current.isActiveAndEnabled||!seen.Add(current))continue;var nav=current.navigation;foreach(var next in new[]{nav.selectOnUp,nav.selectOnDown,nav.selectOnLeft,nav.selectOnRight})if(next!=null)queue.Enqueue(next);}
                Assert.That(seen.Contains(target),Is.True,name+" must be reachable with the directional navigation graph.");
            }
        }
    }
}
