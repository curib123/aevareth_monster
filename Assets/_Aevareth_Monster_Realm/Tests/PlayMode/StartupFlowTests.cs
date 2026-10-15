using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed class StartupFlowTests
    {
        private const string BootstrapPath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Bootstrap/Bootstrap.unity";
        private const string OnboardingPath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Onboarding/Onboarding.unity";
        private const string CharacterPath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Character Creation/Character Creation.unity";
        private const string StarterPath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Starter Selection/Starter Selection.unity";
        private const string HomePath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity";
        private const float TimeoutSeconds = 10f;
        private JourneyProfileFileScope _profileFiles;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return DestroyAppRoots();
            _profileFiles = new JourneyProfileFileScope(ProfilePath);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            try
            {
                yield return DestroyAppRoots();
            }
            finally
            {
                _profileFiles?.Dispose();
                _profileFiles = null;
            }
        }

        [UnityTest]
        public IEnumerator BootstrapOpensOnboardingWithPersistentAppRoot()
        {
            yield return OpenBootstrap();

            var roots = PersistentAppRoots();
            Assert.That(roots, Has.Length.EqualTo(1),
                "Bootstrap should create exactly one persistent AppRoot.");
            Assert.That(roots[0].name, Is.EqualTo("AppRoot"));
            Assert.That(roots[0].activeInHierarchy, Is.True);
        }

        [UnityTest]
        public IEnumerator ReopeningBootstrapPreservesAppRootInstance()
        {
            yield return OpenBootstrap();
            var original = OnlyPersistentAppRoot();

            yield return OpenBootstrap();

            Assert.That(OnlyPersistentAppRoot(), Is.SameAs(original),
                "Returning through Bootstrap should retain the original AppRoot.");
        }

        [UnityTest]
        public IEnumerator CloningAppRootDestroysDuplicate()
        {
            yield return OpenBootstrap();
            var original = OnlyPersistentAppRoot();

            var duplicate = Object.Instantiate(original);
            yield return WaitFor(() => duplicate == null,
                "A duplicate AppRoot should destroy itself.");

            Assert.That(OnlyPersistentAppRoot(), Is.SameAs(original),
                "Rejecting a duplicate should preserve the original AppRoot.");
        }

        [UnityTest]
        public IEnumerator BeginJourneyOpensCharacterSelectionOnceWithSameAppRoot()
        {
            yield return OpenBootstrap();
            var original = OnlyPersistentAppRoot();
            var button = Resources.FindObjectsOfTypeAll<Button>().SingleOrDefault(
                candidate => candidate.gameObject.scene.path == OnboardingPath &&
                    candidate.name == "BeginJourneyButton");
            Assert.That(button, Is.Not.Null, "Onboarding should expose Begin Your Journey.");
            Assert.That(button.interactable, Is.True);

            var characterLoads = 0;
            void RecordCharacterLoad(Scene scene, LoadSceneMode mode)
            {
                if (scene.path == CharacterPath)
                    characterLoads++;
            }

            SceneManager.sceneLoaded += RecordCharacterLoad;
            try
            {
                button.onClick.Invoke();
                button.onClick.Invoke();
                yield return WaitFor(() => SceneManager.GetActiveScene().path == CharacterPath,
                    "Begin Your Journey should activate character selection.");
                yield return null;

                Assert.That(characterLoads, Is.EqualTo(1),
                    "Repeated activation during loading should load character selection once.");
                Assert.That(OnlyPersistentAppRoot(), Is.SameAs(original));
            }
            finally
            {
                SceneManager.sceneLoaded -= RecordCharacterLoad;
            }
        }

        [UnityTest]
        public IEnumerator KeyboardSubmitOpensCharacterSelectionWithSameAppRoot()
        {
            using var inputScope = new BackgroundInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var ignoreHostState = IgnoreOtherDeviceState(keyboard);
            InputSystem.onEvent += ignoreHostState;
            try
            {
                yield return OpenBootstrap();
                var original = OnlyPersistentAppRoot();

                // This uses the configured Submit binding and the screen's default selection.
                // A missing binding, disabled UI module, or lost button selection must fail.
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;

                yield return WaitFor(() => SceneManager.GetActiveScene().path == CharacterPath,
                    "Keyboard Submit should activate character selection through the UI input module.");
                Assert.That(OnlyPersistentAppRoot(), Is.SameAs(original));
            }
            finally
            {
                InputSystem.onEvent -= ignoreHostState;
                if (keyboard.added)
                    InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator KeyboardNavigationSelectsWayfarerAndConfirmsCharacter()
        {
            using var inputScope = new BackgroundInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var ignoreHostState = IgnoreOtherDeviceState(keyboard);
            InputSystem.onEvent += ignoreHostState;
            try
            {
                yield return OpenBootstrap();
                var original = OnlyPersistentAppRoot();
                FindButton("BeginJourneyButton").onClick.Invoke();
                yield return WaitForScene(CharacterPath);

                yield return PressKey(keyboard, Key.RightArrow);
                Assert.That(EventSystem.current.currentSelectedGameObject,
                    Is.SameAs(FindButton("CharacterChoice_wayfarer").gameObject),
                    "Right navigation should focus the second adventurer card.");
                yield return PressKey(keyboard, Key.Enter);
                Assert.That(CurrentChoiceScreen().SelectedId, Is.EqualTo("wayfarer"),
                    "Keyboard Submit should select the focused adventurer card.");

                EventSystem.current.SetSelectedGameObject(FindButton("ConfirmSelectionButton").gameObject);
                yield return PressKey(keyboard, Key.Enter);
                yield return WaitForScene(StarterPath);

                Assert.That(AppRoot.Instance.Profile.CharacterId, Is.EqualTo("wayfarer"));
                Assert.That(OnlyPersistentAppRoot(), Is.SameAs(original));
                Assert.That(File.Exists(ProfilePath), Is.False,
                    "Confirming an adventurer must leave the starter choice uncommitted.");
            }
            finally
            {
                InputSystem.onEvent -= ignoreHostState;
                if (keyboard.added)
                    InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator PointerClicksCompleteSelectionsWithSameAppRoot()
        {
            using var inputScope = new BackgroundInputScope();
            var mouse = InputSystem.AddDevice<Mouse>();
            var ignoreHostState = IgnoreOtherDeviceState(mouse);
            InputSystem.onEvent += ignoreHostState;
            try
            {
                yield return OpenBootstrap();
                var original = OnlyPersistentAppRoot();
                var button = Resources.FindObjectsOfTypeAll<Button>().SingleOrDefault(
                    candidate => candidate.gameObject.scene.path == OnboardingPath &&
                        candidate.name == "BeginJourneyButton");
                Assert.That(button, Is.Not.Null, "Onboarding should expose Begin Your Journey.");
                yield return ClickButton(mouse, button);

                yield return WaitFor(() => SceneManager.GetActiveScene().path == CharacterPath,
                    "A pointer click should activate character selection through the UI raycaster.");
                yield return null;
                yield return ClickButton(mouse, FindButton("CharacterChoice_wayfarer"));
                Assert.That(CurrentChoiceScreen().SelectedId, Is.EqualTo("wayfarer"));
                yield return ClickButton(mouse, FindButton("ConfirmSelectionButton"));
                yield return WaitForScene(StarterPath);
                yield return ClickButton(mouse, FindButton("StarterChoice_flampio"));
                Assert.That(CurrentChoiceScreen().SelectedId, Is.EqualTo("flampio"));
                yield return ClickButton(mouse, FindButton("ConfirmSelectionButton"));
                yield return WaitForScene(HomePath);

                Assert.That(AppRoot.Instance.Profile.CharacterId, Is.EqualTo("wayfarer"));
                Assert.That(AppRoot.Instance.Profile.StarterId, Is.EqualTo("flampio"));
                Assert.That(OnlyPersistentAppRoot(), Is.SameAs(original));
            }
            finally
            {
                InputSystem.onEvent -= ignoreHostState;
                if (mouse.added)
                    InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator ConfirmedChoicesSurviveBackNavigationAndReloadIntoVisibleHome()
        {
            yield return OpenBootstrap();
            var original = OnlyPersistentAppRoot();
            FindButton("BeginJourneyButton").onClick.Invoke();
            yield return WaitForScene(CharacterPath);

            FindButton("CharacterChoice_wayfarer").onClick.Invoke();
            FindButton("ConfirmSelectionButton").onClick.Invoke();
            yield return WaitForScene(StarterPath);
            Assert.That(AppRoot.Instance.Profile.CharacterId, Is.EqualTo("wayfarer"));

            FindButton("StarterChoice_aquafin").onClick.Invoke();
            FindButton("BackButton").onClick.Invoke();
            yield return WaitForScene(CharacterPath);
            Assert.That(CurrentChoiceScreen().SelectedId, Is.EqualTo("wayfarer"),
                "Going back should retain the chosen character.");

            FindButton("ConfirmSelectionButton").onClick.Invoke();
            yield return WaitForScene(StarterPath);
            Assert.That(CurrentChoiceScreen().SelectedId, Is.EqualTo("aquafin"),
                "Reconfirming the same character should retain the chosen starter.");
            Assert.That(OnlyPersistentAppRoot(), Is.SameAs(original));

            var homeLoads = 0;
            void RecordHomeLoad(Scene scene, LoadSceneMode mode)
            {
                if (scene.path == HomePath)
                    homeLoads++;
            }

            SceneManager.sceneLoaded += RecordHomeLoad;
            try
            {
                var confirm = FindButton("ConfirmSelectionButton");
                confirm.onClick.Invoke();
                confirm.onClick.Invoke();
                yield return WaitForScene(HomePath);
                yield return null;

                Assert.That(homeLoads, Is.EqualTo(1),
                    "Repeated confirmation during loading should open Home once.");
                Assert.That(OnlyPersistentAppRoot(), Is.SameAs(original));
                Assert.That(AppRoot.Instance.HasCompleteProfile, Is.True);
                AssertHomeDestination("Wayfarer", "Aquafin");

                var saved = new JourneyProfileStore(ProfilePath).Load();
                Assert.That(saved.CharacterId, Is.EqualTo("wayfarer"));
                Assert.That(saved.StarterId, Is.EqualTo("aquafin"));
                Assert.That(saved.IsComplete, Is.True);

                yield return DestroyAppRoots();
                yield return OpenBootstrap();
                var resumed = OnlyPersistentAppRoot();
                Assert.That(AppRoot.Instance.Profile.CharacterId, Is.EqualTo("wayfarer"));
                Assert.That(AppRoot.Instance.Profile.StarterId, Is.EqualTo("aquafin"));
                FindButton("BeginJourneyButton").onClick.Invoke();
                yield return WaitForScene(HomePath);
                AssertHomeDestination("Wayfarer", "Aquafin");
                Assert.That(OnlyPersistentAppRoot(), Is.SameAs(resumed));
                Assert.That(homeLoads, Is.EqualTo(2),
                    "Continue should return directly to Home after a completed journey reloads.");
            }
            finally
            {
                SceneManager.sceneLoaded -= RecordHomeLoad;
            }
        }

        [UnityTest]
        public IEnumerator UnsavedStarterDraftReturnsToStarterSelectionFromOnboarding()
        {
            yield return OpenBootstrap();
            var original = OnlyPersistentAppRoot();
            FindButton("BeginJourneyButton").onClick.Invoke();
            yield return WaitForScene(CharacterPath);
            FindButton("CharacterChoice_wayfarer").onClick.Invoke();
            FindButton("ConfirmSelectionButton").onClick.Invoke();
            yield return WaitForScene(StarterPath);
            FindButton("StarterChoice_aquafin").onClick.Invoke();
            Assert.That(AppRoot.Instance.HasCompleteProfile, Is.False,
                "An unconfirmed starter draft must not unlock Continue to Home.");
            Assert.That(File.Exists(ProfilePath), Is.False);

            FindButton("BackButton").onClick.Invoke();
            yield return WaitForScene(CharacterPath);
            FindButton("BackButton").onClick.Invoke();
            yield return WaitForScene(OnboardingPath);

            FindButton("BeginJourneyButton").onClick.Invoke();
            yield return WaitForScene(StarterPath);

            Assert.That(OnlyPersistentAppRoot(), Is.SameAs(original));
            Assert.That(CurrentChoiceScreen().SelectedId, Is.EqualTo("aquafin"));
            Assert.That(AppRoot.Instance.Profile.CharacterId, Is.EqualTo("wayfarer"));
            Assert.That(AppRoot.Instance.HasCompleteProfile, Is.False);
            Assert.That(File.Exists(ProfilePath), Is.False,
                "Returning through the title must not save an unconfirmed starter.");
        }

        [UnityTest]
        public IEnumerator SavedCharacterResumesAtStarterSelection()
        {
            new JourneyProfileStore(ProfilePath).Save(new JourneyProfile("wanderer"));
            yield return OpenBootstrap();
            var original = OnlyPersistentAppRoot();

            FindButton("BeginJourneyButton").onClick.Invoke();
            yield return WaitForScene(StarterPath);

            Assert.That(AppRoot.Instance.Profile.CharacterId, Is.EqualTo("wanderer"));
            Assert.That(AppRoot.Instance.Profile.StarterId, Is.Empty);
            Assert.That(AppRoot.Instance.HasCompleteProfile, Is.False);
            Assert.That(OnlyPersistentAppRoot(), Is.SameAs(original));
        }

        [UnityTest]
        public IEnumerator SavedContinueAndEditPartyUsePointerAndDisplaySavedChoices()
        {
            new JourneyProfileStore(ProfilePath).Save(new JourneyProfile("wayfarer", "aquafin"));
            using var inputScope = new BackgroundInputScope();
            var mouse = InputSystem.AddDevice<Mouse>();
            var ignoreHostState = IgnoreOtherDeviceState(mouse);
            InputSystem.onEvent += ignoreHostState;
            try
            {
                yield return OpenBootstrap();
                var original = OnlyPersistentAppRoot();
                var begin = FindButton("BeginJourneyButton");
                Assert.That(begin.GetComponentInChildren<Text>().text, Is.EqualTo("Continue"));
                yield return ClickButton(mouse, begin);
                yield return WaitForScene(HomePath);
                AssertHomeDestination("Wayfarer", "Aquafin");

                yield return ClickButton(mouse, FindButton("EditPartyButton"));
                yield return WaitForScene(CharacterPath);
                Assert.That(CurrentChoiceScreen().SelectedId, Is.EqualTo("wayfarer"));
                yield return ClickButton(mouse, FindButton("CharacterChoice_wanderer"));
                yield return ClickButton(mouse, FindButton("ConfirmSelectionButton"));
                yield return WaitForScene(StarterPath);
                yield return ClickButton(mouse, FindButton("StarterChoice_flampio"));
                yield return ClickButton(mouse, FindButton("ConfirmSelectionButton"));
                yield return WaitForScene(HomePath);

                AssertHomeDestination("Wanderer", "Flampio");
                Assert.That(OnlyPersistentAppRoot(), Is.SameAs(original));
                var saved = new JourneyProfileStore(ProfilePath).Load();
                Assert.That(saved.CharacterId, Is.EqualTo("wanderer"));
                Assert.That(saved.StarterId, Is.EqualTo("flampio"));
            }
            finally
            {
                InputSystem.onEvent -= ignoreHostState;
                if (mouse.added)
                    InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator HomeReturnToTitleAndContinueUsePointerWithSavedChoices()
        {
            new JourneyProfileStore(ProfilePath).Save(new JourneyProfile("wanderer", "flampio"));
            using var inputScope = new BackgroundInputScope();
            var mouse = InputSystem.AddDevice<Mouse>();
            var ignoreHostState = IgnoreOtherDeviceState(mouse);
            InputSystem.onEvent += ignoreHostState;
            try
            {
                yield return OpenBootstrap();
                var original = OnlyPersistentAppRoot();
                yield return ClickButton(mouse, FindButton("BeginJourneyButton"));
                yield return WaitForScene(HomePath);
                AssertHomeDestination("Wanderer", "Flampio");

                yield return ClickButton(mouse, FindButton("ReturnToTitleButton"));
                yield return WaitForScene(OnboardingPath);
                var begin = FindButton("BeginJourneyButton");
                Assert.That(begin.GetComponentInChildren<Text>().text, Is.EqualTo("Continue"));
                yield return ClickButton(mouse, begin);
                yield return WaitForScene(HomePath);

                AssertHomeDestination("Wanderer", "Flampio");
                Assert.That(OnlyPersistentAppRoot(), Is.SameAs(original));
                Assert.That(AppRoot.Instance.HasCompleteProfile, Is.True);
                var saved = new JourneyProfileStore(ProfilePath).Load();
                Assert.That(saved.CharacterId, Is.EqualTo("wanderer"));
                Assert.That(saved.StarterId, Is.EqualTo("flampio"));
            }
            finally
            {
                InputSystem.onEvent -= ignoreHostState;
                if (mouse.added)
                    InputSystem.RemoveDevice(mouse);
            }
        }

        private static string ProfilePath =>
            Path.Combine(Application.persistentDataPath, "journey-profile.json");

        private static void AssertHomeDestination(string characterName, string starterName)
        {
            var scene = SceneManager.GetActiveScene();
            Assert.That(scene.path, Is.EqualTo(HomePath));
            var canvas = Resources.FindObjectsOfTypeAll<Canvas>().FirstOrDefault(candidate =>
                candidate.gameObject.scene == scene && candidate.isActiveAndEnabled);
            Assert.That(canvas, Is.Not.Null,
                "A successful journey must open a visible Home canvas instead of a blank scene.");
            var screen = Resources.FindObjectsOfTypeAll<MonoBehaviour>().SingleOrDefault(candidate =>
                candidate != null && candidate.gameObject.scene == scene &&
                candidate.GetType().FullName == "Aevareth.UI.HomeScreen");
            Assert.That(screen, Is.Not.Null, "Home should own its journey summary and navigation.");
            Assert.That(screen.isActiveAndEnabled, Is.True);

            AssertHomeLabel("CharacterName", characterName);
            AssertHomeLabel("StarterName", starterName);
            Assert.That(FindButton("EditPartyButton").isActiveAndEnabled, Is.True);
            Assert.That(FindButton("ReturnToTitleButton").isActiveAndEnabled, Is.True);
        }

        private static void AssertHomeLabel(string name, string expectedText)
        {
            var label = Resources.FindObjectsOfTypeAll<Text>().SingleOrDefault(candidate =>
                candidate.gameObject.scene == SceneManager.GetActiveScene() && candidate.name == name);
            Assert.That(label, Is.Not.Null, $"Home should display {name}.");
            Assert.That(label.isActiveAndEnabled, Is.True, $"{name} should be visible.");
            Assert.That(label.text, Is.EqualTo(expectedText));
        }

        private static Button FindButton(string name)
        {
            var button = Resources.FindObjectsOfTypeAll<Button>().SingleOrDefault(candidate =>
                candidate.gameObject.scene == SceneManager.GetActiveScene() && candidate.name == name);
            Assert.That(button, Is.Not.Null, $"The active scene should expose {name}.");
            Assert.That(button.interactable, Is.True, $"{name} should be ready for activation.");
            return button;
        }

        private static ChoiceSelectionScreen CurrentChoiceScreen()
        {
            var screen = Resources.FindObjectsOfTypeAll<ChoiceSelectionScreen>().SingleOrDefault(candidate =>
                candidate.gameObject.scene == SceneManager.GetActiveScene());
            Assert.That(screen, Is.Not.Null, "The active selection scene should own its choices.");
            return screen;
        }

        private static IEnumerator WaitForScene(string path)
        {
            yield return WaitFor(() => SceneManager.GetActiveScene().path == path,
                $"The requested scene should become active: {path}");
            yield return null;
        }

        private static IEnumerator ClickButton(Mouse mouse, Button button)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var canvas = button.GetComponentInParent<Canvas>();
            var position = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,
                rect.TransformPoint(rect.rect.center));

            // Exercise Point, Click, and raycasting instead of invoking the button callback.
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return null;
            InputSystem.QueueStateEvent(mouse,
                new MouseState { position = position }.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return null;
        }

        private static IEnumerator PressKey(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        private sealed class BackgroundInputScope : IDisposable
        {
            private readonly InputSettings _originalSettings;
            private readonly HideFlags _originalHideFlags;
            private readonly InputSettings _testSettings;

            public BackgroundInputScope()
            {
                _originalSettings = InputSystem.settings;
                _originalHideFlags = _originalSettings.hideFlags;
                _originalSettings.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                // InputManager.settings destroys exact HideAndDontSave defaults on replacement.
                // Temporarily take ownership while retaining the hidden and unload-protection flags.
                if (_originalSettings.hideFlags == HideFlags.HideAndDontSave)
                    _originalSettings.hideFlags &= ~HideFlags.NotEditable;
                _testSettings = Object.Instantiate(_originalSettings);
                _testSettings.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                _testSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                _testSettings.editorInputBehaviorInPlayMode =
                    InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                InputSystem.settings = _testSettings;
            }

            public void Dispose()
            {
                InputSystem.settings = _originalSettings;
                _originalSettings.hideFlags = _originalHideFlags;
                Object.DestroyImmediate(_testSettings);
            }
        }

        private static Action<InputEventPtr, InputDevice> IgnoreOtherDeviceState(InputDevice testDevice)
        {
            return (eventPtr, device) =>
            {
                if (device != testDevice &&
                    (eventPtr.IsA<StateEvent>() || eventPtr.IsA<DeltaStateEvent>()))
                    eventPtr.handled = true;
            };
        }

        private static IEnumerator OpenBootstrap()
        {
            var loading = SceneManager.LoadSceneAsync(BootstrapPath, LoadSceneMode.Single);
            Assert.That(loading, Is.Not.Null);
            yield return WaitFor(() => loading.isDone, "Bootstrap should finish loading.");
            yield return WaitFor(() => SceneManager.GetActiveScene().path == OnboardingPath,
                "Bootstrap should activate Onboarding automatically.");
            yield return null;
        }

        private static IEnumerator WaitFor(Func<bool> condition, string failureMessage)
        {
            var deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline)
                yield return null;

            Assert.That(condition(), Is.True, failureMessage);
        }

        private static GameObject OnlyPersistentAppRoot()
        {
            var roots = PersistentAppRoots();
            Assert.That(roots, Has.Length.EqualTo(1), "Expected exactly one persistent AppRoot.");
            return roots[0];
        }

        private static GameObject[] PersistentAppRoots()
        {
            return AppRoots().Where(root => root.scene.name == "DontDestroyOnLoad").ToArray();
        }

        private static GameObject[] AppRoots()
        {
            return Resources.FindObjectsOfTypeAll<GameObject>().Where(candidate =>
                candidate.scene.IsValid() && candidate.scene.isLoaded &&
                candidate.transform.parent == null &&
                (candidate.name == "AppRoot" || candidate.name == "AppRoot(Clone)")).ToArray();
        }

        private static IEnumerator DestroyAppRoots()
        {
            foreach (var root in AppRoots())
                Object.Destroy(root);

            yield return null;
        }
    }
}
