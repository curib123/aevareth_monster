using System.Linq;
using System.Reflection;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class CharacterSelectionPresentationTests
    {
        private Scene _scene;
        private ChoiceSelectionScreen _screen;
        private ChoiceSelectionLayout _layout;
        private RectTransform _safe;

        [SetUp]
        public void OpenSavedCharacterScene()
        {
            _scene = EditorSceneManager.OpenPreviewScene(CharacterSelectionAuthoring.ScenePath);
            _screen = _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ChoiceSelectionScreen>(true)).Single();
            _layout = _screen.GetComponent<ChoiceSelectionLayout>();
            _safe = Read<RectTransform>(_layout, "_safeArea");
        }

        [TearDown]
        public void ClosePreview()
        { if (_scene.IsValid() && _scene.isLoaded) EditorSceneManager.ClosePreviewScene(_scene); }

        [Test]
        public void SavedPresentationRetainsCharactersIdentityRulesAndOneSelectionMarker()
        {
            RequireAuthored();
            var theme = CommerceUiTheme.Load();
            var fields = new SerializedObject(_screen);
            var ids = fields.FindProperty("_choiceIds");
            Assert.That(Enumerable.Range(0, ids.arraySize).Select(index => ids.GetArrayElementAtIndex(index).stringValue),
                Is.EqualTo(new[] { "wanderer", "wayfarer" }));
            var portraits = ReadArray<Image>(_screen, "_choicePortraits");
            Assert.That(portraits.Select(image => AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(image.sprite))),
                Is.EqualTo(new[] { "cc2e9faca5a02d843879277eb78e6751", "36dfc1e25a18a5a43b1eb9f3d6d77b88" }),
                "The redesign retains both existing character paintings.");
            var buttons = ReadArray<Button>(_screen, "_choiceButtons");
            var panels = ReadArray<Image>(_screen, "_choicePanels");
            var markers = ReadArray<GameObject>(_screen, "_gildedChecks");
            Assert.That(markers.Count(marker => marker.activeSelf), Is.EqualTo(1));
            for (int i = 0; i < buttons.Length; i++)
            {
                Assert.That(panels[i].sprite, Is.EqualTo(theme.Paper));
                Assert.That(buttons[i].targetGraphic.transform.name, Is.EqualTo("Keyboard and Pointer Focus"));
                Assert.That(buttons[i].GetComponent<Image>().raycastTarget, Is.True);
                Assert.That(buttons[i].transform.Find("Gilded Character Frame").gameObject.activeSelf, Is.False);
                Assert.That(markers[i].GetComponent<Image>().enabled, Is.False, "Only the new stroke and existing check draw the selected frame.");
                Assert.That(markers[i].transform.Cast<Transform>().Count(child => child.name.StartsWith("Result ") && child.name.EndsWith(" Edge")), Is.EqualTo(4));
                Assert.That(markers[i].transform.Find("Gilded Selection Check").GetComponent<Image>().sprite, Is.Not.Null);
            }
            foreach (var state in ReadArray<Text>(_screen, "_choiceStateLabels"))
                Assert.That(state.gameObject.activeSelf, Is.False, "The presenter retains its hidden state-label bindings.");

            var name = Read<InputField>(_screen, "_nameInput");
            var age = Read<InputField>(_screen, "_ageInput");
            Assert.That(name.characterLimit, Is.EqualTo(24));
            Assert.That(name.contentType, Is.EqualTo(InputField.ContentType.Standard));
            Assert.That(name.lineType, Is.EqualTo(InputField.LineType.SingleLine));
            Assert.That(age.characterLimit, Is.EqualTo(3));
            Assert.That(age.characterValidation, Is.EqualTo(InputField.CharacterValidation.Integer));
            Assert.That(age.keyboardType, Is.EqualTo(TouchScreenKeyboardType.NumberPad));
            Assert.That(age.lineType, Is.EqualTo(InputField.LineType.SingleLine));
            foreach (var input in new[] { name, age })
            {
                Assert.That(input.shouldHideMobileInput, Is.True, "The in-game field replaces the duplicate native edit box, not the keyboard.");
                Assert.That(input.textComponent.font, Is.EqualTo(theme.Body));
                Assert.That(input.image.sprite, Is.EqualTo(theme.Paper));
            }
            Assert.That(Read<Text>(_screen, "_confirmLabel").text, Is.EqualTo("Save & continue"));
            Assert.That(Read<Text>(_screen, "_confirmLabel").font, Is.EqualTo(theme.Heading));
            var back = Read<Button>(_screen, "_backButton");
            Assert.That(back.image.sprite.name, Is.EqualTo("nav_back"));
            Assert.That(back.GetComponent<Mask>(), Is.Null);
            Assert.That(back.transform.Find("Gilded Back Medallion"), Is.Null);
            Assert.That(_safe.Find(CharacterSelectionAuthoring.DisclosureName).GetComponent<Text>().text,
                Is.EqualTo(CharacterSelectionAuthoring.DisclosureText));
            Assert.That(fields.FindProperty("_nextScenePath").stringValue,
                Is.EqualTo("Assets/_Aevareth_Monster_Realm/Scenes/Starter Selection/Starter Selection.unity"));
            var backdrop = _screen.transform.Find(SelectionBackgroundAuthoring.BackgroundName);
            Assert.That(backdrop, Is.Not.Null);
            Assert.That(backdrop.GetComponent<AspectRatioFitter>().aspectMode, Is.EqualTo(AspectRatioFitter.AspectMode.EnvelopeParent));
            Assert.That(backdrop.GetComponent<Image>().sprite, Is.EqualTo(theme.Terrace));
        }

        [TestCase(360, 640)]
        [TestCase(1080, 1920)]
        [TestCase(1080, 2400)]
        [TestCase(1536, 2048)]
        public void SavedLayoutKeepsFieldsActionsAndPortraitNamesSeparate(int width, int height)
        {
            RequireAuthored();
            var canvas = _screen.GetComponent<Canvas>();
            var camera = canvas.worldCamera;
            var previousTarget = camera.targetTexture;
            var target = new RenderTexture(width, height, 24);
            try
            {
                camera.targetTexture = target;
                _layout.ApplyLayout(); Canvas.ForceUpdateCanvases();
                var choices = ReadArray<Button>(_screen, "_choiceButtons");
                var name = Read<InputField>(_screen, "_nameInput");
                var age = Read<InputField>(_screen, "_ageInput");
                var confirm = Read<Button>(_screen, "_confirmButton");
                var back = Read<Button>(_screen, "_backButton");
                var controls = choices.Cast<Selectable>().Concat(new Selectable[] { name, age, confirm, back }).ToArray();
                var bounds = controls.Select(control => Bounds(_safe, control.transform)).ToArray();
                for (int i = 0; i < controls.Length; i++)
                {
                    AssertInside(_safe, controls[i].transform);
                    Assert.That(controls[i].GetComponents<Graphic>().Any(graphic => graphic.enabled && graphic.raycastTarget), Is.True, controls[i].name);
                    Assert.That(bounds[i].width, Is.GreaterThanOrEqualTo(132f), controls[i].name);
                    Assert.That(bounds[i].height, Is.GreaterThanOrEqualTo(132f), controls[i].name);
                    for (int j = i + 1; j < controls.Length; j++)
                        Assert.That(bounds[i].Overlaps(bounds[j]), Is.False, controls[i].name + " overlaps " + controls[j].name);
                    Assert.That(controls[i].navigation.mode, Is.EqualTo(Navigation.Mode.Explicit), controls[i].name);
                }
                Assert.That(Bounds(_safe, confirm.transform).height, Is.GreaterThanOrEqualTo(144f));
                Assert.That(name.navigation.selectOnRight, Is.SameAs(age));
                Assert.That(age.navigation.selectOnLeft, Is.SameAs(name));
                Assert.That(name.navigation.selectOnDown, Is.SameAs(confirm));
                Assert.That(age.navigation.selectOnDown, Is.SameAs(confirm));
                var labels = new[] { "_nameLabel", "_ageLabel", "_errorLabel" }.Select(field => Read<RectTransform>(_layout, field)).ToArray();
                foreach (var label in labels)
                {
                    AssertInside(_safe, label);
                    foreach (var control in controls) Assert.That(Bounds(_safe, label).Overlaps(Bounds(_safe, control.transform)), Is.False, label.name);
                }
                Assert.That(Bounds(_safe, labels[2]).height, Is.GreaterThanOrEqualTo(60f), "Validation has its own reserved band.");
                var notice = _safe.Find(CharacterSelectionAuthoring.DisclosureName);
                AssertInside(_safe, notice);
                foreach (var control in controls) Assert.That(Bounds(_safe, notice).Overlaps(Bounds(_safe, control.transform)), Is.False);
                var portraits = ReadArray<Image>(_screen, "_choicePortraits");
                var names = ReadArray<RectTransform>(_layout, "_names");
                for (int i = 0; i < portraits.Length; i++)
                    Assert.That(Bounds(_safe, portraits[i].transform).Overlaps(Bounds(_safe, names[i])), Is.False, "Portrait and character name remain separate.");
            }
            finally { camera.targetTexture = previousTarget; Object.DestroyImmediate(target); }
        }

        [Test]
        public void AuthoredKeyboardVisibilityPreservesTheFormAndRestoresEveryHiddenState()
        {
            RequireAuthored();
            var hidden = ReadArray<GameObject>(_layout, "_keyboardHidden");
            Assert.That(hidden.Distinct().Count(), Is.EqualTo(hidden.Length), "Visibility snapshots need unique bindings.");
            var original = hidden.Select(item => item.activeSelf).ToArray();
            var form = new[] { "_identityPanel", "_nameInput", "_ageInput", "_nameLabel", "_ageLabel", "_confirmButton", "_errorLabel" }
                .Select(field => Read<RectTransform>(_layout, field)).ToArray();
            Assert.That(form.All(control => control.parent == _safe), Is.True, "Keyboard coordinates retain their original sibling ownership.");
            foreach (var item in hidden)
                Assert.That(form.Any(control => control == item.transform || control.IsChildOf(item.transform)), Is.False, item.name);
            // A preview scene has no screen, so size the canvas as a phone before applying keyboard geometry.
            var camera = _screen.GetComponent<Canvas>().worldCamera;
            var previousTarget = camera.targetTexture;
            var target = new RenderTexture(1080, 2400, 24);
            try
            {
                camera.targetTexture = target;
                _layout.ApplyLayout(); Canvas.ForceUpdateCanvases();
                _layout.ApplyKeyboardLayout(new Vector2(1080, 2400), new Rect(0, 0, 1080, 2294), new Rect(0, 1517, 1080, 883), true, true, true);
                Assert.That(hidden.All(item => !item.activeSelf), Is.True);
                Assert.That(form.All(control => control.gameObject.activeInHierarchy), Is.True);
                _layout.ApplyKeyboardLayout(new Vector2(1080, 2400), new Rect(0, 0, 1080, 2294), Rect.zero, false, false, true);
                Assert.That(hidden.Select(item => item.activeSelf), Is.EqualTo(original));
            }
            finally { camera.targetTexture = previousTarget; Object.DestroyImmediate(target); }
        }

        [Test]
        public void RerunningTheExplicitMigrationPreservesInspectorTuning()
        {
            RequireAuthored();
            var title = Read<RectTransform>(_layout, "_title").GetComponent<Text>();
            title.fontSize = 47;
            var children = _screen.GetComponentsInChildren<Transform>(true);
            var fields = new SerializedObject(Read<GildedLayout>(_layout, "_gildedLayout"));
            var placements = fields.FindProperty("_placements");
            var before = Enumerable.Range(0, placements.arraySize).Select(index => placements.GetArrayElementAtIndex(index).rectValue).ToArray();
            var upgrade = typeof(CharacterSelectionAuthoring).GetMethod("Upgrade", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(upgrade, Is.Not.Null);
            Assert.That(upgrade.Invoke(null, new object[] { _screen, CommerceUiTheme.Load() }), Is.EqualTo(false));
            Assert.That(_screen.GetComponentsInChildren<Transform>(true), Is.EqualTo(children));
            Assert.That(title.fontSize, Is.EqualTo(47));
            fields.Update(); placements = fields.FindProperty("_placements");
            Assert.That(Enumerable.Range(0, placements.arraySize).Select(index => placements.GetArrayElementAtIndex(index).rectValue), Is.EqualTo(before));
        }

        private void RequireAuthored()
        {
            Assert.That(_safe.Find(CharacterSelectionAuthoring.DisclosureName), Is.Not.Null,
                "Run CharacterSelectionAuthoring.ApplyBatch in a closed test-session Editor before shipping; source changes alone do not migrate the saved scene.");
        }

        private static T Read<T>(Object owner, string name) where T : Object =>
            new SerializedObject(owner).FindProperty(name).objectReferenceValue as T;

        private static T[] ReadArray<T>(Object owner, string name) where T : Object
        {
            var values = new SerializedObject(owner).FindProperty(name);
            return Enumerable.Range(0, values.arraySize).Select(index => values.GetArrayElementAtIndex(index).objectReferenceValue as T).ToArray();
        }

        private static Rect Bounds(RectTransform space, Transform target)
        {
            var corners = new Vector3[4]; ((RectTransform)target).GetWorldCorners(corners);
            Vector2 min = space.InverseTransformPoint(corners[0]), max = space.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static void AssertInside(RectTransform space, Transform target)
        {
            Rect bounds = Bounds(space, target);
            Assert.That(bounds.xMin, Is.GreaterThanOrEqualTo(space.rect.xMin - .5f), target.name);
            Assert.That(bounds.xMax, Is.LessThanOrEqualTo(space.rect.xMax + .5f), target.name);
            Assert.That(bounds.yMin, Is.GreaterThanOrEqualTo(space.rect.yMin - .5f), target.name);
            Assert.That(bounds.yMax, Is.LessThanOrEqualTo(space.rect.yMax + .5f), target.name);
        }
    }
}
