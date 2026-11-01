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
            var session = new WorldSession(Path.Combine(Path.GetTempPath(), "home-sleep-" + System.Guid.NewGuid().ToString("N") + ".json"));
            hub.RefreshParty(session, monster);
            Assert.That(session.IsMonsterSleeping(monster), Is.False);
            Assert.That(control.GetComponentInChildren<Text>().text, Is.EqualTo("Zz"));
            control.onClick.Invoke();
            Assert.That(session.IsMonsterSleeping(monster), Is.True);
            Assert.That(control.GetComponentsInChildren<Text>().Any(label => label.text == "Wake"), Is.True);
            control.onClick.Invoke();
            Assert.That(session.IsMonsterSleeping(monster), Is.False);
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
}
