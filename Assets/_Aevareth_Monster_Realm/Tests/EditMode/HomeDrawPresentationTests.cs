using System.Linq;
using System.Reflection;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class HomeDrawPresentationTests
    {
        private SceneSetup[] _previous;
        private Canvas _canvas;
        private CommerceHost _host;
        private HomeHubScreen _home;

        [SetUp]
        public void OpenSavedHome()
        {
            _previous = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity", OpenSceneMode.Single);
            _host = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CommerceHost>(true)).Single();
            _canvas = _host.GetComponent<Canvas>();
            _home = _host.GetComponent<HomeHubScreen>();
        }

        [TearDown]
        public void RestoreScenes()
        {
            if (_previous.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path)))
                EditorSceneManager.RestoreSceneManagerSetup(_previous);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void SavedHomeHasOneIconAndOneVictoryCardWithoutAShopEntry()
        {
            var fields = new SerializedObject(_host);
            var view = _host.GetComponentInChildren<WayfarerDrawView>(true);
            Assert.That(view.UsesHomeModal, Is.True, "Run CommerceShellBuilder.AuthorHomeDrawModal before shipping; source changes alone do not migrate saved UI.");
            var button = fields.FindProperty("_homeDrawButton").objectReferenceValue as Button;
            Assert.That(button, Is.Not.Null);
            Assert.That(_home.OwnsControl(button), Is.True);
            Assert.That(button.GetComponentsInChildren<Text>(true), Is.Empty, "The Home shortcut is an icon without a text label.");
            Assert.That(button.targetGraphic, Is.TypeOf<Image>());
            Assert.That(((Image)button.targetGraphic).sprite, Is.EqualTo(AssetDatabase.LoadAssetAtPath<Sprite>(CommerceShellBuilder.HomeDrawIconPath)));
            Assert.That(_canvas.GetComponentsInChildren<Button>(true).Count(item => item.name == CommerceShellBuilder.HomeDrawButtonName), Is.EqualTo(1));
            Assert.That(_canvas.GetComponentsInChildren<Button>(true).Any(item => item.name == "Open Draw Hub"), Is.False);

            var data = new SerializedObject(view);
            var selection = (GameObject)data.FindProperty("_selection").objectReferenceValue;
            var result = (GameObject)data.FindProperty("_result").objectReferenceValue;
            var details = (GameObject)data.FindProperty("_detailsPanel").objectReferenceValue;
            var card = selection.transform.parent;
            Assert.That(card.GetComponent<Image>().sprite, Is.EqualTo(CommerceUiTheme.Load().Paper));
            Assert.That(result.transform.parent, Is.SameAs(card));
            Assert.That(details.transform.parent, Is.SameAs(card));
            Assert.That(result.GetComponent<Image>(), Is.Null, "Results share the card without another modal surface.");
            Assert.That(result.activeSelf || details.activeSelf, Is.False);
            var backdrop = fields.FindProperty("_homeDrawBackdrop").objectReferenceValue as GameObject;
            Assert.That(backdrop, Is.Not.Null);
            Assert.That(backdrop.activeSelf, Is.False);
            Assert.That(backdrop.GetComponent<Image>().raycastTarget, Is.True);
            Assert.That(backdrop.transform.parent, Is.SameAs(((RectTransform)fields.FindProperty("_frame").objectReferenceValue).parent));
        }

        [TestCase(360, 640)]
        [TestCase(1080, 1920)]
        [TestCase(1080, 2400)]
        [TestCase(1536, 2048)]
        public void HomeIconAndDrawCardFitWithComfortableSeparateTouchTargets(int width, int height)
        {
            var view = _host.GetComponentInChildren<WayfarerDrawView>(true);
            Assert.That(view.UsesHomeModal, Is.True, "The explicit Home Draw migration must be applied.");
            var fields = new SerializedObject(_host);
            var button = (Button)fields.FindProperty("_homeDrawButton").objectReferenceValue;
            var homeFields = new SerializedObject(_home);
            var safe = (RectTransform)homeFields.FindProperty("_safeRoot").objectReferenceValue;
            var header = (RectTransform)homeFields.FindProperty("_header").objectReferenceValue;
            var hub = (RectTransform)homeFields.FindProperty("_hub").objectReferenceValue;
            var stack = hub.Find(HomeQuickActionStackAuthoring.StackName);
            Camera camera = _canvas.worldCamera;
            var target = new RenderTexture(width, height, 24);
            try
            {
                camera.targetTexture = target;
                _canvas.GetComponent<HomeLayout>().ApplyLayout();
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)stack);
                Canvas.ForceUpdateCanvases();
                Rect icon = Bounds(safe, button.transform);
                Assert.That(icon.Overlaps(Bounds(safe, header)), Is.False, "Draw is below the header.");
                Assert.That(icon.Overlaps(Bounds(safe, stack)), Is.False, "The right-side controls keep their layout.");
                Assert.That(icon.center.x, Is.LessThan(safe.rect.center.x));
                Assert.That(((RectTransform)button.transform).sizeDelta, Is.EqualTo(HomeQuickActionStackAuthoring.ButtonSize));
                Assert.That(stack.Cast<Transform>().Select(item => item.name),
                    Is.EqualTo(new[] { "Celestial Inventory Bag", "Home Rewards Button", "Home Sleep Toggle" }));

                var overlay = (RectTransform)fields.FindProperty("_overlay").objectReferenceValue;
                overlay.gameObject.SetActive(true); view.gameObject.SetActive(true);
                _host.ApplyLayout(); Canvas.ForceUpdateCanvases();
                var frame = (RectTransform)fields.FindProperty("_frame").objectReferenceValue;
                var card = (RectTransform)view.transform.Find("Home Draw Card Envelope/Home Draw Card");
                Rect bounds = Bounds(frame, card);
                Assert.That(bounds.xMin, Is.GreaterThanOrEqualTo(frame.rect.xMin - 1f));
                Assert.That(bounds.xMax, Is.LessThanOrEqualTo(frame.rect.xMax + 1f));
                Assert.That(bounds.yMin, Is.GreaterThanOrEqualTo(frame.rect.yMin - 1f));
                Assert.That(bounds.yMax, Is.LessThanOrEqualTo(frame.rect.yMax + 1f));
                AssertDrawTouchTargets(view, card);
            }
            finally { camera.targetTexture = null; Object.DestroyImmediate(target); }
        }

        [Test]
        public void ExplicitDrawMigrationIsIdempotentAndKeepsInspectorEdits()
        {
            var prefab = PrefabUtility.LoadPrefabContents(CommerceShellBuilder.PrefabPath);
            try
            {
                var view = prefab.GetComponentInChildren<WayfarerDrawView>(true);
                var icon = AssetDatabase.LoadAssetAtPath<Sprite>(CommerceShellBuilder.HomeDrawIconPath);
                Assert.That(icon, Is.Not.Null);
                var migrate = typeof(CommerceShellBuilder).GetMethod("UpgradeDrawModal", BindingFlags.NonPublic | BindingFlags.Static);
                Assert.That(migrate, Is.Not.Null);
                object[] arguments = { view, CommerceUiTheme.Load(), icon };
                migrate.Invoke(null, arguments);
                Assert.That(view.UsesHomeModal, Is.True);
                var title = view.GetComponentsInChildren<Text>(true).Single(text => text.name == "Home Draw Title");
                title.fontSize = 47;
                var children = view.GetComponentsInChildren<Transform>(true);
                Assert.That(migrate.Invoke(null, arguments), Is.EqualTo(false));
                Assert.That(view.GetComponentsInChildren<Transform>(true), Is.EqualTo(children));
                Assert.That(title.fontSize, Is.EqualTo(47), "Reruns preserve Inspector presentation tuning.");
                Assert.That(prefab.GetComponentsInChildren<Transform>(true).Count(item => item.name == "Home Draw Backdrop"), Is.EqualTo(1));
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }

        private static void AssertDrawTouchTargets(WayfarerDrawView view, RectTransform card)
        {
            var data = new SerializedObject(view);
            Button Control(string name) => (Button)data.FindProperty(name).objectReferenceValue;
            var selection = (GameObject)data.FindProperty("_selection").objectReferenceValue;
            var details = (GameObject)data.FindProperty("_detailsPanel").objectReferenceValue;
            var result = (GameObject)data.FindProperty("_result").objectReferenceValue;
            var payment = (GameObject)data.FindProperty("_paymentControls").objectReferenceValue;
            var skip = Control("_skip"); var done = Control("_done");
            var states = new[] { selection, details, result, payment, skip.gameObject, done.gameObject };
            var wasActive = states.Select(state => state.activeSelf).ToArray();
            try
            {
                selection.SetActive(true); payment.SetActive(true); details.SetActive(false); result.SetActive(false);
                var modes = data.FindProperty("_modes");
                var selectionControls = new[] { Control("_back"), Control("_details"), Control("_useTicket"), Control("_useCrystals"), Control("_draw") }
                    .Concat(Enumerable.Range(0, modes.arraySize).Select(i => (Button)modes.GetArrayElementAtIndex(i).objectReferenceValue)).ToArray();
                AssertTouchTargets(card, selectionControls);
                Assert.That(Bounds(card, Control("_details").transform).Overlaps(Bounds(card, selection.transform.Find("Draw Reward Previews"))),
                    Is.False, "The Odds target stays clear of the reward preview grid.");
                AssertPreviewAmountsFit(data, card);

                selection.SetActive(false); details.SetActive(true);
                AssertTouchTargets(card, Control("_back"), Control("_detailsBack"));
                details.SetActive(false); result.SetActive(true); skip.gameObject.SetActive(true); done.gameObject.SetActive(false);
                AssertTouchTargets(card, Control("_back"), skip);
                skip.gameObject.SetActive(false); done.gameObject.SetActive(true);
                AssertTouchTargets(card, Control("_back"), done);
            }
            finally { for (int i = 0; i < states.Length; i++) states[i].SetActive(wasActive[i]); }
        }

        private static void AssertPreviewAmountsFit(SerializedObject data, RectTransform card)
        {
            Graphic Part(string field, int index) =>
                (Graphic)data.FindProperty(field).GetArrayElementAtIndex(index).objectReferenceValue;
            for (int i = 0; i < data.FindProperty("_previewIcons").arraySize; i++)
            {
                var art = Part("_previewIcons", i);
                var count = (Text)Part("_previewQuantities", i);
                var coin = Part("_previewBonusIcons", i);
                var bonus = (Text)Part("_previewBonusQuantities", i);
                var chance = (Text)Part("_previewLabels", i);
                count.text = "×160";
                chance.text = "60%";
                bonus.text = "+24";
                coin.gameObject.SetActive(true);
                bonus.gameObject.SetActive(true);
                var tile = (RectTransform)art.transform.parent;
                var amountRow = (RectTransform)count.transform.parent;
                LayoutRebuilder.ForceRebuildLayoutImmediate(amountRow);
                var amount = Bounds(card, count.transform);
                var currency = Bounds(card, coin.transform);
                var overflow = Bounds(card, bonus.transform);
                var artwork = Bounds(card, art.transform);
                var odds = Bounds(card, chance.transform);
                foreach (var part in new[] { amount, currency, overflow })
                {
                    Assert.That(part.width, Is.GreaterThan(0f), tile.name);
                    Assert.That(part.height, Is.GreaterThan(0f), tile.name);
                    Assert.That(part.yMax, Is.LessThanOrEqualTo(artwork.yMin), tile.name + " count clears the art.");
                    Assert.That(part.yMin, Is.GreaterThanOrEqualTo(odds.yMax), tile.name + " count clears the odds.");
                }
                Assert.That(amount.xMax, Is.LessThan(currency.xMin), tile.name);
                Assert.That(currency.xMax, Is.LessThan(overflow.xMin), tile.name);
                Assert.That(amount.xMin, Is.GreaterThanOrEqualTo(Bounds(card, tile).xMin), tile.name);
                Assert.That(overflow.xMax, Is.LessThanOrEqualTo(Bounds(card, tile).xMax), tile.name);
                coin.gameObject.SetActive(false);
                bonus.gameObject.SetActive(false);
                LayoutRebuilder.ForceRebuildLayoutImmediate(amountRow);
                Assert.That(Bounds(card, count.transform).center.x, Is.EqualTo(artwork.center.x).Within(1f),
                    tile.name + " centers its quantity when there is no overflow.");
            }
        }

        private static void AssertTouchTargets(RectTransform card, params Button[] controls)
        {
            Canvas.ForceUpdateCanvases();
            var bounds = controls.Select(control => Bounds(card, control.transform)).ToArray();
            for (int i = 0; i < controls.Length; i++)
            {
                var control = controls[i]; var hit = bounds[i];
                Assert.That(control.gameObject.activeInHierarchy, Is.True, control.name);
                Assert.That(control.GetComponents<Graphic>().Any(graphic => graphic.enabled && graphic.raycastTarget),
                    Is.True, control.name + " has a raycast surface across its full target.");
                Assert.That(hit.width, Is.GreaterThanOrEqualTo(143.5f), control.name + " keeps the 144-unit touch width.");
                Assert.That(hit.height, Is.GreaterThanOrEqualTo(143.5f), control.name + " keeps the 144-unit touch height.");
                Assert.That(hit.xMin, Is.GreaterThanOrEqualTo(card.rect.xMin - .5f), control.name);
                Assert.That(hit.xMax, Is.LessThanOrEqualTo(card.rect.xMax + .5f), control.name);
                Assert.That(hit.yMin, Is.GreaterThanOrEqualTo(card.rect.yMin - .5f), control.name);
                Assert.That(hit.yMax, Is.LessThanOrEqualTo(card.rect.yMax + .5f), control.name);
                for (int j = i + 1; j < controls.Length; j++)
                    Assert.That(hit.Overlaps(bounds[j]), Is.False, control.name + " and " + controls[j].name + " remain separate touch targets.");
            }
        }

        private static Rect Bounds(RectTransform space, Transform target)
        {
            var corners = new Vector3[4]; ((RectTransform)target).GetWorldCorners(corners);
            Vector2 min = space.InverseTransformPoint(corners[0]), max = space.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
