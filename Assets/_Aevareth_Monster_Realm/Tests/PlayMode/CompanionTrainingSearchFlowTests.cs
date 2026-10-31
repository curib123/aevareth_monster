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
    public sealed class CompanionTrainingSearchFlowTests
    {
        private JourneyProfileFileScope _profileFiles, _worldFiles;
        private Mouse _mouse;
        private Keyboard _keyboard;
        private Action<InputEventPtr, InputDevice> _ignoreHostState;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;
        private bool _ownsFixture;
        private static string ProfilePath => JourneySavePaths.ProfilePath;
        private static string WorldPath => JourneySavePaths.WorldPath;

        [UnitySetUp] public IEnumerator SetUp()
        {
            ValidationSession.RequireSafeStorage();
            foreach (AppRoot root in Resources.FindObjectsOfTypeAll<AppRoot>().Where(root => root.gameObject.scene.IsValid())) Object.Destroy(root.gameObject);
            yield return null;
            _background = InputSystem.settings.backgroundBehavior; _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            _ownsFixture = true;
            try
            {
                _profileFiles = new JourneyProfileFileScope(ProfilePath); _worldFiles = new JourneyProfileFileScope(WorldPath);
                new JourneyProfileStore(ProfilePath).Save(new JourneyProfile("wanderer", "leafkit", "Search Aelia", 21, JourneyOnboardingStage.Complete));
                File.WriteAllText(WorldPath, "{\"version\":8}");
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                _mouse = InputSystem.AddDevice<Mouse>(); _keyboard = InputSystem.AddDevice<Keyboard>();
                _ignoreHostState = (eventPtr, device) =>
                {
                    if (device != _mouse && device != _keyboard && (eventPtr.IsA<StateEvent>() || eventPtr.IsA<DeltaStateEvent>())) eventPtr.handled = true;
                };
                InputSystem.onEvent += _ignoreHostState;
            }
            catch { DisposeFixture(); throw; }
        }
        [UnityTearDown] public IEnumerator TearDown()
        {
            if (!_ownsFixture) yield break;
            try
            {
                Scene previous = SceneManager.GetActiveScene();
                Scene cleanup = SceneManager.CreateScene("TrainingSearchCleanup-" + Guid.NewGuid().ToString("N")); SceneManager.SetActiveScene(cleanup);
                if (previous.IsValid() && previous.isLoaded) yield return SceneManager.UnloadSceneAsync(previous);
                foreach (AppRoot root in Resources.FindObjectsOfTypeAll<AppRoot>().Where(root => root.gameObject.scene.IsValid())) Object.Destroy(root.gameObject);
                yield return null;
            }
            finally { DisposeFixture(); }
        }

        [UnityTest]
        public IEnumerator NativeSearchClearAndFocusedEscapeStayReadOnlyWithinSharedMonsterView()
        {
            const string homePath = "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity";
            Assert.That(Application.CanStreamedLevelBeLoaded(homePath), Is.True);
            yield return SceneManager.LoadSceneAsync(homePath, LoadSceneMode.Single);
            yield return WaitFor(() => EventSystem.current != null && EventSystem.current.currentInputModule != null &&
                Resources.FindObjectsOfTypeAll<CanvasGroup>().Where(group => group.gameObject.scene == SceneManager.GetActiveScene() &&
                    group.isActiveAndEnabled && group.GetComponent<Canvas>() != null).All(group => group.alpha >= .99f));
            var card=Object.FindObjectsByType<MonsterRestCard>().Single(c=>c.Monster.Id=="leafkit");
            yield return Click(card.DetailsButton);
            var home=Object.FindAnyObjectByType<HomeScreen>();var view=Object.FindAnyObjectByType<MonsterCodexView>();
            Assert.That(view.IsDetailOpen,Is.True);Assert.That(home.CollectionView.IsOpen,Is.False);
            yield return Click(Find<Button>("Monster Skills Tab"));
            InputField search=Find<InputField>("Monster Skill Search");var scroll=Find<ScrollRect>("Codex Skill Library");
            CommerceUi.Reveal(scroll,search.gameObject);yield return null;
            string profile = File.ReadAllText(ProfilePath), world = File.ReadAllText(WorldPath);
            yield return Click(search);
            Assert.That(search.isFocused, Is.True);
            yield return Type(search, "bubble");
            Assert.That(view.GetComponentsInChildren<SkillCardPanel>().Count(panel=>panel.name.StartsWith("CodexSkill_")),Is.EqualTo(1));
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(search.gameObject));
            yield return Click(Find<Button>("Monster Skill Clear"));
            Assert.That(search.text, Is.Empty);
            Assert.That(search.isFocused, Is.True, "Clear must return to the stable search field without rebuilding it.");
            Assert.That(view.GetComponentsInChildren<SkillCardPanel>().Count(panel=>panel.name.StartsWith("CodexSkill_")),Is.EqualTo(120));
            yield return Type(search, "nothing matches this name");
            Assert.That(Find<Text>("Monster Skill Filter Empty").gameObject.activeInHierarchy, Is.True);
            yield return Click(Find<Button>("Monster Skill Reset"));
            Assert.That(search.text, Is.Empty);
            Assert.That(search.isFocused, Is.True);
            Assert.That(Find<Text>("Monster Skill Filter Empty").gameObject.activeInHierarchy, Is.False);
            yield return Type(search, "bubble");
            yield return PressEscape();
            Assert.That(search.isFocused,Is.False);
            Assert.That(view.IsDetailOpen,Is.True,"The first Escape leaves the search without dismissing the detail.");
            string unfocusedText=search.text;
            InputSystem.QueueTextEvent(_keyboard,'x');yield return null;
            Assert.That(search.text,Is.EqualTo(unfocusedText),"Text sent after leaving the search must not change the filter.");
            yield return PressEscape();
            Assert.That(view.IsOpen,Is.False);
            Assert.That(home.IsCollectionOpen,Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(card.DetailsButton.gameObject));
            Assert.That(File.ReadAllText(ProfilePath), Is.EqualTo(profile));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(world));
            Assert.That(home.CollectionView.IsOpen, Is.False);
            Assert.That(Find<Button>("ExploreButton").interactable, Is.True);
        }
        private static IEnumerator Type(InputField field, string value)
        {
            foreach (char character in value)
            {
                // Match the production uGUI platform-text path used by the character-name flow.
                field.ProcessEvent(new Event { type = EventType.KeyDown, character = character }); yield return null;
            }
        }
        private IEnumerator Click(Selectable selectable)
        {
            Assert.That(selectable.isActiveAndEnabled && selectable.IsInteractable(), Is.True);
            Canvas.ForceUpdateCanvases(); var rect = (RectTransform)selectable.transform;
            Vector2 point = RectTransformUtility.WorldToScreenPoint(selectable.GetComponentInParent<Canvas>().worldCamera, rect.TransformPoint(rect.rect.center));
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = point }); yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = point }.WithButton(MouseButton.Left)); yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = point }); yield return null;
            yield return null;
        }
        private IEnumerator PressEscape()
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState()); yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Escape)); yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState()); yield return null;
            yield return null;
        }
        private static T Find<T>(string name) where T : Component => Resources.FindObjectsOfTypeAll<T>()
            .Single(component => component.gameObject.scene == SceneManager.GetActiveScene() && component.name == name);
        private static IEnumerator WaitFor(Func<bool> condition)
        {
            float deadline = Time.realtimeSinceStartup + 12f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True);
        }
        private void DisposeFixture()
        {
            if (_ignoreHostState != null) InputSystem.onEvent -= _ignoreHostState; _ignoreHostState = null;
            if (_mouse != null && _mouse.added) InputSystem.RemoveDevice(_mouse); _mouse = null;
            if (_keyboard != null && _keyboard.added) InputSystem.RemoveDevice(_keyboard); _keyboard = null;
            InputSystem.settings.backgroundBehavior = _background; InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
            try { _worldFiles?.Dispose(); }
            finally { _worldFiles = null; _profileFiles?.Dispose(); _profileFiles = null; _ownsFixture = false; }
        }
    }
}
