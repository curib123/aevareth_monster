using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class HomeHubSceneTests
    {
        private SceneSetup[] _previous;
        private Canvas _canvas;

        [SetUp]
        public void OpenHome()
        {
            _previous = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity", OpenSceneMode.Single);
            _canvas = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>()).Single();
        }

        [TearDown]
        public void RestoreScenes()
        {
            if (_previous.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path))) EditorSceneManager.RestoreSceneManagerSetup(_previous);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void HomeStartsWithTheInlineMonsterCollectionWithoutLoadingAProfile()
        {
            Assert.That(Find("Home Hub").gameObject.activeSelf, Is.True);
            Assert.That(Find("Lanternroot Farm"), Is.Null);
            Assert.That(Find("Monster Collection").GetComponent<ScrollRect>().horizontal, Is.True);
            var priorRoot = AppRoot.Instance;
            Find("HomeButton").GetComponent<Button>().onClick.Invoke();
            Assert.That(AppRoot.Instance, Is.SameAs(priorRoot), "Home presentation does not create a profile.");
        }

        [Test]
        public void HomeReplacesTheOldHiddenPartyComposition()
        {
            Assert.That(Find("Home Hub"), Is.Not.Null);
            Assert.That(_canvas.transform.Find("Safe Area"), Is.Null, "Remove the obsolete inactive Home surface.");
            Assert.That(Find("Saved Party Panel"), Is.Null);
            Assert.That(Find("Hub Navigation"), Is.Not.Null);
            Assert.That(Find("Settings Launch Slot"), Is.Not.Null);
            Assert.That(_canvas.GetComponent<HomeScreen>(), Is.Not.Null);
            Assert.That(_canvas.GetComponent<SanctuaryScreen>(), Is.Null);
            Assert.That(_canvas.GetComponentsInChildren<CompanionCollectionView>(true).Length, Is.EqualTo(1));
            Assert.That(_canvas.GetComponentsInChildren<MonsterCodexView>(true).Length, Is.EqualTo(1));
        }

        [Test]
        public void RestHasAReadablePhoneTouchTargetAndDoesNotCoverAnyCompanionName()
        {
            Camera camera=_canvas.worldCamera;var previousTarget=camera.targetTexture;float aspect=camera.aspect;
            CanvasScaler scaler=_canvas.GetComponent<CanvasScaler>();bool enabled=scaler.enabled;float scale=_canvas.scaleFactor;
            var target=new RenderTexture(360,640,24);
            try
            {
                target.Create();camera.targetTexture=target;camera.aspect=360f/640;scaler.enabled=false;
                _canvas.scaleFactor=Mathf.Sqrt(360f/scaler.referenceResolution.x*640f/scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();_canvas.GetComponent<HomeLayout>().ApplyLayout();Canvas.ForceUpdateCanvases();
                Assert.That(camera.pixelWidth,Is.EqualTo(360));Assert.That(camera.pixelHeight,Is.EqualTo(640));
                var rest=Find("Realm Rest Button").GetComponent<Button>();Rect hit=PixelBounds((RectTransform)rest.transform);
                Assert.That(hit.height,Is.GreaterThanOrEqualTo(44),"The actual 360x640 Rest hit region must be at least 44 pixels high.");
                Assert.That(rest.targetGraphic.raycastTarget,Is.True);
                Assert.That(Find("Realm Journal Button").GetComponent<Button>().targetGraphic.raycastTarget,Is.True,"Keep the existing Journal hit-target repair.");
                var label=rest.GetComponentInChildren<Text>();
                label.cachedTextGenerator.Invalidate();label.SetAllDirty();Canvas.ForceUpdateCanvases();
                float transformPixelsPerUnit=PixelBounds(label.rectTransform).height/label.rectTransform.rect.height;
                Assert.That(label.pixelsPerUnit,Is.GreaterThan(0));
                // UGUI's TextGenerator applies TextGenerationSettings.scaleFactor=pixelsPerUnit.
                // As Text.OnPopulateMesh does for generated vertices, divide out that generation
                // scale before projecting to actual target pixels; otherwise phone scale is applied twice.
                float generatedFontPixels=label.cachedTextGenerator.fontSizeUsedForBestFit;
                float renderedFontPixels=generatedFontPixels/label.pixelsPerUnit*transformPixelsPerUnit;
                TestContext.WriteLine("REST_PHONE_FONT rect="+label.rectTransform.rect.size+" configured="+label.fontSize+" fit="+label.resizeTextMinSize+".."+label.resizeTextMaxSize+
                    " generated="+generatedFontPixels+" generationScale="+label.pixelsPerUnit+" targetScale="+transformPixelsPerUnit+" actualPixels="+renderedFontPixels);
                Assert.That(renderedFontPixels,Is.GreaterThanOrEqualTo(12),"Rest stays legible on the small phone.");
                var home=new UnityEditor.SerializedObject(_canvas.GetComponent<HomeScreen>());
                var title=home.FindProperty("_starterName").objectReferenceValue as Text;Assert.That(title,Is.Not.Null);
                var definitions=home.FindProperty("_monsterCatalog");
                for(int i=0;i<definitions.arraySize;i++)
                {
                    var monster=definitions.GetArrayElementAtIndex(i).objectReferenceValue as Aevareth.Adventure.MonsterDefinition;if(monster==null)continue;
                    title.text=monster.DisplayName;title.SetAllDirty();Canvas.ForceUpdateCanvases();
                    // Preferred width bounds the visible glyphs. A wrapping/fitted title cannot
                    // extend farther than its allocated text area; compare its actual ink region.
                    Rect textRect=title.rectTransform.rect;float glyphWidth=Mathf.Min(title.preferredWidth,textRect.width);
                    float left=title.alignment==TextAnchor.MiddleLeft||title.alignment==TextAnchor.UpperLeft||title.alignment==TextAnchor.LowerLeft?textRect.xMin:
                        title.alignment==TextAnchor.MiddleRight||title.alignment==TextAnchor.UpperRight||title.alignment==TextAnchor.LowerRight?textRect.xMax-glyphWidth:textRect.center.x-glyphWidth*.5f;
                    Vector2 min=RectTransformUtility.WorldToScreenPoint(camera,title.rectTransform.TransformPoint(new Vector3(left,textRect.yMin,0)));
                    Vector2 max=RectTransformUtility.WorldToScreenPoint(camera,title.rectTransform.TransformPoint(new Vector3(left+glyphWidth,textRect.yMax,0)));
                    Assert.That(Rect.MinMaxRect(min.x,min.y,max.x,max.y).Overlaps(hit),Is.False,monster.DisplayName+" glyph area must stay clear of Rest.");
                }
                Rect PixelBounds(RectTransform rect)
                {
                    var corners=new Vector3[4];rect.GetWorldCorners(corners);
                    Vector2 min=RectTransformUtility.WorldToScreenPoint(camera,corners[0]),max=RectTransformUtility.WorldToScreenPoint(camera,corners[2]);
                    return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
                }
            }
            finally{camera.targetTexture=previousTarget;camera.aspect=aspect;_canvas.scaleFactor=scale;scaler.enabled=enabled;target.Release();Object.DestroyImmediate(target);}
        }

        private Transform Find(string name) => _canvas.GetComponentsInChildren<Transform>(true).FirstOrDefault(item => item.name == name);

        [TestCase(360, 640)]
        [TestCase(1080, 1920)]
        [TestCase(1080, 2400)]
        [TestCase(1536, 2048)]
        [TestCase(1920, 1080)]
        public void HubControlsStayInsideTheSafePortraitAndDoNotOverlap(int width, int height)
        {
            Camera camera = _canvas.worldCamera;
            var target = new RenderTexture(width, height, 24);
            try
            {
                camera.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                _canvas.GetComponent<HomeLayout>().ApplyLayout();
                Canvas.ForceUpdateCanvases();
                var safe = Find("Hub Safe Area") as RectTransform;
                Assert.That(safe, Is.Not.Null);
                Rect header = Bounds("Hub Header"), quest = Bounds("Realm Journal Button"), action = Bounds("ExploreButton"), dock = Bounds("Hub Navigation");
                Rect collection = Bounds("Monster Collection Panel"), nameplate = Bounds("Companion Nameplate");
                var journal=Find("Realm Journal Button").GetComponent<Button>();var rest=Find("Realm Rest Button").GetComponent<Button>();
                Assert.That(_canvas.GetComponent<RealmAdventureHost>(),Is.Not.Null);
                Assert.That(journal.targetGraphic.raycastTarget&&rest.targetGraphic.raycastTarget,Is.True);
                Rect restBounds=Bounds("Realm Rest Button");Assert.That(restBounds.width,Is.GreaterThan(0));Assert.That(restBounds.height,Is.GreaterThan(0));
                Assert.That(nameplate.Contains(restBounds.min)&&nameplate.Contains(restBounds.max),Is.True,"The Rest hit region stays in its nameplate without covering adjacent controls.");
                Rect available = new Rect(Vector2.zero, safe.rect.size);
                foreach (Rect control in new[] { header, quest, action, dock })
                {
                    Assert.That(control.xMin, Is.GreaterThanOrEqualTo(-1f));
                    Assert.That(control.yMin, Is.GreaterThanOrEqualTo(-1f));
                    Assert.That(control.xMax, Is.LessThanOrEqualTo(available.xMax + 1f));
                    Assert.That(control.yMax, Is.LessThanOrEqualTo(available.yMax + 1f));
                }
                Assert.That(header.Overlaps(quest) || quest.Overlaps(action) || action.Overlaps(dock), Is.False);
                Assert.That(nameplate.Overlaps(collection), Is.False, "The HP plaque must remain clear of the collection heading on compact hosts.");
                Rect Bounds(string name)
                {
                    var found=Find(name) as RectTransform;Assert.That(found,Is.Not.Null,"Missing visible native control: "+name);
                    var corners = new Vector3[4]; found.GetWorldCorners(corners);
                    Vector2 min = safe.InverseTransformPoint(corners[0]); min += safe.rect.size * .5f;
                    Vector2 max = safe.InverseTransformPoint(corners[2]); max += safe.rect.size * .5f;
                    return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                }
            }
            finally { camera.targetTexture = null; Object.DestroyImmediate(target); }
        }
    }
}
