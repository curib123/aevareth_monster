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
                new JourneyProfileStore(ProfilePath).Save(new JourneyProfile("wanderer", StarterId, "Train Aelia", 21, JourneyOnboardingStage.Complete));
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
        public IEnumerator HomeInlinePortraitTrainsANonActiveCompanionAndReopeningSavesEachPointOnlyOnce()
        {
            yield return LoadScene(HomePath);var home=SceneComponent<HomeScreen>();var farm=Find<ScrollRect>("Monster Collection");var collection=home.CollectionView;
            var trainee=Definition(TraineeId);var session=AppRoot.Instance.World;int points=session.Progress.GetFreeStatPoints(trainee),hp=session.Progress.GetMonsterHp(trainee);
            var allocation=session.Progress.GetAllocation(TraineeId);var next=allocation;next.Hp++;
            int oldMaximum=session.Progress.GetMonsterStats(trainee).MaxHp,expectedMaximum=MonsterStats.For(trainee,session.Progress.GetMonsterLevel(TraineeId),next).MaxHp;
            int expectedHp=Math.Min(expectedMaximum,hp+expectedMaximum-oldMaximum);string profile=File.ReadAllText(ProfilePath);float timeScale=Time.timeScale;
            AssertRetiredTrainingRoutes();yield return OpenTrainingWithPointer(collection);
            Assert.That(home.IsCollectionOpen&&collection.TrainingView.IsOpen,Is.True);Assert.That(collection.IsOpen,Is.False);
            yield return WaitFor(()=>!farm.enabled,"Growth pauses the underlying inline collection.");Assert.That(session.Progress.ActiveMonsterId,Is.EqualTo(StarterId));
            yield return FocusAndClick(Find<Button>("TrainingStatAdd2"));Assert.That(session.Progress.GetMonsterHp(trainee),Is.EqualTo(expectedHp));
            Assert.That(session.Progress.GetMonsterStats(trainee).MaxHp,Is.EqualTo(expectedMaximum));Assert.That(session.Progress.GetFreeStatPoints(trainee),Is.EqualTo(points-1));
            var cross=BattleSkills.ForElement(MapElement.Grass)[0];yield return LearnAndEquip(cross,2);var loaded=new WorldSession(WorldPath);
            Assert.That(loaded.Progress.GetAllocation(TraineeId).Hp,Is.EqualTo(1));Assert.That(loaded.Progress.GetKnownSkillIds(trainee),Does.Contain(cross.Id));
            Assert.That(loaded.Progress.GetEquippedSkills(trainee)[2].Id,Is.EqualTo(cross.Id));Assert.That(loaded.Progress.GetEquippedSkills(trainee).Select(m=>m.Id).Distinct().Count(),Is.EqualTo(4));
            Assert.That(loaded.Progress.ActiveMonsterId,Is.EqualTo(StarterId));Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
            yield return Press(Key.Escape);Assert.That(collection.TrainingView.IsOpen||home.IsCollectionOpen||collection.IsOpen,Is.False);
            yield return WaitFor(()=>farm.enabled,"Closing direct Growth restores inline browsing.");Assert.That(Find<Button>("ExploreButton").interactable,Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(TrainingButton(collection).gameObject));
            yield return OpenTrainingWithPointer(collection);yield return FocusAndClick(Find<Button>("TrainingStatAdd0"));loaded=new WorldSession(WorldPath);
            Assert.That(loaded.Progress.GetAllocation(TraineeId).Offence,Is.EqualTo(1));Assert.That(loaded.Progress.GetAllocation(TraineeId).Total,Is.EqualTo(2),"Reopening binds one point-spend listener.");
            Assert.That(loaded.Progress.GetFreeStatPoints(trainee),Is.EqualTo(points-2));Assert.That(loaded.Progress.GetMonsterHp(trainee),Is.EqualTo(expectedHp));
            string beforeDisable=File.ReadAllText(WorldPath);collection.TrainingView.gameObject.SetActive(false);yield return null;
            Assert.That(collection.TrainingView.IsOpen||home.IsCollectionOpen,Is.False);Assert.That(farm.enabled,Is.True);Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(beforeDisable));
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(TrainingButton(collection).gameObject));
            int maximum=session.Progress.GetMonsterStats(trainee).MaxHp,coins=session.Progress.Coins;
            Assert.That(session.TryRecoverCompanions(StarterId,Resources.FindObjectsOfTypeAll<MonsterDefinition>()),Is.True,session.LastError);
            Assert.That(new WorldSession(WorldPath).Progress.GetMonsterHp(trainee),Is.EqualTo(maximum));Assert.That(session.Progress.Coins,Is.EqualTo(coins));
            Assert.That(session.Progress.ActiveMonsterId,Is.EqualTo(StarterId));Assert.That(Time.timeScale,Is.EqualTo(timeScale));Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
        }
        [UnityTest]
        public IEnumerator FieldReturnsHomeForSkillsAndTheLastLockedMoveRemainsReadOnlyWithSavedLocation()
        {
            yield return LoadScene(MapPath);var screen=SceneComponent<WorldMapScreen>();string worldId=screen.CurrentMap.Id;
            yield return Click(Find<Button>("WorldNode_"+worldId));yield return WaitFor(()=>screen.IsFieldOpen&&!screen.IsSelectingWorld,"The actual world entrance opens the field.");
            var session=AppRoot.Instance.World;string nodeId=session.Progress.GetCurrentNodeId(worldId),profile=File.ReadAllText(ProfilePath);int coins=session.Progress.Coins;
            AssertRetiredTrainingRoutes();
            yield return WaitFor(()=>!screen.IsLoading&&!screen.IsTravelling&&!screen.IsModalOpen&&Find<Button>("FieldJournalButton").IsInteractable(),"Field journal input is ready after entering the saved field.");
            yield return FocusAndClick(Find<Button>("FieldJournalButton"));
            yield return WaitFor(()=>SceneComponent<AdventureJournalView>().IsOpen,"The native field journal pointer opens its authored modal.");
            yield return Click(Find<Button>("Journal Return Home"));yield return LoadSceneWait(HomePath);
            var home=SceneComponent<HomeScreen>();var collection=home.CollectionView;var trainee=Definition(TraineeId);yield return OpenTrainingWithPointer(collection);
            yield return FocusAndClick(Find<Button>("TrainingStatAdd1"));var cross=BattleSkills.ForElement(MapElement.Grass)[0];yield return LearnAndEquip(cross,0);
            Assert.That(new WorldSession(WorldPath).Progress.GetAllocation(TraineeId).Defence,Is.EqualTo(1));Assert.That(new WorldSession(WorldPath).Progress.GetEquippedSkills(trainee)[0].Id,Is.EqualTo(cross.Id));
            Assert.That(session.Progress.ActiveMonsterId,Is.EqualTo(StarterId));string afterTraining=File.ReadAllText(WorldPath);
            var library=Find<ScrollRect>("CompanionTrainingScroll");Assert.That(library.content.rect.height,Is.GreaterThan(library.viewport.rect.height));Assert.That(BattleSkills.All.Count,Is.EqualTo(120));
            EventSystem.current.SetSelectedGameObject(Find<Button>("TrainSkill_"+BattleSkills.All[0].Id).gameObject);yield return null;
            yield return PressControllerDown();Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(Find<Button>("TrainSkill_"+BattleSkills.All[1].Id).gameObject));
            for(int i=2;i<BattleSkills.All.Count;i++){yield return Press(Key.DownArrow);Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(Find<Button>("TrainSkill_"+BattleSkills.All[i].Id).gameObject));}
            var last=BattleSkills.All.Last();var locked=Find<Button>("TrainSkill_"+last.Id);Assert.That(last.UnlockLevel,Is.GreaterThan(session.Progress.GetMonsterLevel(TraineeId)));
            Assert.That(locked.GetComponent<SkillCardPanel>().GetComponentsInChildren<Text>().Single(t=>t.name=="Skill State").text,Does.Contain("LOCKED"));
            Bounds visible=RectTransformUtility.CalculateRelativeRectTransformBounds(library.viewport,(RectTransform)locked.transform);
            Assert.That(visible.min.y,Is.GreaterThanOrEqualTo(library.viewport.rect.yMin-1));Assert.That(visible.max.y,Is.LessThanOrEqualTo(library.viewport.rect.yMax+1));
            yield return Press(Key.Enter);Assert.That(Find<Text>("TrainingStatus").text,Does.Contain(last.Requirements));Assert.That(session.Progress.GetKnownSkillIds(trainee),Does.Not.Contain(last.Id));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(afterTraining));yield return Press(Key.Escape);Assert.That(home.IsCollectionOpen,Is.False);Assert.That(collection.IsOpen,Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(TrainingButton(collection).gameObject));
            yield return Click(Find<Button>("ExploreButton"));yield return LoadSceneWait(MapPath);screen=SceneComponent<WorldMapScreen>();
            if(!screen.IsFieldOpen)yield return Click(Find<Button>("WorldNode_"+worldId));yield return WaitFor(()=>screen.IsFieldOpen&&!screen.IsSelectingWorld&&screen.CurrentMap.Id==worldId,"Return to the saved field.");
            Assert.That(session.Progress.GetCurrentNodeId(worldId),Is.EqualTo(nodeId));Assert.That(session.Progress.Coins,Is.EqualTo(coins));Assert.That(session.Progress.ActiveMonsterId,Is.EqualTo(StarterId));Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
        }
        private IEnumerator OpenTrainingWithPointer(CompanionCollectionView collection)
        {
            var card=Object.FindObjectsByType<MonsterRestCard>().Single(c=>c.Monster.Id==TraineeId);EventSystem.current.SetSelectedGameObject(card.gameObject);yield return null;yield return null;
            yield return Click(card.DetailsButton);yield return Click(Find<Button>("CodexTrainButton"));Assert.That(collection.TrainingView.IsOpen,Is.True);yield return UiAuditRecorder.Capture("training-growth");
        }
        private static Button TrainingButton(CompanionCollectionView collection)=>Object.FindObjectsByType<MonsterRestCard>().Single(c=>c.Monster.Id==TraineeId).DetailsButton;
        private static void AssertRetiredTrainingRoutes()
        {foreach(string name in new[]{"CompanionsButton","FieldCompanionsButton","WorldSelectionCompanionsButton"})Assert.That(Resources.FindObjectsOfTypeAll<Button>().Any(b=>b.gameObject.scene==SceneManager.GetActiveScene()&&b.name==name&&b.isActiveAndEnabled),Is.False,name+" is retired.");}
        private static IEnumerator LoadSceneWait(string path)
        {yield return WaitFor(()=>SceneManager.GetActiveScene().path==path&&!GildedLoadingScreen.IsVisible&&EventSystem.current!=null&&EventSystem.current.currentInputModule!=null&&Resources.FindObjectsOfTypeAll<CanvasGroup>().Where(g=>g.gameObject.scene==SceneManager.GetActiveScene()&&g.isActiveAndEnabled&&g.GetComponent<Canvas>()!=null).All(g=>g.alpha>=.99f),"The destination scene and input must finish its native transition.");yield return null;RecoveryTestClock.FreezeSystemClock(AppRoot.Instance?.World);}
        private IEnumerator LearnAndEquip(BattleSkill skill, int slot)
        {
            yield return Click(Find<Button>("CompanionTrainingSkillsTab"));
            yield return UiAuditRecorder.Capture("training-skills");
            yield return FocusAndClick(Find<Button>("TrainSkill_" + skill.Id));
            Assert.That(Find<Button>("TrainingSlot" + slot).interactable, Is.True, "Learning must request an explicit equipment slot.");
            yield return UiAuditRecorder.Capture("training-selected-" + skill.Id);
            yield return Click(Find<Button>("TrainingSlot" + slot));
            yield return UiAuditRecorder.Capture("training-equipped-" + skill.Id);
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
            RecoveryTestClock.FreezeSystemClock(AppRoot.Instance?.World);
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
