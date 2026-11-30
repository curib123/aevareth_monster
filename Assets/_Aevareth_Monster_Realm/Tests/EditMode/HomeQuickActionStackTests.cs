using System.Linq;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class HomeQuickActionStackTests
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

        private Transform Find(string name) => _canvas.GetComponentsInChildren<Transform>(true).FirstOrDefault(item => item.name == name);
        private Transform Stack => Find(HomeQuickActionStackAuthoring.StackName);

        [Test]
        public void InventoryLeavesTheHeaderAndStandsAboveRewardsAndSleepAsIconOnlyButtons()
        {
            var header = Find("Hub Header").GetComponent<CelestialHeader>();
            var bag = Stack.Find("Celestial Inventory Bag");
            Assert.That(bag, Is.Not.Null, "Inventory is in the stack.");
            Assert.That(header.transform.Find("Celestial Inventory Bag"), Is.Null, "Inventory is no longer in the header.");
            Assert.That(new SerializedObject(header).FindProperty("_bagButton").objectReferenceValue, Is.SameAs(bag.GetComponent<Button>()), "The header still opens it.");
            Assert.That(Stack.Cast<Transform>().Select(child => child.name),
                Is.EqualTo(new[] { "Celestial Inventory Bag", "Home Rewards Button", "Home Sleep Toggle" }), "Inventory above Rewards above Sleep.");
            var data = new SerializedObject(_canvas.GetComponent<HomeHubScreen>());
            Assert.That(data.FindProperty("_sleepButton").objectReferenceValue, Is.SameAs(Stack.Find("Home Sleep Toggle").GetComponent<Button>()));
            foreach (Transform child in Stack)
            {
                var button = child.GetComponent<Button>();
                Assert.That(button.GetComponent<Image>().enabled, Is.False, child.name + " has no plate; the icon is the whole control.");
                Assert.That(button.targetGraphic, Is.Not.Null); Assert.That(button.targetGraphic.raycastTarget, Is.True, child.name);
                Assert.That(button.targetGraphic.transform.parent, Is.SameAs(child), child.name + " taps through its icon.");
                var element = child.GetComponent<LayoutElement>();
                Assert.That(new Vector2(element.preferredWidth, element.preferredHeight), Is.EqualTo(HomeQuickActionStackAuthoring.ButtonSize), child.name + " shares one size.");
            }
            Assert.That(bag.GetComponent<Button>().interactable, Is.True);
        }

        [TestCase(360, 640)]
        [TestCase(1080, 1920)]
        [TestCase(1080, 2400)]
        [TestCase(1536, 2048)]
        public void TheStackIsAlignedEvenlySpacedAndClearOfTheHeaderPlaqueAndCollection(int width, int height)
        {
            Camera camera = _canvas.worldCamera;
            var target = new RenderTexture(width, height, 24);
            try
            {
                camera.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                _canvas.GetComponent<HomeLayout>().ApplyLayout();
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)Stack);
                Canvas.ForceUpdateCanvases();
                var safe = (RectTransform)Find("Hub Safe Area");
                Rect inventory = Bounds(safe, Stack.Find("Celestial Inventory Bag")), rewards = Bounds(safe, Stack.Find("Home Rewards Button")),
                    sleep = Bounds(safe, Stack.Find("Home Sleep Toggle"));
                Rect header = Bounds(safe, Find("Hub Header")), nameplate = Bounds(safe, Find("Companion Nameplate")), collection = Bounds(safe, Find("Monster Collection Panel"));
                Rect available = new Rect(Vector2.zero, safe.rect.size);
                foreach (Rect icon in new[] { inventory, rewards, sleep })
                {
                    Assert.That(icon.width, Is.EqualTo(HomeQuickActionStackAuthoring.ButtonSize.x).Within(1f), "One size for all three.");
                    Assert.That(icon.height, Is.EqualTo(HomeQuickActionStackAuthoring.ButtonSize.y).Within(1f), "One size for all three.");
                    Assert.That(icon.xMin, Is.GreaterThanOrEqualTo(-1f)); Assert.That(icon.xMax, Is.LessThanOrEqualTo(available.xMax + 1f));
                    Assert.That(icon.yMin, Is.GreaterThanOrEqualTo(-1f)); Assert.That(icon.yMax, Is.LessThanOrEqualTo(available.yMax + 1f));
                    foreach (Rect other in new[] { header, nameplate, collection }) Assert.That(icon.Overlaps(other), Is.False, "Clear of header, plaque and collection.");
                }
                Assert.That(inventory.center.x, Is.EqualTo(rewards.center.x).Within(.5f), "One vertical column.");
                Assert.That(rewards.center.x, Is.EqualTo(sleep.center.x).Within(.5f));
                Assert.That(inventory.yMin, Is.GreaterThan(rewards.yMax - .5f), "Inventory directly above Rewards.");
                Assert.That(rewards.yMin, Is.GreaterThan(sleep.yMax - .5f), "Rewards directly above Sleep.");
                Assert.That(inventory.yMin - rewards.yMax, Is.EqualTo(HomeQuickActionStackAuthoring.Spacing).Within(.5f), "Even spacing.");
                Assert.That(rewards.yMin - sleep.yMax, Is.EqualTo(HomeQuickActionStackAuthoring.Spacing).Within(.5f));
                Assert.That(available.xMax - inventory.xMax, Is.EqualTo(HomeQuickActionStackAuthoring.RightMargin).Within(.5f), "Consistent right padding.");
            }
            finally { camera.targetTexture = null; Object.DestroyImmediate(target); }
        }

        [TestCase(1080, 1920)]
        [TestCase(1080, 2400)]
        public void HeaderWalletsAreCompactAndUseTheSpaceTheBagLeft(int width, int height)
        {
            Camera camera = _canvas.worldCamera;
            var target = new RenderTexture(width, height, 24);
            try
            {
                camera.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                _canvas.GetComponent<HomeLayout>().ApplyLayout();
                foreach (var header in new[] { Find("Hub Header").GetComponent<CelestialHeader>() })
                {
                    header.RefreshAvatar();
                    Canvas.ForceUpdateCanvases();
                    var bounds = (RectTransform)header.transform;
                    var coin = (RectTransform)Find("Celestial Coin Component"); var crystal = (RectTransform)Find("Celestial Crystal Component");
                    var shop = (RectTransform)header.transform.Find("Celestial Shop Button");
                    var avatar = (RectTransform)header.transform.Find("EditPartyButton");
                    foreach (var wallet in new[] { coin, crystal })
                        Assert.That(wallet.rect.height / bounds.rect.height, Is.LessThan(.7f), "Compact: they were .84 of the header.");
                    float walletTop = Mathf.Max(Corners(coin, bounds).yMax, Corners(crystal, bounds).yMax), walletBottom = Mathf.Min(Corners(coin, bounds).yMin, Corners(crystal, bounds).yMin);
                    Assert.That(walletBottom, Is.GreaterThan(bounds.rect.yMin + bounds.rect.height * .1f), "Padding below the wallets.");
                    Assert.That(walletTop, Is.LessThan(bounds.rect.yMax - bounds.rect.height * .1f), "Padding above the wallets.");
                    Assert.That(Corners(coin, bounds).xMax, Is.LessThan(Corners(crystal, bounds).xMin), "The wallets do not overlap.");
                    Assert.That(Corners(crystal, bounds).xMax, Is.LessThan(Corners(shop, bounds).xMin), "Wallets stop before the shop button.");
                    Assert.That(Corners(coin, bounds).xMin, Is.GreaterThan(Corners(avatar, bounds).xMax), "Wallets start after the avatar.");
                    Assert.That(Corners(crystal, bounds).xMax, Is.GreaterThan(bounds.rect.xMin + bounds.rect.width * .70f), "The bag's old space now belongs to the wallets.");
                }
                var codexHeader = _canvas.GetComponentsInChildren<CelestialHeader>(true).First(item => item.name != "Hub Header");
                Assert.That(new SerializedObject(codexHeader).FindProperty("_walletBand").vector2Value, Is.EqualTo(HomeQuickActionStackAuthoring.WalletBand),
                    "The Codex header matches the Home header.");
                var codexBag = new SerializedObject(codexHeader).FindProperty("_bagButton").objectReferenceValue as Button;
                Assert.That(codexBag.gameObject.activeSelf, Is.False, "The Codex header matches Home's Shop and Settings actions.");
            }
            finally { camera.targetTexture = null; Object.DestroyImmediate(target); }
        }

        [Test]
        public void CollectionHeadingReadsPartyCompanionAndFitsItsLine()
        {
            var heading = Find("Rest Collection Heading").GetComponent<Text>();
            Assert.That(heading.text, Is.EqualTo("Party Companion"));
            Assert.That(heading.GetComponentInParent<MonsterRestCollection>(true), Is.Not.Null, "Same owner and bindings as before.");
            var settings = heading.GetGenerationSettings(heading.rectTransform.rect.size);
            settings.resizeTextForBestFit = false;
            float width = heading.cachedTextGeneratorForLayout.GetPreferredWidth(heading.text, settings) / Mathf.Max(.001f, heading.pixelsPerUnit);
            Assert.That(width, Is.LessThan(heading.rectTransform.rect.width), "No clipping or overflow.");
            Assert.That(heading.fontSize, Is.EqualTo(38), "Typography is unchanged.");
        }

        private static Rect Bounds(RectTransform safe, Transform found)
        {
            var corners = new Vector3[4]; ((RectTransform)found).GetWorldCorners(corners);
            Vector2 min = safe.InverseTransformPoint(corners[0]); min += safe.rect.size * .5f;
            Vector2 max = safe.InverseTransformPoint(corners[2]); max += safe.rect.size * .5f;
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static Rect Corners(RectTransform rect, RectTransform space)
        {
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            Vector2 min = space.InverseTransformPoint(corners[0]), max = space.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
