using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class AevarethUiComponentTests
    {
        private readonly Dictionary<string, int> _savedFlags = new Dictionary<string, int>();
        private readonly HashSet<string> _existingFlags = new HashSet<string>();
        private readonly string[] _flagKeys = { AevarethUiPreferences.MutedKey,
            AevarethUiPreferences.ReducedMotionKey, AevarethUiPreferences.ReducedFlashKey };
        private GameObject _root;
        private AevarethUiTheme _theme;
        private Texture2D _texture;
        private Sprite _sprite;
        private AudioClip _cue;
        private RenderTexture _portraitTarget;
        private RenderTexture _wideTarget;
        private EventSystem _events;
        private EventSystem _previousEvents;
        private bool _hadVolume;
        private float _savedVolume;

        [SetUp]
        public void SetUp()
        {
            foreach (string key in _flagKeys)
            {
                if (PlayerPrefs.HasKey(key)) _existingFlags.Add(key);
                _savedFlags[key] = PlayerPrefs.GetInt(key);
                PlayerPrefs.DeleteKey(key);
            }
            _hadVolume = PlayerPrefs.HasKey(AevarethUiPreferences.UiVolumeKey);
            _savedVolume = PlayerPrefs.GetFloat(AevarethUiPreferences.UiVolumeKey);
            PlayerPrefs.DeleteKey(AevarethUiPreferences.UiVolumeKey);
            _root = new GameObject("UI component tests", typeof(RectTransform));
            _theme = ScriptableObject.CreateInstance<AevarethUiTheme>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_events != null)
            {
                _events.SetSelectedGameObject(null);
                if (IsRegistered(_events)) Lifecycle(_events, "OnDisable");
            }
            if (_root != null) Object.DestroyImmediate(_root);
            if (_previousEvents != null && IsRegistered(_previousEvents)) EventSystem.current = _previousEvents;
            if (_theme != null) Object.DestroyImmediate(_theme);
            if (_sprite != null) Object.DestroyImmediate(_sprite);
            if (_texture != null) Object.DestroyImmediate(_texture);
            if (_cue != null) Object.DestroyImmediate(_cue);
            if (_portraitTarget != null) { _portraitTarget.Release(); Object.DestroyImmediate(_portraitTarget); }
            if (_wideTarget != null) { _wideTarget.Release(); Object.DestroyImmediate(_wideTarget); }
            foreach (string key in _flagKeys)
            {
                if (_existingFlags.Contains(key)) PlayerPrefs.SetInt(key, _savedFlags[key]);
                else PlayerPrefs.DeleteKey(key);
            }
            if (_hadVolume) PlayerPrefs.SetFloat(AevarethUiPreferences.UiVolumeKey, _savedVolume);
            else PlayerPrefs.DeleteKey(AevarethUiPreferences.UiVolumeKey);
            PlayerPrefs.Save();
            _savedFlags.Clear();
            _existingFlags.Clear();
        }

        [Test]
        public void ThemeDefaultsAndMissingLookupsAreSafe()
        {
            Assert.That(_theme.FindSprite(null), Is.Null);
            Assert.That(_theme.FindSprite("missing"), Is.Null);
            Assert.That(_theme.FindCue(string.Empty), Is.Null);
            Assert.That(_theme.FindCue("missing"), Is.Null);
            Assert.That(_theme.PressScale, Is.EqualTo(0.97f));
            Assert.That(_theme.MotionDuration, Is.EqualTo(0.14f));
            Assert.That(_theme.MinTouchTarget, Is.EqualTo(88f));
            Assert.That(_theme.SpacingUnit, Is.EqualTo(8f));
            Assert.That(_theme.ContentPadding, Is.EqualTo(32f));
            Assert.That(_theme.IconSize, Is.EqualTo(56f));
            Assert.That(_theme.FontBody, Is.EqualTo(28));
            Assert.That(_theme.FontHeading, Is.EqualTo(40));
            Assert.That(_theme.FontCaption, Is.EqualTo(22));
            Assert.That(_theme.TransitionDuration, Is.EqualTo(0.22f));
            Assert.That((Color32)_theme.Charcoal, Is.EqualTo(new Color32(0x0C, 0x14, 0x22, 0xFF)));
            Assert.That((Color32)_theme.Text, Is.EqualTo(new Color32(0xF3, 0xEC, 0xDD, 0xFF)));
        }

        [Test]
        public void ElementTokensPreserveTheExistingPaletteAndLegacyGrassName()
        {
            Assert.That(_theme.FindElementColor("Grass"), Is.EqualTo(_theme.FindElementColor("land")));
            Assert.That(_theme.FindElementColor("Water"), Is.EqualTo(new Color(0.24f, 0.78f, 1f)));
            Assert.That(_theme.FindElementColor("unknown"), Is.EqualTo(_theme.Muted));
        }

        [Test]
        public void ThemeLookupReturnsAssignedAssetsWithExactIds()
        {
            _texture = new Texture2D(4, 4);
            _sprite = Sprite.Create(_texture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
            _cue = AudioClip.Create("Test UI cue", 64, 1, 22050, false);
            var serialized = new SerializedObject(_theme);
            SerializedProperty sprites = serialized.FindProperty("_sprites");
            sprites.arraySize = 1;
            sprites.GetArrayElementAtIndex(0).FindPropertyRelative("Id").stringValue = "panel";
            sprites.GetArrayElementAtIndex(0).FindPropertyRelative("Sprite").objectReferenceValue = _sprite;
            SerializedProperty cues = serialized.FindProperty("_cues");
            cues.arraySize = 1;
            cues.GetArrayElementAtIndex(0).FindPropertyRelative("Id").stringValue = "ui_click";
            cues.GetArrayElementAtIndex(0).FindPropertyRelative("Clip").objectReferenceValue = _cue;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(_theme.FindSprite("panel"), Is.SameAs(_sprite));
            Assert.That(_theme.FindSprite("PANEL"), Is.Null);
            Assert.That(_theme.FindCue("ui_click"), Is.SameAs(_cue));
            Assert.That(_theme.FindCue("UI_CLICK"), Is.Null);
        }

        [TestCase(-10f, 0f)]
        [TestCase(10f, 1f)]
        [TestCase(0.3f, 0.3f)]
        [TestCase(float.NaN, 0f)]
        [TestCase(float.PositiveInfinity, 0f)]
        [TestCase(float.NegativeInfinity, 0f)]
        public void ProgressValuesRemainFiniteAndClamped(float input, float expected)
        {
            GameObject barObject = Child("Progress");
            Image fill = barObject.AddComponent<Image>();
            var bar = barObject.AddComponent<AevarethProgressBar>();
            bar.Configure(fill, _theme);
            bar.SetValue(input, false);
            Assert.That(fill.fillAmount, Is.EqualTo(expected));
            Assert.That(bar.DisplayedValue, Is.EqualTo(expected));
            Assert.That(bar.TargetValue, Is.EqualTo(expected));
        }

        [Test]
        public void DisabledProgressAcceptsTheLatestDisplayValueWithoutADeferredCallback()
        {
            GameObject barObject = Child("Progress");
            Image fill = barObject.AddComponent<Image>();
            var bar = barObject.AddComponent<AevarethProgressBar>();
            bar.Configure(fill, _theme);
            bar.enabled = false;
            bar.SetValue(0.65f);
            Lifecycle(bar, "OnDisable");
            Assert.That(fill.fillAmount, Is.EqualTo(0.65f));
            Assert.That(bar.TargetValue, Is.EqualTo(0.65f));
        }

        [Test]
        public void SafeAreaNormalizesPortraitInsetsAndClampsOversizedBounds()
        {
            Rect safe = AevarethSafeArea.Normalize(new Rect(0, 80, 1080, 2240), 1080, 2400);
            Assert.That(safe.xMin, Is.Zero);
            Assert.That(safe.xMax, Is.EqualTo(1f));
            Assert.That(safe.yMin, Is.EqualTo(80f / 2400f).Within(0.0001f));
            Assert.That(safe.yMax, Is.EqualTo(2320f / 2400f).Within(0.0001f));
            Assert.That(AevarethSafeArea.Normalize(new Rect(-10, -10, 1100, 1940), 1080, 1920),
                Is.EqualTo(new Rect(0, 0, 1, 1)));
        }

        [Test]
        public void SafeAreaColorSyncOnlyActsWhenAMarginExistsAndAveragesOpaqueSamples()
        {
            Assert.That(AevarethSafeAreaColorSync.HasUnsafeMargin(new Rect(0, 80, 1080, 2240), 1080, 2400), Is.True);
            Assert.That(AevarethSafeAreaColorSync.HasUnsafeMargin(new Rect(0, 0, 1080, 2400), 1080, 2400), Is.False);
            Assert.That(AevarethSafeAreaColorSync.HasUnsafeMargin(new Rect(0, 0, 0, 0), 1080, 2400), Is.False);
            Color fallback = new Color(.1f, .2f, .3f, 1f);
            Assert.That(AevarethSafeAreaColorSync.Average(new[] { Color.black, Color.white, new Color(1, 0, 0, 0) }, fallback),
                Is.EqualTo(new Color(.5f, .5f, .5f, 1f)));
            Assert.That(AevarethSafeAreaColorSync.Average(new Color[0], fallback), Is.EqualTo(fallback));
        }

        [TestCase(0, 1920)]
        [TestCase(1080, 0)]
        [TestCase(-1, 1920)]
        public void InvalidDisplayDimensionsHaveAFullAreaFallback(int width, int height)
        {
            Assert.That(AevarethSafeArea.Normalize(new Rect(0, 40, 1080, 1880), width, height),
                Is.EqualTo(new Rect(0, 0, 1, 1)));
        }

        [Test]
        public void InvalidSafeAreaCoordinatesHaveAFullAreaFallback()
        {
            Assert.That(AevarethSafeArea.Normalize(new Rect(float.NaN, 0, 1080, 1920), 1080, 1920),
                Is.EqualTo(new Rect(0, 0, 1, 1)));
            Assert.That(AevarethSafeArea.Normalize(new Rect(0, 0, 0, 0), 1080, 1920),
                Is.EqualTo(new Rect(0, 0, 1, 1)));
        }

        [Test]
        public void ScreenSpaceCameraSafeAreaFollowsItsRenderTargetAcrossPortraitAndWideResizes()
        {
            Camera camera = Child("Preview camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            _portraitTarget = new RenderTexture(432, 768, 24);
            _wideTarget = new RenderTexture(1024, 512, 24);
            camera.targetTexture = _portraitTarget;
            camera.aspect = 432f / 768f;
            GameObject canvasObject = Child("Preview Canvas");
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            RectTransform canvasRect = (RectTransform)canvas.transform;
            RectTransform container = (RectTransform)Child("New safe container", canvas.transform).transform;
            container.anchorMin = Vector2.one * 0.2f;
            container.anchorMax = Vector2.one * 0.8f;
            var safe = container.gameObject.AddComponent<AevarethSafeArea>();
            Canvas.ForceUpdateCanvases();
            Lifecycle(safe, "OnEnable");
            Assert.That(canvasRect.rect.width / canvasRect.rect.height, Is.EqualTo(432f / 768f).Within(0.001f));
            Assert.That(container.anchorMin.x, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(container.anchorMin.y, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(container.anchorMax.x, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(container.anchorMax.y, Is.EqualTo(1f).Within(0.0001f));
            camera.targetTexture = _wideTarget;
            // Match the explicit preview renderer when changing target dimensions.
            camera.aspect = 2f;
            if (GraphicsSettings.currentRenderPipeline == null) camera.Render();
            else RenderPipeline.SubmitRenderRequest(camera,
                new RenderPipeline.StandardRequest { destination = _wideTarget });
            Canvas.ForceUpdateCanvases();
            Lifecycle(safe, "LateUpdate");
            Assert.That(canvasRect.rect.width / canvasRect.rect.height, Is.EqualTo(2f).Within(0.001f));
            Assert.That(Vector2.Distance(container.rect.size, canvasRect.rect.size), Is.LessThan(0.01f));
            Assert.That(container.offsetMin, Is.EqualTo(Vector2.zero));
            Assert.That(container.offsetMax, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void RepeatedButtonConfigurationKeepsOneCosmeticListenerAndPreservesTheCommand()
        {
            Button button = Child("Native button").AddComponent<Button>();
            var feedback = button.gameObject.AddComponent<AevarethButtonFeedback>();
            int commands = 0;
            button.onClick.AddListener(() => commands++);
            for (int i = 0; i < 5; i++)
            {
                feedback.Configure(_theme, null);
                Lifecycle(feedback, "OnEnable");
            }
            Assert.That(ListenerCount(button.onClick), Is.EqualTo(2));
            button.onClick.Invoke();
            Assert.That(commands, Is.EqualTo(1));
            feedback.enabled = false;
            Lifecycle(feedback, "OnDisable");
            Assert.That(ListenerCount(button.onClick), Is.EqualTo(1));
            button.onClick.Invoke();
            Assert.That(commands, Is.EqualTo(2));
            feedback.enabled = true;
            Lifecycle(feedback, "OnEnable");
            Assert.That(ListenerCount(button.onClick), Is.EqualTo(2));
        }

        [Test]
        public void PointerAndFocusFeedbackCannotInvokeOrEnableACommand()
        {
            Button button = Child("Native button").AddComponent<Button>();
            var feedback = button.gameObject.AddComponent<AevarethButtonFeedback>();
            feedback.Configure(_theme, null);
            int commands = 0;
            button.onClick.AddListener(() => commands++);
            button.interactable = false;
            var pointer = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
            feedback.OnPointerDown(pointer);
            feedback.OnSelect(new BaseEventData(null));
            feedback.OnPointerUp(pointer);
            feedback.OnPointerExit(pointer);
            Assert.That(commands, Is.Zero);
            Assert.That(button.interactable, Is.False);
            Assert.That(button.transform.localScale, Is.EqualTo(Vector3.one));
        }

        [Test]
        public void FeedbackRespectsReducedMotionAndExistingBattleScaleOwnership()
        {
            Button button = Child("Native button").AddComponent<Button>();
            var feedback = button.gameObject.AddComponent<AevarethButtonFeedback>();
            feedback.Configure(_theme, null);
            AevarethUiPreferences.ReducedMotion = true;
            feedback.OnPointerDown(new PointerEventData(null) { button = PointerEventData.InputButton.Left });
            Assert.That(button.transform.localScale, Is.EqualTo(Vector3.one));
            AevarethUiPreferences.ReducedMotion = false;
            button.gameObject.AddComponent<BattleButtonMotion>();
            button.transform.localScale = Vector3.one * 1.12f;
            feedback.OnSelect(new BaseEventData(null));
            Lifecycle(feedback, "OnDisable");
            Assert.That(button.transform.localScale, Is.EqualTo(Vector3.one * 1.12f));
        }

        [Test]
        public void UiAudioKeepsOneNonSpatialVoiceAndReadsCurrentPreferences()
        {
            var audio = Child("UI Audio").AddComponent<AevarethUiAudio>();
            var authoredVoice = new GameObject("UI Audio Voice").AddComponent<AudioSource>();
            authoredVoice.transform.SetParent(audio.transform, false); authoredVoice.playOnAwake = false;
            typeof(AevarethUiAudio).GetField("_voice", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(audio, authoredVoice);
            for (int i = 0; i < 5; i++) { audio.Configure(_theme); audio.Play("missing"); }
            AudioSource[] voices = audio.GetComponentsInChildren<AudioSource>(true);
            Assert.That(voices.Length, Is.EqualTo(1));
            Assert.That(voices[0].spatialBlend, Is.Zero);
            Assert.That(voices[0].playOnAwake, Is.False);
            Assert.That(voices[0].loop, Is.False);
            AevarethUiPreferences.Muted = true;
            AevarethUiPreferences.UiVolume = 0.35f;
            audio.RefreshPreferences();
            Assert.That(voices[0].mute, Is.True);
            Assert.That(voices[0].volume, Is.EqualTo(0.35f));
            Lifecycle(audio, "OnDisable");
            Assert.That(voices[0].clip, Is.Null);
        }

        [Test]
        public void PreferencesShareExistingKeysAndBoundInvalidUiVolume()
        {
            PlayerPrefs.SetInt(AevarethUiPreferences.MutedKey, 1);
            PlayerPrefs.SetInt(AevarethUiPreferences.ReducedMotionKey, 1);
            Assert.That(AevarethUiPreferences.Muted, Is.True);
            Assert.That(AevarethUiPreferences.ReducedMotion, Is.True);
            AevarethUiPreferences.ReducedFlash = true;
            Assert.That(PlayerPrefs.GetInt(AevarethUiPreferences.ReducedFlashKey), Is.EqualTo(1));
            AevarethUiPreferences.UiVolume = -10f;
            Assert.That(AevarethUiPreferences.UiVolume, Is.Zero);
            AevarethUiPreferences.UiVolume = 10f;
            Assert.That(AevarethUiPreferences.UiVolume, Is.EqualTo(1f));
            AevarethUiPreferences.UiVolume = float.NaN;
            Assert.That(AevarethUiPreferences.UiVolume, Is.EqualTo(1f));
        }

        [Test]
        public void ModalRestoresItsPreviousFocusButDoesNotStealExternalFocus()
        {
            EventSystem events = Events();
            Button before = Child("Before modal").AddComponent<Button>();
            Button elsewhere = Child("External focus").AddComponent<Button>();
            AevarethModal modal = CreateModal("Modal", _root.transform, out Button inside);
            events.SetSelectedGameObject(before.gameObject);
            modal.Show();
            modal.Show();
            Assert.That(events.currentSelectedGameObject, Is.SameAs(inside.gameObject));
            modal.Hide();
            Assert.That(events.currentSelectedGameObject, Is.SameAs(before.gameObject));
            modal.Show();
            events.SetSelectedGameObject(elsewhere.gameObject);
            modal.Hide();
            Assert.That(events.currentSelectedGameObject, Is.SameAs(elsewhere.gameObject));
            Assert.That(modal.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
        }

        [Test]
        public void ClosingAnOuterModalCannotTakeFocusFromANestedModal()
        {
            EventSystem events = Events();
            AevarethModal outer = CreateModal("Outer", _root.transform, out _);
            AevarethModal inner = CreateModal("Inner", outer.transform, out Button innerFocus);
            outer.Show();
            inner.Show();
            outer.Hide();
            Assert.That(events.currentSelectedGameObject, Is.SameAs(innerFocus.gameObject));
        }

        [Test]
        public void HomeSettingsReserveTheirFooterSlotAndOwnOnlyOneOverlay()
        {
            AevarethSettingsPanel settings = CreateSettings(out HomeScreen home);
            // Apply SanctuaryScreen's fixed three-row geometry before installing the
            // extension: settings must not turn the status back into stretched anchors.
            Object.DestroyImmediate(settings);
            RectTransform footer = Find<RectTransform>(home.transform, "Farm Navigation");
            footer.sizeDelta = new Vector2(1080f, 472f);
            RectTransform status = Find<RectTransform>(home.transform, "Farm Status");
            PortraitResponsiveLayout.Place(status, 1080f * .36f, 88f, 1016f * .66f, 108f);
            RectTransform recenter = (RectTransform)Child("FarmRecenterButton", footer).transform;
            PortraitResponsiveLayout.Place(recenter, 1080f - 32f - 1016f * .15f, 236f, 1016f * .3f - 9f, 132f);
            Vector2 statusSize = status.sizeDelta, statusPosition = status.anchoredPosition;
            settings = home.gameObject.AddComponent<AevarethSettingsPanel>();
            settings.Configure(home, _theme, null);
            settings.Configure(home, _theme, null);
            int overlays = 0, launches = 0;
            RectTransform launch = null;
            foreach (RectTransform rect in home.GetComponentsInChildren<RectTransform>(true))
            {
                if (rect.name == "Presentation Settings Overlay") overlays++;
                if (rect.name == "PresentationSettingsButton")
                {
                    launches++;
                    launch = rect;
                    Assert.That(rect.anchorMin, Is.EqualTo(Vector2.zero));
                    Assert.That(rect.anchorMax, Is.EqualTo(Vector2.zero));
                    Assert.That(rect.anchoredPosition, Is.EqualTo(new Vector2(908f, 88f)));
                    Assert.That(rect.sizeDelta, Is.EqualTo(new Vector2(280f, 132f)));
                    Assert.That(rect.gameObject.layer, Is.EqualTo(5));
                }
            }
            Assert.That(overlays, Is.EqualTo(1));
            Assert.That(launches, Is.EqualTo(1));
            Assert.That(status.anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(status.anchorMax, Is.EqualTo(Vector2.zero));
            Assert.That(status.sizeDelta, Is.EqualTo(statusSize));
            Assert.That(status.anchoredPosition, Is.EqualTo(statusPosition));
            Canvas.ForceUpdateCanvases();
            Assert.That(Bounds(launch).Overlaps(Bounds(recenter)), Is.False, "Settings must not intercept MY FARM.");
            Assert.That(Bounds(launch).Overlaps(Bounds(status)), Is.False, "The farm status must remain readable.");
            Assert.That(home.CanOpenPresentationSettings, Is.True);

            Rect Bounds(RectTransform item)
            {
                var corners = new Vector3[4]; item.GetWorldCorners(corners);
                Vector2 min = footer.InverseTransformPoint(corners[0]);
                Vector2 max = footer.InverseTransformPoint(corners[2]);
                return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }
        }

        [Test]
        public void SettingsGuardHomeAndKeepNavigationInsideThePanelWithoutLoadingAProfile()
        {
            Events();
            AevarethSettingsPanel settings = CreateSettings(out HomeScreen home);
            Button launch = Find<Button>(home.transform, "PresentationSettingsButton");
            EventSystem.current.SetSelectedGameObject(launch.gameObject);
            settings.Open();
            Assert.That(settings.IsOpen, Is.True);
            Assert.That(home.IsCollectionOpen, Is.True);
            Assert.That(home.CanOpenPresentationSettings, Is.False);
            Assert.That(launch.interactable, Is.False);
            Transform overlay = Find<RectTransform>(home.transform, "Presentation Settings Overlay");
            foreach (Selectable control in overlay.GetComponentsInChildren<Selectable>())
            {
                Assert.That(control.navigation.mode, Is.EqualTo(Navigation.Mode.Explicit));
                Assert.That(control.navigation.selectOnUp.transform.IsChildOf(overlay), Is.True);
                Assert.That(control.navigation.selectOnDown.transform.IsChildOf(overlay), Is.True);
                Assert.That(control.navigation.selectOnLeft, Is.Null);
                Assert.That(control.navigation.selectOnRight, Is.Null);
            }
            settings.Close();
            Assert.That(home.IsCollectionOpen, Is.False);
            Assert.That(launch.interactable, Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(launch.gameObject));
            Assert.That(home.enabled, Is.False, "The profile-loading Home lifecycle remains disabled in this fixture.");
        }

        [Test]
        public void DisabledSettingsReleaseTheHomeGuardAndRemoveOnlyTheirListeners()
        {
            AevarethSettingsPanel settings = CreateSettings(out HomeScreen home);
            Button launch = Find<Button>(home.transform, "PresentationSettingsButton");
            settings.Open();
            settings.enabled = false;
            Lifecycle(settings, "OnDisable");
            Assert.That(home.IsCollectionOpen, Is.False);
            Assert.That(settings.IsOpen, Is.False);
            Assert.That(launch.interactable, Is.False);
            Assert.That(ListenerCount(launch.onClick), Is.EqualTo(1), "Only the separate cosmetic feedback listener remains.");
        }

        [Test]
        public void SettingsOnlyWritePreferencesWhileTheirPanelIsOpen()
        {
            AevarethSettingsPanel settings = CreateSettings(out HomeScreen home);
            Toggle motion = Find<Toggle>(home.transform, "Reduce Motion");
            settings.Open();
            motion.isOn = true;
            Assert.That(AevarethUiPreferences.ReducedMotion, Is.True);
            settings.Close();
            motion.isOn = false;
            Assert.That(AevarethUiPreferences.ReducedMotion, Is.True,
                "A hidden presentation control must not change preferences.");
            Assert.That(home.enabled, Is.False);
        }

        private AevarethSettingsPanel CreateSettings(out HomeScreen home)
        {
            GameObject homeObject = Child("Home fixture");
            homeObject.SetActive(false);
            homeObject.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            home = homeObject.AddComponent<HomeScreen>();
            home.enabled = false; // Never run RefreshParty or construct AppRoot in a UI test.
            GameObject footer = Child("Farm Navigation", homeObject.transform);
            ((RectTransform)footer.transform).sizeDelta = new Vector2(1080, 330);
            Text status = Child("Farm Status", footer.transform).AddComponent<Text>();
            status.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            status.rectTransform.anchorMax = new Vector2(0.95f, 0.27f);
            var settings = homeObject.AddComponent<AevarethSettingsPanel>();
            homeObject.SetActive(true);
            settings.Configure(home, _theme, null);
            return settings;
        }

        private AevarethModal CreateModal(string name, Transform parent, out Button focus)
        {
            GameObject modalObject = Child(name, parent);
            CanvasGroup group = modalObject.AddComponent<CanvasGroup>();
            focus = Child("Initial focus", modalObject.transform).AddComponent<Button>();
            var modal = modalObject.AddComponent<AevarethModal>();
            modal.Configure(group, focus);
            return modal;
        }

        private EventSystem Events()
        {
            if (_events != null) return _events;
            _previousEvents = EventSystem.current;
            _events = Child("UI test EventSystem").AddComponent<EventSystem>();
            if (!IsRegistered(_events)) Lifecycle(_events, "OnEnable");
            EventSystem.current = _events;
            return _events;
        }

        private GameObject Child(string name, Transform parent = null)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(parent != null ? parent : _root.transform, false);
            return child;
        }

        private static T Find<T>(Transform root, string name) where T : Component
        {
            foreach (T component in root.GetComponentsInChildren<T>(true))
                if (component.name == name) return component;
            Assert.Fail("Missing fixture component: " + name);
            return null;
        }

        private static void Lifecycle(Object component, string name)
        {
            MethodInfo method = component.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(component, null);
        }

        private static int ListenerCount(UnityEventBase callback)
        {
            // Runtime UnityEvent listeners are not exposed by the persistent-listener API.
            MethodInfo prepare = typeof(UnityEventBase).GetMethod("PrepareInvoke", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(prepare, Is.Not.Null);
            return ((ICollection)prepare.Invoke(callback, null)).Count;
        }

        private static bool IsRegistered(EventSystem events)
        {
            FieldInfo registry = typeof(EventSystem).GetField("m_EventSystems", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(registry, Is.Not.Null);
            return ((IList<EventSystem>)registry.GetValue(null)).Contains(events);
        }
    }
}
