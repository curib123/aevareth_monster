using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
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
        public void HomeRetainsAutomaticRecoveryWithoutManualRestControls()
        {
            Assert.That(_canvas.GetComponentsInChildren<Button>(true).Any(button=>button.name=="Realm Rest Button"),Is.False);
            Assert.That(_canvas.GetComponentsInChildren<MonsterRestCollection>(true),Has.Length.EqualTo(1));
            Assert.That(Find("Realm Journal Button").GetComponent<Button>().targetGraphic.raycastTarget,Is.True);
        }

        [Test]
        public void AuthoredSleepControlTogglesTheActiveCompanionAndKeepsDetailsSeparate()
        {
            var hub = _canvas.GetComponent<HomeHubScreen>();
            var control = Find("Home Sleep Toggle")?.GetComponent<Button>();
            Assert.That(control, Is.Not.Null);
            var data = new SerializedObject(hub);
            Assert.That(data.FindProperty("_sleepButton").objectReferenceValue, Is.SameAs(control));
            Assert.That(control.targetGraphic, Is.Not.Null);
            Assert.That(control.targetGraphic.raycastTarget, Is.True);
            Assert.That(control.transform.IsChildOf(Find("Companion Nameplate")), Is.False);
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
            string path = Path.Combine(Path.GetTempPath(), "home-sleep-" + System.Guid.NewGuid().ToString("N") + ".json");
            File.WriteAllText(path, "{\"version\":11,\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":20}]}");
            var session = new WorldSession(path);
            hub.RefreshParty(session, monster);
            Assert.That(session.IsMonsterSleeping(monster), Is.False);
            Assert.That(control.transform.Find("Sleep Icon").GetComponent<Image>().sprite.name, Is.EqualTo("nav_art_sleep"));
            Assert.That(control.transform.Find("Sleep Glyph").GetComponent<Text>().enabled, Is.False);
            control.onClick.Invoke();
            Assert.That(session.IsMonsterSleeping(monster), Is.True);
            Assert.That(session.CanBattleWith(monster.Id, monster.Id, new[] { monster }), Is.False);
            Assert.That(control.GetComponentsInChildren<Text>().Any(label => label.text == "Wake"), Is.True);
            control.onClick.Invoke();
            Assert.That(session.IsMonsterSleeping(monster), Is.False);
            Assert.That(session.CanBattleWith(monster.Id, monster.Id, new[] { monster }), Is.True);
            Assert.That(control.GetComponentsInChildren<Text>().Any(label => label.text == "Sleep"), Is.True);
        }

        [TestCase(0)]
        [TestCase(36)]
        [TestCase(72)]
        public void HomeHealthPanelShowsTheActiveMonstersActualHealth(int hp)
        {
            string path = Path.Combine(Path.GetTempPath(), "aevareth-home-hp-" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                File.WriteAllText(path, "{\"version\":11,\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":" + hp + "}]}");
                var session = new WorldSession(path);
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
                Assert.That(monster, Is.Not.Null);
                var hub = _canvas.GetComponent<HomeHubScreen>();
                hub.RefreshParty(session, monster);
                var bar = Find("Home HP Fill")?.GetComponent<Image>();
                Assert.That(bar, Is.Not.Null, "The saved Home panel must contain its authored health bar.");
                Assert.That(bar.gameObject.activeInHierarchy, Is.True);
                Assert.That(bar.type, Is.EqualTo(Image.Type.Filled));
                int maximum = session.Progress.GetMonsterStats(monster).MaxHp;
                Assert.That(bar.fillAmount, Is.EqualTo(session.Progress.GetMonsterHp(monster) / (float)maximum).Within(.001f));
                var label = Find("Gilded Hero Health").GetComponent<Text>();
                Assert.That(label.text, Is.EqualTo(session.Progress.GetMonsterHp(monster) + "/" + maximum + " HP"));
                Assert.That(Find("Companion Nameplate").GetComponent<Button>().onClick.GetPersistentEventCount(), Is.GreaterThan(0));
            }
            finally { if (File.Exists(path)) File.Delete(path); }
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
                Rect sleep = Bounds("Home Sleep Toggle");
                var journal=Find("Realm Journal Button").GetComponent<Button>();
                Assert.That(_canvas.GetComponent<RealmAdventureHost>(),Is.Not.Null);
                Assert.That(journal.targetGraphic.raycastTarget,Is.True);
                Rect available = new Rect(Vector2.zero, safe.rect.size);
                foreach (Rect control in new[] { header, quest, action, dock, sleep })
                {
                    Assert.That(control.xMin, Is.GreaterThanOrEqualTo(-1f));
                    Assert.That(control.yMin, Is.GreaterThanOrEqualTo(-1f));
                    Assert.That(control.xMax, Is.LessThanOrEqualTo(available.xMax + 1f));
                    Assert.That(control.yMax, Is.LessThanOrEqualTo(available.yMax + 1f));
                }
                Assert.That(header.Overlaps(quest) || quest.Overlaps(action) || action.Overlaps(dock), Is.False);
                Assert.That(nameplate.Overlaps(collection), Is.False, "The HP plaque must remain clear of the collection heading on compact hosts.");
                Assert.That(sleep.Overlaps(nameplate) || sleep.Overlaps(collection), Is.False, "The sleep control must not cover companion controls.");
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

    public sealed class SharedMonsterHealthPanelTests
    {
        private const string PrefabPath = "Assets/_Aevareth_Monster_Realm/Prefabs/UI/Shared/MonsterHealthPanel.prefab";
        private const string SceneRoot = "Assets/_Aevareth_Monster_Realm/Scenes/";

        [TestCase("Home/Home.unity", true)]
        [TestCase("Battle/Battle.unity", false)]
        public void SavedScreensReferenceTheSameAuthoredHealthPanelPrefab(string path, bool home)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(prefab, Is.Not.Null, "The shared monster health panel prefab must exist.");
            var scene = EditorSceneManager.OpenPreviewScene(SceneRoot + path);
            try
            {
                var objects = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true));
                var owners = objects.Select(item => home ? (Component)item.GetComponent<HomeHubScreen>() : item.GetComponent<BattleScreen>())
                    .Where(item => item != null).ToArray();
                Assert.That(owners, Has.Length.EqualTo(1), path);
                var data = new SerializedObject(owners[0]);
                var names = home ? new[] { "_monsterHealthPanel" } : new[] { "_playerHealthPanel", "_enemyHealthPanel" };
                var instances = names.Select(name =>
                {
                    var field = data.FindProperty(name);
                    Assert.That(field, Is.Not.Null, path + " / " + name);
                    var panel = field.objectReferenceValue as Component;
                    Assert.That(panel, Is.Not.Null, path + " / " + name);
                    Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(panel.gameObject), Is.SameAs(prefab), path + " / " + name);
                    Assert.That(PrefabUtility.IsPartOfPrefabInstance(panel.gameObject), Is.True, path + " / " + name);
                    return panel;
                }).ToArray();
                Assert.That(instances.Distinct().Count(), Is.EqualTo(names.Length), "Each fighter has its own instance.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void SharedPrefabBindsIdentityAndUpdatesHealthAndElement()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(prefab, Is.Not.Null, "The shared monster health panel prefab must exist.");
            var instance = Object.Instantiate(prefab);
            try
            {
                var panel = instance.GetComponent("MonsterHealthPanel");
                Assert.That(panel, Is.Not.Null, "The authored prefab owns its presentation bindings.");
                var data = new SerializedObject(panel);
                var name = data.FindProperty("_name").objectReferenceValue as Text;
                var level = data.FindProperty("_level").objectReferenceValue as Text;
                var health = data.FindProperty("_health").objectReferenceValue as Text;
                var fill = data.FindProperty("_fill").objectReferenceValue as Image;
                var element = data.FindProperty("_elementIcon").objectReferenceValue as Image;
                var elements = data.FindProperty("_elements");
                Assert.That(name, Is.Not.Null); Assert.That(level, Is.Not.Null); Assert.That(health, Is.Not.Null);
                Assert.That(fill, Is.Not.Null); Assert.That(element, Is.Not.Null); Assert.That(elements, Is.Not.Null);
                Assert.That(fill.type, Is.EqualTo(Image.Type.Filled));
                var leafkit = AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
                var flampio = AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/flampio.asset");
                Assert.That(leafkit, Is.Not.Null); Assert.That(flampio, Is.Not.Null);
                var bind = panel.GetType().GetMethod("Bind", new[] { typeof(MonsterDefinition), typeof(int), typeof(int), typeof(int) });
                var setIdentity = panel.GetType().GetMethod("SetIdentity", new[] { typeof(MonsterDefinition), typeof(int) });
                var setHealth = panel.GetType().GetMethod("SetHealth", new[] { typeof(int), typeof(int) });
                Assert.That(bind, Is.Not.Null); Assert.That(setIdentity, Is.Not.Null); Assert.That(setHealth, Is.Not.Null);
                bind.Invoke(panel, new object[] { leafkit, 7, 18, 72 });
                Assert.That(name.text, Does.Contain(leafkit.DisplayName).IgnoreCase);
                Assert.That(level.text, Does.Contain("7"));
                Assert.That(health.text, Does.Contain("18").And.Contain("72"));
                Assert.That(fill.fillAmount, Is.EqualTo(.25f).Within(.001f));
                Assert.That(element.sprite, Is.Not.Null, "The monster's elemental icon must be visible.");
                Assert.That(element.sprite, Is.SameAs(elements.GetArrayElementAtIndex((int)leafkit.Element).objectReferenceValue));
                setHealth.Invoke(panel, new object[] { 72, 72 });
                Assert.That(health.text, Does.Contain("72")); Assert.That(fill.fillAmount, Is.EqualTo(1f).Within(.001f));
                setHealth.Invoke(panel, new object[] { 0, 72 });
                Assert.That(health.text, Does.Contain("0")); Assert.That(fill.fillAmount, Is.Zero.Within(.001f));
                setIdentity.Invoke(panel, new object[] { flampio, 12 });
                Assert.That(name.text, Does.Contain(flampio.DisplayName).IgnoreCase);
                Assert.That(level.text, Does.Contain("12"));
                Assert.That(element.sprite, Is.Not.Null, "Changing monsters must update the elemental icon.");
                Assert.That(element.sprite, Is.SameAs(elements.GetArrayElementAtIndex((int)flampio.Element).objectReferenceValue));
                var unnamed = Object.Instantiate(leafkit);
                try
                {
                    unnamed.DisplayName = " ";
                    setIdentity.Invoke(panel, new object[] { unnamed, 7 });
                    Assert.That(name.text, Is.EqualTo(unnamed.Id), "Unnamed monsters retain their stable ID as their label.");
                }
                finally { Object.DestroyImmediate(unnamed); }
            }
            finally { Object.DestroyImmediate(instance); }
        }

        [Test]
        public void SharedHealthPanelDisplaysTheAuthoredClassificationForEveryType()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var instance=Object.Instantiate(prefab);
            var source=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
            var monster=Object.Instantiate(source);
            try
            {
                var panel=instance.GetComponent<MonsterHealthPanel>();var data=new SerializedObject(panel);
                var image=(Image)data.FindProperty("_typeIcon").objectReferenceValue;
                var icons=data.FindProperty("_typeIcons");
                Assert.That(image,Is.Not.Null);Assert.That(icons.arraySize,Is.EqualTo(4));
                for(int i=0;i<4;i++)
                {
                    monster.Type=(MonsterType)i;panel.SetIdentity(monster,1);
                    Assert.That(icons.GetArrayElementAtIndex(i).objectReferenceValue,Is.Not.Null);
                    Assert.That(image.sprite,Is.SameAs(icons.GetArrayElementAtIndex(i).objectReferenceValue));
                    Assert.That(image.enabled,Is.True);Assert.That(image.raycastTarget,Is.False);
                }
                panel.SetIdentity(null,1);Assert.That(image.enabled,Is.False);
            }
            finally { Object.DestroyImmediate(monster);Object.DestroyImmediate(instance); }
        }

        [TestCase(520f)]
        [TestCase(720f)]
        [TestCase(920f)]
        public void ElementIconFitsImmediatelyBesideShortAndLongNames(float width)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(prefab,Is.Not.Null);
            var definitions=AssetDatabase.FindAssets("t:MonsterDefinition",new[]{"Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters"})
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<MonsterDefinition>)
                .Where(monster=>monster!=null&&!string.IsNullOrEmpty(monster.DisplayName)).OrderBy(monster=>monster.DisplayName.Length).ToArray();
            Assert.That(definitions.Length,Is.GreaterThan(1));
            var canvas=new GameObject("Health panel test canvas",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
            var canvasRect=(RectTransform)canvas.transform;canvasRect.sizeDelta=new Vector2(1080,1920);canvas.renderMode=RenderMode.WorldSpace;
            var instance=Object.Instantiate(prefab,canvas.transform,false);
            try
            {
                var rect=(RectTransform)instance.transform;
                rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
                rect.sizeDelta=new Vector2(width,width*154f/920f);
                var panel=instance.GetComponent("MonsterHealthPanel");Assert.That(panel,Is.Not.Null);
                var bind=panel.GetType().GetMethod("Bind",new[]{typeof(MonsterDefinition),typeof(int),typeof(int),typeof(int)});
                Assert.That(bind,Is.Not.Null);
                foreach(var monster in new[]{definitions.First(),definitions.Last()})
                {
                    bind.Invoke(panel,new object[]{monster,100,72,72});Canvas.ForceUpdateCanvases();
                    AssertIconBesideName(panel);
                }
            }
            finally { Object.DestroyImmediate(canvas.gameObject); }
        }

        internal static void AssertIconBesideName(Component panel)
        {
            var data=new SerializedObject(panel);
            var label=(Text)data.FindProperty("_name").objectReferenceValue;
            var icon=(Image)data.FindProperty("_elementIcon").objectReferenceValue;
            Assert.That(label,Is.Not.Null);Assert.That(icon,Is.Not.Null);
            Assert.That(icon.transform.IsChildOf(label.transform),Is.True);
            var rect=label.rectTransform;var settings=label.GetGenerationSettings(rect.rect.size);
            label.cachedTextGenerator.Populate(label.text,settings);
            float units=Mathf.Max(.001f,label.pixelsPerUnit);
            int fontSize=label.resizeTextForBestFit?label.cachedTextGenerator.fontSizeUsedForBestFit:label.fontSize;
            if(fontSize<=0)fontSize=Mathf.Max(1,Mathf.RoundToInt(label.fontSize*units));
            settings.resizeTextForBestFit=false;
            settings.fontSize=label.resizeTextForBestFit?Mathf.Max(1,Mathf.RoundToInt(fontSize/units)):label.fontSize;
            float labelSize=label.resizeTextForBestFit?fontSize/units:label.fontSize;
            float textWidth=Mathf.Min(rect.rect.width,label.cachedTextGeneratorForLayout.GetPreferredWidth(label.text,settings)/units);
            var corners=new Vector3[4];icon.rectTransform.GetWorldCorners(corners);
            float iconRight=rect.InverseTransformPoint(corners[2]).x;
            float textLeft=rect.rect.center.x-textWidth*.5f;
            float gap=textLeft-iconRight;
            Assert.That(gap,Is.GreaterThanOrEqualTo(-1f),label.text+" icon must not cover the name.");
            Assert.That(gap,Is.LessThanOrEqualTo(labelSize*.65f),label.text+" icon must sit immediately beside the name.");
            float iconHeight=icon.rectTransform.rect.height;
            Assert.That(iconHeight,Is.InRange(labelSize*.7f,labelSize*1.1f),label.text+" icon should match the name's text height.");
            var frame=(RectTransform)panel.transform;icon.rectTransform.GetWorldCorners(corners);
            foreach(var corner in corners)
            {
                var point=frame.InverseTransformPoint(corner);
                Assert.That(point.x,Is.InRange(frame.rect.xMin-.1f,frame.rect.xMax+.1f),label.text+" icon stays inside the panel.");
                Assert.That(point.y,Is.InRange(frame.rect.yMin-.1f,frame.rect.yMax+.1f),label.text+" icon stays inside the panel.");
            }
        }
    }
}
