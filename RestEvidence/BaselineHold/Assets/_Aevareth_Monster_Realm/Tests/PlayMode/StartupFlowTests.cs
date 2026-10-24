using System;
using System.Collections;
using System.Collections.Generic;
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
        // Cold scene activation can block an Editor frame while large illustrated assets upload.
        // Keep native input assertions at ten seconds; allow scene I/O its own bounded budget.
        private const float SceneLoadTimeoutSeconds = 30f;
        private readonly List<InputDevice> _devices = new List<InputDevice>();
        private readonly List<Action<InputEventPtr,InputDevice>> _filters = new List<Action<InputEventPtr,InputDevice>>();
        private readonly List<BackgroundInputScope> _inputScopes = new List<BackgroundInputScope>();
        private JourneyProfileFileScope _profileFiles;
        private JourneyProfileFileScope _worldFiles;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return DestroyAppRoots();
            _profileFiles = new JourneyProfileFileScope(ProfilePath);
            _worldFiles = new JourneyProfileFileScope(Path.Combine(Application.persistentDataPath, "world-progress.json"));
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
                // A nested Unity coroutine assertion does not dispose the suspended parent iterator.
                // Release fixture input here even when a test's local finally was never reached.
                foreach (var filter in _filters) InputSystem.onEvent -= filter;
                _filters.Clear();
                foreach (var device in _devices) if(device.added) InputSystem.RemoveDevice(device);
                _devices.Clear();
                for(int i=_inputScopes.Count-1;i>=0;i--) _inputScopes[i].Dispose();
                _inputScopes.Clear();
                _worldFiles?.Dispose();
                _worldFiles = null;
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
            using var inputScope = CreateInputScope();
            var keyboard = TrackDevice(InputSystem.AddDevice<Keyboard>());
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
        public IEnumerator DisablingAndReenablingUiInputRetainsStationaryPointer()
        {
            using var inputScope = CreateInputScope();
            var mouse = TrackDevice(InputSystem.AddDevice<Mouse>());
            var ignoreHostState = IgnoreOtherDeviceState(mouse);
            InputSystem.onEvent += ignoreHostState;
            try
            {
                yield return OpenBootstrap();
                var button = FindButton("BeginJourneyButton");
                var rect = (RectTransform)button.transform;
                var canvas = button.GetComponentInParent<Canvas>();
                var position = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,
                    rect.TransformPoint(rect.rect.center));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
                yield return null;

                var module = EventSystem.current.currentInputModule as
                    UnityEngine.InputSystem.UI.InputSystemUIInputModule;
                Assert.That(module, Is.Not.Null);
                module.enabled = false;
                yield return null;
                Assert.That(module.point.action.enabled, Is.False,
                    "Disabling the input module must release its owned Point action.");

                module.enabled = true;
                yield return null;
                yield return ClickButton(mouse, button);
                yield return WaitForScene(CharacterPath);
            }
            finally
            {
                InputSystem.onEvent -= ignoreHostState;
                if (mouse.added) InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator KeyboardNavigationSelectsWayfarerAndConfirmsCharacter()
        {
            using var inputScope = CreateInputScope();
            var keyboard = TrackDevice(InputSystem.AddDevice<Keyboard>());
            var ignoreHostState = IgnoreOtherDeviceState(keyboard);
            InputSystem.onEvent += ignoreHostState;
            try
            {
                yield return OpenBootstrap();
                var original = OnlyPersistentAppRoot();
                FindButton("BeginJourneyButton").onClick.Invoke();
                yield return WaitForScene(CharacterPath);
                SetCharacterInputs("Aelia", "21");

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
                var saved = new JourneyProfileStore(ProfilePath).Load();
                Assert.That(saved.CharacterId, Is.EqualTo("wayfarer"));
                Assert.That(saved.CharacterName, Is.EqualTo("Aelia"));
                Assert.That(saved.CharacterAge, Is.EqualTo(21));
                Assert.That(saved.StarterId, Is.Empty,
                    "The character details must be saved before a companion is confirmed.");

                yield return PressKey(keyboard, Key.RightArrow);
                Assert.That(EventSystem.current.currentSelectedGameObject,
                    Is.SameAs(FindButton("StarterChoice_aquafin").gameObject));
                yield return PressKey(keyboard, Key.Enter);
                yield return WaitFor(() => CurrentChoiceScreen().SelectedId == "aquafin" &&
                    Mathf.Abs(FindCarousel().horizontalNormalizedPosition - 0.5f) < 0.015f,
                    "Keyboard navigation should select and center the next companion.");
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
            using var inputScope = CreateInputScope();
            var mouse = TrackDevice(InputSystem.AddDevice<Mouse>());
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

                yield return WaitForScene(CharacterPath);
                SetCharacterInputs("Aelia", "21");
                yield return ClickButton(mouse, FindButton("CharacterChoice_wayfarer"));
                Assert.That(CurrentChoiceScreen().SelectedId, Is.EqualTo("wayfarer"));
                yield return ClickButton(mouse, FindButton("ConfirmSelectionButton"));
                yield return WaitForScene(StarterPath);
                yield return ClickButton(mouse, FindButton("StarterChoice_leafkit"));
                Assert.That(CurrentChoiceScreen().SelectedId, Is.EqualTo("leafkit"));
                yield return ClickButton(mouse, FindButton("ConfirmSelectionButton"));
                yield return WaitForHomeViaMap();

                Assert.That(AppRoot.Instance.Profile.CharacterId, Is.EqualTo("wayfarer"));
                Assert.That(AppRoot.Instance.Profile.StarterId, Is.EqualTo("leafkit"));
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
            SetCharacterInputs("Aelia", "21");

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
                yield return WaitForHomeViaMap();
                yield return null;

                Assert.That(homeLoads, Is.EqualTo(1),
                    "Repeated confirmation during loading should open Home once.");
                Assert.That(OnlyPersistentAppRoot(), Is.SameAs(original));
                Assert.That(AppRoot.Instance.HasCompleteProfile, Is.True);
                AssertHomeDestination("Aelia", "Aquafin");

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
                yield return WaitForScene(CharacterPath);
                AssertCharacterInputs("Aelia", "21");
                FindButton("ConfirmSelectionButton").onClick.Invoke();
                yield return WaitForScene(StarterPath);
                FindButton("ConfirmSelectionButton").onClick.Invoke();
                yield return WaitForHomeViaMap();
                AssertHomeDestination("Aelia", "Aquafin");
                Assert.That(OnlyPersistentAppRoot(), Is.SameAs(resumed));
                Assert.That(homeLoads, Is.EqualTo(2),
                    "Confirming the restored character and companion should return to Home.");
            }
            finally
            {
                SceneManager.sceneLoaded -= RecordHomeLoad;
            }
        }

        [UnityTest]
        public IEnumerator UnsavedStarterDraftReturnsThroughCharacterSelectionFromOnboarding()
        {
            yield return OpenBootstrap();
            var original = OnlyPersistentAppRoot();
            FindButton("BeginJourneyButton").onClick.Invoke();
            yield return WaitForScene(CharacterPath);
            SetCharacterInputs("Aelia", "21");
            FindButton("CharacterChoice_wayfarer").onClick.Invoke();
            FindButton("ConfirmSelectionButton").onClick.Invoke();
            yield return WaitForScene(StarterPath);
            FindButton("StarterChoice_aquafin").onClick.Invoke();
            Assert.That(AppRoot.Instance.HasCompleteProfile, Is.False,
                "An unconfirmed starter draft must not unlock Continue to Home.");
            Assert.That(new JourneyProfileStore(ProfilePath).Load().StarterId, Is.Empty);

            FindButton("BackButton").onClick.Invoke();
            yield return WaitForScene(CharacterPath);
            FindButton("BackButton").onClick.Invoke();
            yield return WaitForScene(OnboardingPath);

            FindButton("BeginJourneyButton").onClick.Invoke();
            yield return WaitForScene(CharacterPath);
            AssertCharacterInputs("Aelia", "21");
            FindButton("ConfirmSelectionButton").onClick.Invoke();
            yield return WaitForScene(StarterPath);

            Assert.That(OnlyPersistentAppRoot(), Is.SameAs(original));
            Assert.That(CurrentChoiceScreen().SelectedId, Is.EqualTo("aquafin"));
            Assert.That(AppRoot.Instance.Profile.CharacterId, Is.EqualTo("wayfarer"));
            Assert.That(AppRoot.Instance.Profile.HasCharacterDetails, Is.True);
            Assert.That(File.Exists(ProfilePath), Is.True,
                "Returning through character selection must keep the saved character details.");
        }

        [UnityTest]
        public IEnumerator ContinueOpensCharacterSelectionForSavedProfile()
        {
            new JourneyProfileStore(ProfilePath).Save(new JourneyProfile("wanderer", "flampio", "Aelia", 21));
            yield return OpenBootstrap();

            FindButton("BeginJourneyButton").onClick.Invoke();
            yield return WaitForScene(CharacterPath);
            AssertCharacterInputs("Aelia", "21");
            Assert.That(CurrentChoiceScreen().SelectedId, Is.EqualTo("wanderer"));
            Assert.That(AppRoot.Instance.Profile.StarterId, Is.EqualTo("flampio"));
        }

        [UnityTest]
        public IEnumerator SavedCharacterResumesAtCharacterSelection()
        {
            new JourneyProfileStore(ProfilePath).Save(new JourneyProfile("wanderer"));
            yield return OpenBootstrap();
            var original = OnlyPersistentAppRoot();

            FindButton("BeginJourneyButton").onClick.Invoke();
            yield return WaitForScene(CharacterPath);

            Assert.That(AppRoot.Instance.Profile.CharacterId, Is.EqualTo("wanderer"));
            Assert.That(AppRoot.Instance.Profile.StarterId, Is.Empty);
            Assert.That(AppRoot.Instance.HasCompleteProfile, Is.False);
            Assert.That(OnlyPersistentAppRoot(), Is.SameAs(original));
        }

        [UnityTest]
        public IEnumerator SavedContinueAndEditPartyUsePointerAndDisplaySavedChoices()
        {
            new JourneyProfileStore(ProfilePath).Save(new JourneyProfile("wayfarer", "aquafin", "Aelia", 21));
            using var inputScope = CreateInputScope();
            var mouse = TrackDevice(InputSystem.AddDevice<Mouse>());
            var ignoreHostState = IgnoreOtherDeviceState(mouse);
            InputSystem.onEvent += ignoreHostState;
            try
            {
                yield return OpenBootstrap();
                var original = OnlyPersistentAppRoot();
                var begin = FindButton("BeginJourneyButton");
                Assert.That(begin.GetComponentInChildren<Text>().text, Is.EqualTo("Continue"));
                yield return ClickButton(mouse, begin);
                yield return WaitForScene(CharacterPath);
                AssertCharacterInputs("Aelia", "21");
                yield return ClickButton(mouse, FindButton("ConfirmSelectionButton"));
                yield return WaitForScene(StarterPath);
                yield return ClickButton(mouse, FindButton("ConfirmSelectionButton"));
                yield return WaitForHomeViaMap();
                AssertHomeDestination("Aelia", "Aquafin");

                yield return ClickButton(mouse, FindButton("EditPartyButton"));
                yield return WaitForScene(CharacterPath);
                Assert.That(CurrentChoiceScreen().SelectedId, Is.EqualTo("wayfarer"));
                yield return ClickButton(mouse, FindButton("CharacterChoice_wanderer"));
                yield return ClickButton(mouse, FindButton("ConfirmSelectionButton"));
                yield return WaitForScene(StarterPath);
                yield return ScrollToLastStarter(mouse);
                yield return ClickButton(mouse, FindButton("StarterChoice_flampio"));
                yield return ClickButton(mouse, FindButton("ConfirmSelectionButton"));
                yield return WaitForHomeViaMap();

                AssertHomeDestination("Aelia", "Flampio");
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
            new JourneyProfileStore(ProfilePath).Save(new JourneyProfile("wanderer", "flampio", "Aelia", 21));
            using var inputScope = CreateInputScope();
            var mouse = TrackDevice(InputSystem.AddDevice<Mouse>());
            var ignoreHostState = IgnoreOtherDeviceState(mouse);
            InputSystem.onEvent += ignoreHostState;
            try
            {
                yield return OpenBootstrap();
                var original = OnlyPersistentAppRoot();
                yield return ClickButton(mouse, FindButton("BeginJourneyButton"));
                yield return WaitForScene(CharacterPath);
                yield return ClickButton(mouse, FindButton("ConfirmSelectionButton"));
                yield return WaitForScene(StarterPath);
                yield return ClickButton(mouse, FindButton("ConfirmSelectionButton"));
                yield return WaitForHomeViaMap();
                AssertHomeDestination("Aelia", "Flampio");

                yield return ClickButton(mouse, FindButton("ReturnToTitleButton"));
                yield return WaitForScene(OnboardingPath);
                var begin = FindButton("BeginJourneyButton");
                Assert.That(begin.GetComponentInChildren<Text>().text, Is.EqualTo("Continue"));
                yield return ClickButton(mouse, begin);
                yield return WaitForScene(CharacterPath);
                AssertCharacterInputs("Aelia", "21");
                yield return ClickButton(mouse, FindButton("ConfirmSelectionButton"));
                yield return WaitForScene(StarterPath);
                yield return ClickButton(mouse, FindButton("ConfirmSelectionButton"));
                yield return WaitForHomeViaMap();

                AssertHomeDestination("Aelia", "Flampio");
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

        [UnityTest]
        public IEnumerator InvalidCharacterDetailsBlockNavigationAndDoNotCreateASave()
        {
            yield return OpenBootstrap();
            FindButton("BeginJourneyButton").onClick.Invoke();
            yield return WaitForScene(CharacterPath);

            var invalidDetails = new[]
            {
                new[] { "", "" },
                new[] { "   ", "21" },
                new[] { "Aelia", "" },
                new[] { "Aelia", "0" },
                new[] { "Aelia", "121" }
            };
            foreach (var details in invalidDetails)
            {
                SetCharacterInputs(details[0], details[1]);
                FindButton("ConfirmSelectionButton", false).onClick.Invoke();
                yield return null;

                Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(CharacterPath),
                    "Missing or invalid character details must keep the form open.");
                Assert.That(CurrentChoiceScreen().IsLoading, Is.False);
                Assert.That(File.Exists(ProfilePath), Is.False,
                    "An invalid character form must not create a journey save.");
            }
        }

        [UnityTest]
        public IEnumerator TypedCharacterDetailsSaveBeforeCompanionAndRestoreOnBack()
        {
            using var inputScope = CreateInputScope();
            var mouse = TrackDevice(InputSystem.AddDevice<Mouse>());
            var ignoreHostState = IgnoreOtherDeviceState(mouse);
            InputSystem.onEvent += ignoreHostState;
            try
            {
                yield return OpenBootstrap();
                yield return ClickButton(mouse, FindButton("BeginJourneyButton"));
                yield return WaitForScene(CharacterPath);
                yield return TypeIntoInput(mouse, FindCharacterInput("CharacterNameInput"), "Aelia");
                yield return TypeIntoInput(mouse, FindCharacterInput("CharacterAgeInput"), "21");
                yield return ClickButton(mouse, FindButton("CharacterChoice_wayfarer"));
                yield return ClickButton(mouse, FindButton("ConfirmSelectionButton"));
                yield return WaitForScene(StarterPath);

                var saved = new JourneyProfileStore(ProfilePath).Load();
                Assert.That(saved.CharacterId, Is.EqualTo("wayfarer"));
                Assert.That(saved.CharacterName, Is.EqualTo("Aelia"));
                Assert.That(saved.CharacterAge, Is.EqualTo(21));
                Assert.That(saved.StarterId, Is.Empty);
                Assert.That(saved.HasCharacterDetails, Is.True);
                Assert.That(saved.IsComplete, Is.False,
                    "Save & Continue must persist the character before choosing a companion.");

                yield return ClickButton(mouse, FindButton("BackButton"));
                yield return WaitForScene(CharacterPath);
                AssertCharacterInputs("Aelia", "21");
                Assert.That(CurrentChoiceScreen().SelectedId, Is.EqualTo("wayfarer"));
            }
            finally
            {
                InputSystem.onEvent -= ignoreHostState;
                if (mouse.added) InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator LegacyContinueRepairsDetailsWithoutLosingSavedChoices()
        {
            const string legacy = "{\"version\":1,\"characterId\":\"wanderer\",\"starterId\":\"aquafin\"}";
            File.WriteAllText(ProfilePath, legacy);
            yield return OpenBootstrap();
            FindButton("BeginJourneyButton").onClick.Invoke();
            yield return WaitForScene(CharacterPath);

            Assert.That(CurrentChoiceScreen().SelectedId, Is.EqualTo("wanderer"));
            Assert.That(AppRoot.Instance.Profile.StarterId, Is.EqualTo("aquafin"));
            AssertCharacterInputs("", "");
            Assert.That(File.ReadAllText(ProfilePath), Is.EqualTo(legacy),
                "Opening an old journey must preserve its original save until details are confirmed.");

            SetCharacterInputs("Aelia", "21");
            FindButton("ConfirmSelectionButton").onClick.Invoke();
            yield return WaitForScene(StarterPath);

            Assert.That(CurrentChoiceScreen().SelectedId, Is.EqualTo("aquafin"));
            var saved = new JourneyProfileStore(ProfilePath).Load();
            Assert.That(saved.CharacterId, Is.EqualTo("wanderer"));
            Assert.That(saved.StarterId, Is.EqualTo("aquafin"));
            Assert.That(saved.CharacterName, Is.EqualTo("Aelia"));
            Assert.That(saved.CharacterAge, Is.EqualTo(21));
        }

        [UnityTest]
        public IEnumerator CompanionDragAndWheelSnapSelectAndRestoreTheSavedCompanion()
        {
            new JourneyProfileStore(ProfilePath).Save(
                new JourneyProfile("wanderer", characterName: "Aelia", characterAge: 21));
            using var inputScope = CreateInputScope();
            var mouse = TrackDevice(InputSystem.AddDevice<Mouse>());
            var ignoreHostState = IgnoreOtherDeviceState(mouse);
            InputSystem.onEvent += ignoreHostState;
            try
            {
                yield return OpenBootstrap();
                yield return ClickButton(mouse, FindButton("BeginJourneyButton"));
                yield return WaitForScene(CharacterPath);
                yield return ClickButton(mouse, FindButton("ConfirmSelectionButton"));
                yield return WaitForScene(StarterPath);
                yield return DragCompanionsToMiddle(mouse);
                yield return WaitFor(() => CurrentChoiceScreen().SelectedId == "aquafin" &&
                    Mathf.Abs(FindCarousel().horizontalNormalizedPosition - 0.5f) < 0.015f,
                    "Dragging halfway must select and snap to the nearest companion.");
                Assert.That(AppRoot.Instance.Profile.StarterId, Is.EqualTo("aquafin"));
                Assert.That(new JourneyProfileStore(ProfilePath).Load().StarterId, Is.Empty,
                    "Carousel movement is a draft until the companion is confirmed.");

                yield return ScrollToLastStarter(mouse);
                yield return ClickButton(mouse, FindButton("ConfirmSelectionButton"));
                yield return WaitForHomeViaMap();
                AssertHomeDestination("Aelia", "Flampio");
                Assert.That(new JourneyProfileStore(ProfilePath).Load().StarterId, Is.EqualTo("flampio"));

                yield return ClickButton(mouse, FindButton("EditPartyButton"));
                yield return WaitForScene(CharacterPath);
                yield return ClickButton(mouse, FindButton("ConfirmSelectionButton"));
                yield return WaitForScene(StarterPath);
                yield return WaitFor(() => CurrentChoiceScreen().SelectedId == "flampio" &&
                    Mathf.Abs(FindCarousel().horizontalNormalizedPosition - 1f) < 0.015f,
                    "Returning to the companion screen must center the saved companion.");
            }
            finally
            {
                InputSystem.onEvent -= ignoreHostState;
                if (mouse.added) InputSystem.RemoveDevice(mouse);
            }
        }

        private static string ProfilePath =>
            Path.Combine(Application.persistentDataPath, "journey-profile.json");

        private static InputField FindCharacterInput(string name)
        {
            var input = Resources.FindObjectsOfTypeAll<InputField>().SingleOrDefault(candidate =>
                candidate.gameObject.scene == SceneManager.GetActiveScene() && candidate.name == name);
            Assert.That(input, Is.Not.Null, $"Character selection should expose {name}.");
            Assert.That(input.isActiveAndEnabled && input.interactable, Is.True);
            return input;
        }

        private static void SetCharacterInputs(string characterName, string characterAge)
        {
            FindCharacterInput("CharacterNameInput").text = characterName;
            FindCharacterInput("CharacterAgeInput").text = characterAge;
        }

        private static void AssertCharacterInputs(string characterName, string characterAge)
        {
            Assert.That(FindCharacterInput("CharacterNameInput").text, Is.EqualTo(characterName));
            Assert.That(FindCharacterInput("CharacterAgeInput").text, Is.EqualTo(characterAge));
        }

        private static ScrollRect FindCarousel()
        {
            var scroll = Resources.FindObjectsOfTypeAll<ScrollRect>().SingleOrDefault(candidate =>
                candidate.gameObject.scene == SceneManager.GetActiveScene() &&
                candidate.name == "Companion Carousel Viewport");
            Assert.That(scroll, Is.Not.Null, "Companion selection should expose its scrollable gallery.");
            Assert.That(scroll.content, Is.Not.Null);
            Assert.That(scroll.viewport, Is.Not.Null);
            Assert.That(scroll.content.rect.width, Is.GreaterThan(scroll.viewport.rect.width));
            return scroll;
        }

        private static IEnumerator TypeIntoInput(Mouse mouse, InputField input, string text)
        {
            yield return ClickRect(mouse, (RectTransform)input.transform);
            yield return WaitFor(() => input.isFocused, "A pointer click should focus the character input.");
            foreach (char character in text)
            {
                // Legacy uGUI consumes GUI key events; QueueTextEvent only invokes Keyboard.onTextInput.
                // Exercise InputField's key processing after focusing through the actual UI raycaster.
                input.ProcessEvent(new Event { type = EventType.KeyDown, character = character });
                yield return null;
            }
            Assert.That(input.text, Is.EqualTo(text), "GUI text events must reach the focused input field.");
        }

        private static IEnumerator DragCompanionsToMiddle(Mouse mouse)
        {
            Canvas.ForceUpdateCanvases();
            var scroll = FindCarousel();
            var canvas = scroll.GetComponentInParent<Canvas>();
            var start = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,
                scroll.viewport.TransformPoint(scroll.viewport.rect.center));
            float distance = (scroll.content.rect.width - scroll.viewport.rect.width) * 0.5f;
            var end = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,
                scroll.viewport.TransformPoint(scroll.viewport.rect.center + Vector2.left * distance));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = start });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = start }.WithButton(MouseButton.Left));
            yield return null;
            for (int step = 1; step <= 8; step++)
            {
                InputSystem.QueueStateEvent(mouse,
                    new MouseState { position = Vector2.Lerp(start, end, step / 8f) }.WithButton(MouseButton.Left));
                yield return null;
            }
            InputSystem.QueueStateEvent(mouse, new MouseState { position = end });
            yield return null;
        }

        private static IEnumerator ScrollToLastStarter(Mouse mouse)
        {
            Canvas.ForceUpdateCanvases();
            var scroll = FindCarousel();
            var canvas = scroll.GetComponentInParent<Canvas>();
            var position = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,
                scroll.viewport.TransformPoint(scroll.viewport.rect.center));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position, scroll = new Vector2(0f, 12000f) });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return WaitFor(() => CurrentChoiceScreen().SelectedId == "flampio" &&
                Mathf.Abs(FindCarousel().horizontalNormalizedPosition - 1f) < 0.015f,
                "A mouse wheel gesture must select and center the last companion.");
        }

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

        private static Button FindButton(string name, bool requireInteractable = true)
        {
            var button = Resources.FindObjectsOfTypeAll<Button>().SingleOrDefault(candidate =>
                candidate.gameObject.scene == SceneManager.GetActiveScene() && candidate.name == name);
            Assert.That(button, Is.Not.Null, $"The active scene should expose {name}.");
            if (requireInteractable)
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

        // Setup now lands on the world map; these existing Home checks follow its party link.
        private static IEnumerator WaitForHomeViaMap()
        {
            yield return WaitForScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity");
            Assert.That(Object.FindFirstObjectByType<WorldMapScreen>(), Is.Not.Null);
            FindButton("MapHomeButton").onClick.Invoke();
            yield return WaitForScene(HomePath);
        }

        private static IEnumerator WaitForScene(string path)
        {
            yield return WaitFor(() => SceneManager.GetActiveScene().path == path,
                $"The requested scene should become active: {path}", SceneLoadTimeoutSeconds);
            yield return null;
            yield return WaitFor(() => Resources.FindObjectsOfTypeAll<CanvasGroup>()
                    .Where(group => group.gameObject.scene == SceneManager.GetActiveScene() && group.isActiveAndEnabled)
                    .All(group => group.alpha >= 0.99f),
                "The scene entrance should finish before a user can interact with its visible controls.");
            yield return null;
        }

        private static IEnumerator ClickButton(Mouse mouse, Button button)
        {
            yield return ClickRect(mouse, (RectTransform)button.transform);
        }

        private static IEnumerator ClickRect(Mouse mouse, RectTransform rect)
        {
            Canvas.ForceUpdateCanvases();
            var canvas = rect.GetComponentInParent<Canvas>();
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

        private T TrackDevice<T>(T device) where T : InputDevice { _devices.Add(device); return device; }
        private BackgroundInputScope CreateInputScope()
        {
            var scope = new BackgroundInputScope(); _inputScopes.Add(scope); return scope;
        }

        private sealed class BackgroundInputScope : IDisposable
        {
            private bool _disposed;
            private readonly InputSettings _settings;
            private readonly InputSettings.BackgroundBehavior _originalBackgroundBehavior;
            private readonly InputSettings.EditorInputBehaviorInPlayMode _originalEditorInputBehavior;

            public BackgroundInputScope()
            {
                _settings = InputSystem.settings;
                _originalBackgroundBehavior = _settings.backgroundBehavior;
                _originalEditorInputBehavior = _settings.editorInputBehaviorInPlayMode;
                // Retain the settings object's lifetime and restore only the two temporary preferences.
                _settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                _settings.editorInputBehaviorInPlayMode =
                    InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            }

            public void Dispose()
            {
                if(_disposed) return;
                _disposed=true;
                _settings.backgroundBehavior = _originalBackgroundBehavior;
                _settings.editorInputBehaviorInPlayMode = _originalEditorInputBehavior;
            }
        }

        private Action<InputEventPtr, InputDevice> IgnoreOtherDeviceState(params InputDevice[] testDevices)
        {
            Action<InputEventPtr,InputDevice> filter = (eventPtr, device) =>
            {
                if (!testDevices.Contains(device) &&
                    (eventPtr.IsA<StateEvent>() || eventPtr.IsA<DeltaStateEvent>()))
                    eventPtr.handled = true;
            };
            _filters.Add(filter);
            return filter;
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

        private static IEnumerator WaitFor(Func<bool> condition, string failureMessage, float timeout = TimeoutSeconds)
        {
            var deadline = Time.realtimeSinceStartup + timeout;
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
