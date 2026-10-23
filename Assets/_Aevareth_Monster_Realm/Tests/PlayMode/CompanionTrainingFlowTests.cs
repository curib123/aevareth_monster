using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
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
    /// <summary>Authored-scene training flows; only the isolated validation identity may run these fixtures.</summary>
    public sealed class CompanionTrainingFlowTests
    {
        private const string HomePath = "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity";
        private const string MapPath = "Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity";
        private const string StarterId = "flampio", TraineeId = "aquafin";
        private const float TimeoutSeconds = 12f;
        private JourneyProfileFileScope _profileFiles, _worldFiles;
        private BackgroundInputScope _backgroundInput;
        private Mouse _mouse;
        private Keyboard _keyboard;
        private Gamepad _gamepad;
        private Action<InputEventPtr, InputDevice> _ignoreHostState;
        private bool _ownsFixture;
        private static string ProfilePath => Path.Combine(Application.persistentDataPath, "journey-profile.json");
        private static string WorldPath => Path.Combine(Application.persistentDataPath, "world-progress.json");

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Assert.That(Application.companyName, Is.EqualTo("CodexValidation"), "Run only in the isolated validation project.");
            Assert.That(Application.productName, Is.EqualTo("AevarethExplorationValidated"), "Do not use the player's save identity.");
            _ownsFixture = true;
            yield return DestroyAppRoots();
            try
            {
                _profileFiles = new JourneyProfileFileScope(ProfilePath);
                _worldFiles = new JourneyProfileFileScope(WorldPath);
                new JourneyProfileStore(ProfilePath).Save(new JourneyProfile("wanderer", StarterId, "Train Aelia", 21));
                File.WriteAllText(WorldPath, "{\"version\":8,\"activeMonsterId\":\"" + StarterId + "\"," +
                    "\"capturedMonsterIds\":[\"" + TraineeId + "\"],\"monsterExperience\":[{\"monsterId\":\"" + TraineeId +
                    "\",\"experience\":" + MonsterGrowth.ExperienceForLevel(10) + "}]," +
                    "\"monsterHealth\":[{\"monsterId\":\"" + TraineeId + "\",\"hp\":7}]}" );
                _backgroundInput = new BackgroundInputScope();
                _mouse = InputSystem.AddDevice<Mouse>();
                _keyboard = InputSystem.AddDevice<Keyboard>();
                _gamepad = InputSystem.AddDevice<Gamepad>();
                _ignoreHostState = (eventPtr, device) =>
                {
                    if (device != _mouse && device != _keyboard && device != _gamepad &&
                        (eventPtr.IsA<StateEvent>() || eventPtr.IsA<DeltaStateEvent>())) eventPtr.handled = true;
                };
                InputSystem.onEvent += _ignoreHostState;
            }
            catch { DisposeFixture(); throw; }
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (!_ownsFixture) yield break;
            try
            {
                Scene previous = SceneManager.GetActiveScene();
                Scene cleanup = SceneManager.CreateScene("CompanionTrainingCleanup-" + Guid.NewGuid().ToString("N"));
                SceneManager.SetActiveScene(cleanup);
                if (previous.IsValid() && previous.isLoaded)
                {
                    AsyncOperation unloading = SceneManager.UnloadSceneAsync(previous);
                    if (unloading != null) yield return unloading;
                }
                yield return DestroyAppRoots();
            }
            finally { DisposeFixture(); _ownsFixture = false; }
        }

        [UnityTest]
        public IEnumerator HomeTrainsANonActiveCompanionAndReopeningSavesEachPointOnlyOnce()
        {
            yield return LoadScene(HomePath);
            HomeScreen home = SceneComponent<HomeScreen>();
            SanctuaryScreen farm = SceneComponent<SanctuaryScreen>();
            CompanionCollectionView collection = home.CollectionView;
            MonsterDefinition trainee = Definition(TraineeId);
            WorldSession session = AppRoot.Instance.World;
            int originalPoints = session.Progress.GetFreeStatPoints(trainee);
            int originalMaximum = session.Progress.GetMonsterStats(trainee).MaxHp;
            string profile = File.ReadAllText(ProfilePath);
            float timeScale = Time.timeScale;
            yield return Click(Find<Button>("CompanionsButton"));
            Assert.That(home.IsCollectionOpen && collection.IsOpen, Is.True);
            // Native mouse-up opens the collection during Update; the farm applies its pause in LateUpdate.
            yield return WaitFor(() => !farm.Scroll.enabled, "The farm must suspend browsing after the collection opens.");
            Assert.That(farm.Scroll.enabled, Is.False);
            yield return OpenTrainingWithPointer(collection);
            Assert.That(collection.TrainingView.IsOpen, Is.True);
            Assert.That(session.Progress.ActiveMonsterId, Is.EqualTo(StarterId), "Train must not also select the companion row.");

            yield return FocusAndClick(Find<Button>("TrainingStatAdd2"));
            Assert.That(session.Progress.GetMonsterHp(trainee), Is.EqualTo(12));
            Assert.That(session.Progress.GetMonsterStats(trainee).MaxHp, Is.EqualTo(originalMaximum + 5));
            Assert.That(session.Progress.GetFreeStatPoints(trainee), Is.EqualTo(originalPoints - 1));
            BattleSkill cross = BattleSkills.ForElement(MapElement.Grass)[0];
            yield return LearnAndEquip(cross, 2);
            var loaded = new WorldSession(WorldPath);
            Assert.That(loaded.Progress.GetAllocation(TraineeId).Hp, Is.EqualTo(1));
            Assert.That(loaded.Progress.GetKnownSkillIds(trainee), Does.Contain(cross.Id));
            Assert.That(loaded.Progress.GetEquippedSkills(trainee)[2].Id, Is.EqualTo(cross.Id));
            Assert.That(loaded.Progress.GetEquippedSkills(trainee).Select(skill => skill.Id).Distinct().Count(), Is.EqualTo(4));
            Assert.That(loaded.Progress.ActiveMonsterId, Is.EqualTo(StarterId));
            Assert.That(File.ReadAllText(ProfilePath), Is.EqualTo(profile));

            yield return Press(Key.Escape);
            Assert.That(collection.TrainingView.IsOpen, Is.False);
            Assert.That(collection.IsOpen && home.IsCollectionOpen, Is.True);
            Assert.That(farm.Scroll.enabled, Is.False, "Closing training must leave the collection's farm pause intact.");
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(TrainingButton(collection).gameObject));
            yield return Press(Key.Escape);
            Assert.That(collection.IsOpen || home.IsCollectionOpen, Is.False);
            yield return WaitFor(() => farm.Scroll.enabled, "The farm must resume browsing after the collection closes.");
            Assert.That(farm.Scroll.enabled, Is.True);
            Assert.That(Find<Button>("ExploreButton").interactable, Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(Find<Button>("CompanionsButton").gameObject));

            yield return Click(Find<Button>("CompanionsButton"));
            yield return OpenTrainingWithPointer(collection);
            yield return FocusAndClick(Find<Button>("TrainingStatAdd0"));
            loaded = new WorldSession(WorldPath);
            Assert.That(loaded.Progress.GetAllocation(TraineeId).Offence, Is.EqualTo(1), "Reopening must bind only one point-spend listener.");
            Assert.That(loaded.Progress.GetAllocation(TraineeId).Total, Is.EqualTo(2));
            Assert.That(loaded.Progress.GetFreeStatPoints(trainee), Is.EqualTo(originalPoints - 2));
            Assert.That(loaded.Progress.GetMonsterHp(trainee), Is.EqualTo(12));
            string beforeDisable = File.ReadAllText(WorldPath);
            collection.TrainingView.gameObject.SetActive(false);
            yield return null;
            Assert.That(collection.TrainingView.IsOpen, Is.False, "Real PlayMode disable dispatch must release the training overlay.");
            Assert.That(collection.IsOpen && home.IsCollectionOpen, Is.True);
            Assert.That(farm.Scroll.enabled, Is.False);
            Assert.That(Find<ScrollRect>("CompanionCollectionScroll").enabled, Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(TrainingButton(collection).gameObject));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(beforeDisable));
            yield return Press(Key.Escape);
            yield return WaitFor(() => farm.Scroll.enabled, "The farm must resume after externally disabled training and collection closure.");
            Assert.That(farm.Scroll.enabled, Is.True);

            int trainedMaximum = session.Progress.GetMonsterStats(trainee).MaxHp;
            int coinsBeforeCare = session.Progress.Coins;
            yield return FocusAndClick(Find<Button>("SanctuaryButton"));
            Button paddock = Find<Button>("FarmPaddock_0");
            yield return FocusAndClick(paddock);
            Assert.That(farm.IsAssignmentOpen, Is.True);
            Button assignment = Find<Button>("FarmAssign_" + TraineeId);
            Assert.That(assignment.GetComponentInChildren<Text>(true).text, Does.Contain("HP 12/" + trainedMaximum),
                "The farm choice must show the trained maximum while preserving the existing injury.");
            yield return FocusAndClick(assignment);
            Assert.That(farm.IsAssignmentOpen, Is.False);
            Assert.That(session.Progress.GetFarmMonster(0), Is.EqualTo(TraineeId));
            Assert.That(session.Progress.GetMonsterHp(trainee), Is.EqualTo(12), "Assignment itself cannot heal an injury.");
            Assert.That(paddock.GetComponentsInChildren<Text>().Single(text => text.name == "Paddock Name").text,
                Does.Contain("12/" + trainedMaximum + " HP"));
            yield return WaitFor(() => farm.Scroll.enabled, "The farm must resume after assigning its resident.");
            yield return FocusAndClick(paddock);
            Assert.That(farm.IsAssignmentOpen, Is.True);
            Assert.That(Find<Text>("Farm Resident Health").text, Does.Contain("HP 12/" + trainedMaximum),
                "The resident card must use the same trained maximum as the assignment row.");
            yield return Click(Find<Button>("FarmModalRestButton"));
            Assert.That(new WorldSession(WorldPath).Progress.GetMonsterHp(trainee), Is.EqualTo(trainedMaximum));
            Assert.That(Find<Text>("Farm Resident Health").text, Does.Contain("HP " + trainedMaximum + "/" + trainedMaximum));
            Assert.That(paddock.GetComponentsInChildren<Text>().Single(text => text.name == "Paddock Name").text,
                Does.Contain(trainedMaximum + "/" + trainedMaximum + " HP"));
            yield return Click(Find<Button>("FarmWithdrawButton"));
            Assert.That(farm.IsAssignmentOpen, Is.False);
            Assert.That(new WorldSession(WorldPath).Progress.GetFarmMonster(0), Is.Empty);
            yield return WaitFor(() => farm.Scroll.enabled, "Withdrawing the resident must restore farm browsing.");
            Assert.That(session.Progress.Coins, Is.EqualTo(coinsBeforeCare), "Resident recovery is free.");
            Assert.That(session.Progress.ActiveMonsterId, Is.EqualTo(StarterId));
            Assert.That(Time.timeScale, Is.EqualTo(timeScale));
            Assert.That(File.ReadAllText(ProfilePath), Is.EqualTo(profile));
        }

        [UnityTest]
        public IEnumerator MapTrainingRevealsTheLastLockedMoveAndNestedEscapeRestoresThePausedField()
        {
            yield return LoadScene(MapPath);
            WorldMapScreen screen = SceneComponent<WorldMapScreen>();
            Assert.That(screen.IsWorldSelectionOpen, Is.True);
            string worldId = screen.CurrentMap.Id;
            yield return Click(Find<Button>("WorldNode_" + worldId));
            yield return WaitFor(() => screen.IsFieldOpen && !screen.IsSelectingWorld, "The real world entrance must open exploration.");
            yield return null;
            AdventureFieldView field = SceneComponent<AdventureFieldView>();
            WorldSession session = AppRoot.Instance.World;
            MonsterDefinition trainee = Definition(TraineeId);
            string nodeId = session.Progress.GetCurrentNodeId(worldId);
            int coins = session.Progress.Coins;
            Vector2 hero = field.HeroMapPosition, camera = field.Scroll.content.anchoredPosition;
            string profile = File.ReadAllText(ProfilePath);
            yield return Click(Find<Button>("FieldCompanionsButton"));
            CompanionCollectionView collection = SceneComponent<CompanionCollectionView>();
            Assert.That(collection.IsOpen && screen.IsModalOpen && screen.IsFieldOpen, Is.True);
            Assert.That(field.Scroll.enabled, Is.False);
            yield return OpenTrainingWithPointer(collection);
            yield return FocusAndClick(Find<Button>("TrainingStatAdd1"));
            BattleSkill cross = BattleSkills.ForElement(MapElement.Grass)[0];
            yield return LearnAndEquip(cross, 0);
            Assert.That(new WorldSession(WorldPath).Progress.GetAllocation(TraineeId).Defence, Is.EqualTo(1));
            Assert.That(new WorldSession(WorldPath).Progress.GetEquippedSkills(trainee)[0].Id, Is.EqualTo(cross.Id));
            Assert.That(session.Progress.ActiveMonsterId, Is.EqualTo(StarterId));
            string afterTraining = File.ReadAllText(WorldPath);

            ScrollRect library = Find<ScrollRect>("CompanionTrainingScroll");
            Assert.That(library.content.rect.height, Is.GreaterThan(library.viewport.rect.height));
            Assert.That(BattleSkills.All.Count, Is.EqualTo(120));
            EventSystem.current.SetSelectedGameObject(Find<Button>("TrainSkill_" + BattleSkills.All[0].Id).gameObject);
            yield return null;
            yield return PressControllerDown();
            Assert.That(EventSystem.current.currentSelectedGameObject,
                Is.SameAs(Find<Button>("TrainSkill_" + BattleSkills.All[1].Id).gameObject));
            for (int i = 2; i < BattleSkills.All.Count; i++)
            {
                yield return Press(Key.DownArrow);
                Assert.That(EventSystem.current.currentSelectedGameObject,
                    Is.SameAs(Find<Button>("TrainSkill_" + BattleSkills.All[i].Id).gameObject), "Each move must remain reachable inside the modal.");
            }
            BattleSkill last = BattleSkills.All[BattleSkills.All.Count - 1];
            Button locked = Find<Button>("TrainSkill_" + last.Id);
            Assert.That(last.UnlockLevel, Is.GreaterThan(session.Progress.GetMonsterLevel(TraineeId)));
            Assert.That(locked.transform.Find("State").GetComponent<Text>().text, Does.Contain("LOCKED"));
            Bounds visible = RectTransformUtility.CalculateRelativeRectTransformBounds(library.viewport, (RectTransform)locked.transform);
            Assert.That(visible.min.y, Is.GreaterThanOrEqualTo(library.viewport.rect.yMin - 1f));
            Assert.That(visible.max.y, Is.LessThanOrEqualTo(library.viewport.rect.yMax + 1f));
            yield return Press(Key.Enter);
            Assert.That(Find<Text>("TrainingStatus").text, Does.Contain("level " + last.UnlockLevel));
            Assert.That(session.Progress.GetKnownSkillIds(trainee), Does.Not.Contain(last.Id));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(afterTraining));
            Assert.That(field.Scroll.enabled, Is.False);
            Assert.That(Vector2.Distance(field.HeroMapPosition, hero), Is.LessThan(.001f));
            Assert.That(Vector2.Distance(field.Scroll.content.anchoredPosition, camera), Is.LessThan(.01f));

            yield return Press(Key.Escape);
            Assert.That(collection.TrainingView.IsOpen, Is.False);
            Assert.That(collection.IsOpen && screen.IsModalOpen && screen.IsFieldOpen, Is.True);
            Assert.That(field.Scroll.enabled, Is.False);
            Assert.That(Find<Button>("FieldReturnToMapButton").interactable, Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(TrainingButton(collection).gameObject));
            yield return Press(Key.Escape);
            Assert.That(collection.IsOpen || screen.IsModalOpen, Is.False);
            Assert.That(screen.IsFieldOpen && field.Scroll.enabled, Is.True);
            Assert.That(Find<Button>("FieldReturnToMapButton").interactable, Is.True);
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            Assert.That(selected != null && selected.activeInHierarchy && selected.transform.IsChildOf(field.transform), Is.True);
            Assert.That(session.Progress.GetCurrentNodeId(worldId), Is.EqualTo(nodeId));
            Assert.That(session.Progress.Coins, Is.EqualTo(coins));
            Assert.That(session.Progress.ActiveMonsterId, Is.EqualTo(StarterId));
            Assert.That(Vector2.Distance(field.HeroMapPosition, hero), Is.LessThan(.001f));
            Assert.That(Vector2.Distance(field.Scroll.content.anchoredPosition, camera), Is.LessThan(.01f));
            Assert.That(File.ReadAllText(ProfilePath), Is.EqualTo(profile));
        }

        private IEnumerator OpenTrainingWithPointer(CompanionCollectionView collection)
        {
            Button row = collection.GetComponentsInChildren<Button>().Single(button => button.name == "Companion_" + TraineeId);
            EventSystem.current.SetSelectedGameObject(row.gameObject);
            yield return null;
            yield return null;
            yield return Click(TrainingButton(collection));
            Assert.That(collection.TrainingView != null && collection.TrainingView.IsOpen, Is.True);
        }
        private static Button TrainingButton(CompanionCollectionView collection) => collection.GetComponentsInChildren<Button>()
            .Single(button => button.name == "Companion_" + TraineeId).transform.Find("TrainButton").GetComponent<Button>();
        private IEnumerator LearnAndEquip(BattleSkill skill, int slot)
        {
            yield return Click(Find<Button>("CompanionTrainingSkillsTab"));
            yield return FocusAndClick(Find<Button>("TrainSkill_" + skill.Id));
            Assert.That(Find<Button>("TrainingSlot" + slot).interactable, Is.True, "Learning must request an explicit equipment slot.");
            yield return Click(Find<Button>("TrainingSlot" + slot));
        }
        private IEnumerator FocusAndClick(Button button)
        {
            EventSystem.current.SetSelectedGameObject(button.gameObject);
            yield return null;
            yield return null;
            yield return Click(button);
        }
        private IEnumerator Click(Button button)
        {
            Assert.That(button.isActiveAndEnabled && button.IsInteractable(), Is.True, button.name + " must be ready for native pointer input.");
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            Canvas canvas = button.GetComponentInParent<Canvas>();
            Vector2 point = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, rect.TransformPoint(rect.rect.center));
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = point }); yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = point }.WithButton(MouseButton.Left)); yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = point }); yield return null;
        }
        private IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState()); yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key)); yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState()); yield return null;
        }
        private IEnumerator PressControllerDown()
        {
            InputSystem.QueueStateEvent(_gamepad, new GamepadState()); yield return null;
            InputSystem.QueueStateEvent(_gamepad, new GamepadState().WithButton(GamepadButton.DpadDown)); yield return null;
            InputSystem.QueueStateEvent(_gamepad, new GamepadState()); yield return null;
        }
        private static MonsterDefinition Definition(string id) => Resources.FindObjectsOfTypeAll<MonsterDefinition>()
            .First(monster => monster.Id == id && monster.Front != null);
        private static T Find<T>(string name) where T : Component
        {
            T component = Resources.FindObjectsOfTypeAll<T>().SingleOrDefault(candidate =>
                candidate.gameObject.scene == SceneManager.GetActiveScene() && candidate.name == name);
            Assert.That(component, Is.Not.Null, "The authored scene must expose " + name + "."); return component;
        }
        private static T SceneComponent<T>() where T : Component
        {
            T component = Resources.FindObjectsOfTypeAll<T>().SingleOrDefault(candidate => candidate.gameObject.scene == SceneManager.GetActiveScene());
            Assert.That(component, Is.Not.Null, "The authored scene must own " + typeof(T).Name + "."); return component;
        }
        private static IEnumerator LoadScene(string path)
        {
            Assert.That(Application.CanStreamedLevelBeLoaded(path), Is.True);
            AsyncOperation loading = SceneManager.LoadSceneAsync(path, LoadSceneMode.Single);
            Assert.That(loading, Is.Not.Null); yield return loading;
            yield return WaitFor(() => SceneManager.GetActiveScene().path == path && EventSystem.current != null &&
                EventSystem.current.currentInputModule != null && EventSystem.current.currentInputModule.isActiveAndEnabled,
                "The scene and native input module must finish loading.");
            yield return WaitFor(() => Resources.FindObjectsOfTypeAll<CanvasGroup>().Where(group =>
                group.gameObject.scene == SceneManager.GetActiveScene() && group.isActiveAndEnabled && group.GetComponent<Canvas>() != null)
                .All(group => group.alpha >= .99f), "The authored scene entrance must finish before clicking.");
            yield return null;
        }
        private static IEnumerator WaitFor(Func<bool> condition, string message)
        {
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, message);
        }
        private static IEnumerator DestroyAppRoots()
        {
            foreach (AppRoot root in Resources.FindObjectsOfTypeAll<AppRoot>().Where(root => root.gameObject.scene.IsValid() && root.gameObject.scene.isLoaded))
                Object.Destroy(root.gameObject);
            yield return null;
        }
        private void DisposeFixture()
        {
            if (_ignoreHostState != null) InputSystem.onEvent -= _ignoreHostState;
            _ignoreHostState = null;
            if (_mouse != null && _mouse.added) InputSystem.RemoveDevice(_mouse); _mouse = null;
            if (_keyboard != null && _keyboard.added) InputSystem.RemoveDevice(_keyboard); _keyboard = null;
            if (_gamepad != null && _gamepad.added) InputSystem.RemoveDevice(_gamepad); _gamepad = null;
            _backgroundInput?.Dispose(); _backgroundInput = null;
            try { _worldFiles?.Dispose(); }
            finally { _worldFiles = null; _profileFiles?.Dispose(); _profileFiles = null; }
        }
        private sealed class BackgroundInputScope : IDisposable
        {
            private readonly InputSettings _settings = InputSystem.settings;
            private readonly InputSettings.BackgroundBehavior _background;
            private readonly InputSettings.EditorInputBehaviorInPlayMode _editorInput;
            public BackgroundInputScope()
            {
                _background = _settings.backgroundBehavior; _editorInput = _settings.editorInputBehaviorInPlayMode;
                _settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                _settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            }
            public void Dispose()
            { _settings.backgroundBehavior = _background; _settings.editorInputBehaviorInPlayMode = _editorInput; }
        }
    }
}
