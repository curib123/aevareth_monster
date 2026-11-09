using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Core;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class StartupFlowTests
    {
        private const string Bootstrap="Assets/_Aevareth_Monster_Realm/Scenes/Bootstrap/Bootstrap.unity";
        private JourneyProfileFileScope _profileScope,_worldScope;
        private Mouse _mouse;
        private Keyboard _keyboard;
        private bool _ownsFixture;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;
        private static string ProfilePath=>JourneySavePaths.ProfilePath;
        private static string WorldPath=>JourneySavePaths.WorldPath;
        [UnitySetUp] public IEnumerator SetUp()
        {
            ValidationSession.RequireSafeStorage();
            _ownsFixture=true;
            yield return DestroyRoots();_profileScope=new JourneyProfileFileScope(ProfilePath);_worldScope=new JourneyProfileFileScope(WorldPath);_backupBaseline=PortableJourneySaves.ListBackups(SaveLocation.Default);
            _background=InputSystem.settings.backgroundBehavior;_editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _mouse=InputSystem.AddDevice<Mouse>();_keyboard=InputSystem.AddDevice<Keyboard>();
            _ignoreHostState=(eventPtr,device)=>{if(device!=_mouse&&device!=_keyboard&&!_extraDevices.Contains(device)&&(eventPtr.IsA<StateEvent>()||eventPtr.IsA<DeltaStateEvent>()))eventPtr.handled=true;};InputSystem.onEvent+=_ignoreHostState;yield return null;
        }
        [UnityTearDown] public IEnumerator TearDown()
        {
            if(!_ownsFixture)yield break;
            var previous=SceneManager.GetActiveScene();var cleanup=SceneManager.CreateScene("FirstJourneyCleanup-"+Guid.NewGuid().ToString("N"));SceneManager.SetActiveScene(cleanup);
            if(previous.IsValid()&&previous.isLoaded)yield return SceneManager.UnloadSceneAsync(previous);
            yield return DestroyRoots();
            InputSystem.onEvent-=_ignoreHostState;foreach(var device in _extraDevices)if(device.added)InputSystem.RemoveDevice(device);_extraDevices.Clear();Time.timeScale=1;
            if(_mouse!=null&&_mouse.added)InputSystem.RemoveDevice(_mouse);if(_keyboard!=null&&_keyboard.added)InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.backgroundBehavior=_background;InputSystem.settings.editorInputBehaviorInPlayMode=_editorInput;
            _worldScope?.Dispose();_profileScope?.Dispose();
            _ownsFixture=false;
        }
        [UnityTest] public IEnumerator FreshLaunchShowsTitleAndContinueOpensCharacterSelection()
        {
            yield return LaunchRaw();
            Assert.That(SceneManager.GetActiveScene().path,Is.EqualTo(JourneyStartup.TitleScene));
            Assert.That(File.Exists(ProfilePath),Is.False,"Opening the title must not create a profile.");
            yield return ContinueFromTitle();
            yield return WaitScene(JourneyStartup.CharacterScene);
            Assert.That(Object.FindAnyObjectByType<ChoiceSelectionScreen>(),Is.Not.Null);
        }
        [UnityTest] public IEnumerator SavedEmptyProfileStillResumesCharacterSelection()
        {
            new JourneyProfileStore(ProfilePath).Save(new JourneyProfile());
            yield return LaunchRaw();
            Assert.That(SceneManager.GetActiveScene().path,Is.EqualTo(JourneyStartup.TitleScene),"The title always opens first.");
            yield return ContinueFromTitle();yield return WaitScene(JourneyStartup.CharacterScene);
        }
        [UnityTest] public IEnumerator SavedCharacterRestartBypassesCharacterAndKeepsThePermanentChoice()
        {
            var profile=new JourneyProfile().WithCharacter("wayfarer").WithCharacterDetails("Aelia",21).ConfirmCharacter();new JourneyProfileStore(ProfilePath).Save(profile);
            yield return Launch();Assert.That(SceneManager.GetActiveScene().path,Is.EqualTo(JourneyStartup.StarterScene));
            Assert.That(AppRoot.Instance.Profile.CharacterId,Is.EqualTo("wayfarer"));Assert.Throws<InvalidOperationException>(()=>AppRoot.Instance.SelectCharacter("wanderer"));
        }
        [UnityTest, Timeout(600000)] public IEnumerator LegacyReturningJourneyStartsAtHomeAndContinuesAtItsSavedCheckpoint()
        {
            File.WriteAllText(ProfilePath,"{\"version\":2,\"characterId\":\"wanderer\",\"starterId\":\"leafkit\",\"characterName\":\"Aelia\",\"characterAge\":21}");
            File.WriteAllText(WorldPath,"{\"version\":11,\"currentMapId\":\"verdant-reach\",\"currentNodes\":[{\"mapId\":\"verdant-reach\",\"nodeId\":\"keeper\"}],\"coins\":137}");
            const string home="Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity";
            yield return Launch();
            Assert.That(SceneManager.GetActiveScene().path,Is.EqualTo(home));
            Assert.That(Object.FindAnyObjectByType<HomeScreen>(),Is.Not.Null);
            Assert.That(AppRoot.Instance.SavedProfile.OnboardingStage,Is.EqualTo(JourneyOnboardingStage.Complete));
            Assert.That(AppRoot.Instance.World.Progress.CurrentMapId,Is.EqualTo("verdant-reach"));
            Assert.That(AppRoot.Instance.World.Progress.GetCurrentNodeId("verdant-reach"),Is.EqualTo("keeper"));
            Assert.That(AppRoot.Instance.World.Progress.Coins,Is.EqualTo(137));
            Assert.That(Object.FindAnyObjectByType<ChoiceSelectionScreen>(),Is.Null);
            yield return WaitFor(()=>UnityEngine.EventSystems.EventSystem.current?.currentInputModule?.isActiveAndEnabled==true&&
                FindButton("ExploreButton").isActiveAndEnabled&&FindButton("ExploreButton").interactable&&
                Resources.FindObjectsOfTypeAll<CanvasGroup>().Where(group=>group.gameObject.scene==SceneManager.GetActiveScene()&&
                    group.isActiveAndEnabled&&group.GetComponent<Canvas>()!=null).All(group=>group.alpha>=.99f),
                "Home's Continue Adventure button and input must be ready.");
            yield return Click(FindButton("ExploreButton"));
            yield return WaitFor(()=>SceneManager.GetActiveScene().path==JourneyStartup.WorldScene&&!GildedLoadingScreen.IsVisible,
                "Continue Adventure must open the saved world.",300);
            yield return WaitFor(()=>Object.FindAnyObjectByType<WorldMapScreen>()?.IsPlatformerOpen==true,
                "Continue Adventure must resume the authored platformer course.",180);
            var course=Object.FindAnyObjectByType<PlatformerAdventureView>();
            Assert.That(course,Is.Not.Null);
            var checkpoint=course.transform.Find("Keeper Checkpoint");
            Assert.That(checkpoint,Is.Not.Null);
            var body=course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
            Assert.That(body.position.x,Is.EqualTo(checkpoint.position.x).Within(.1f));
            Assert.That(body.position.y,Is.EqualTo(checkpoint.position.y).Within(.2f));
            Assert.That(AppRoot.Instance.World.Progress.GetCurrentNodeId("verdant-reach"),Is.EqualTo("keeper"));
            Assert.That(AppRoot.Instance.World.Progress.Coins,Is.EqualTo(137));
        }
#if UNITY_EDITOR
        [Serializable] private sealed class PendingBattleSaveProbe { public ItemBattleCheckpoint pendingItemBattle; }
        [UnityTest, Timeout(600000)] public IEnumerator PendingBattleSurvivesRestartAtHomeAndResumesOnContinue()
        {
            SaveFixture(JourneyOnboardingStage.Complete);
            File.WriteAllText(WorldPath,"{\"version\":12,\"currentMapId\":\"verdant-reach\",\"currentNodes\":[{\"mapId\":\"verdant-reach\",\"nodeId\":\"wild-meadow\"}],\"completedNodes\":[\"verdant-reach/arrival\",\"verdant-reach/keeper\",\"verdant-reach/path-brook\"],\"storyFlags\":[\"verdant-reach-welcomed\",\"lanterns-heart-failing\"]}");
            var map=UnityEditor.AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            var catalog=UnityEditor.AssetDatabase.FindAssets("t:MonsterDefinition",new[]{"Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters"})
                .Select(UnityEditor.AssetDatabase.GUIDToAssetPath).Select(UnityEditor.AssetDatabase.LoadAssetAtPath<MonsterDefinition>).Where(monster=>monster!=null).ToArray();
            var session=new WorldSession(WorldPath);session.SelectMap(map);
            Assert.That(session.VisitNode(map,"wild-meadow",1),Is.EqualTo(NodeVisitResult.Battle),session.LastError);
            var battle=session.CreateBattle("aquafin",catalog,1);
            int turn=battle.TurnNumber,playerHp=battle.PlayerHp,enemyHp=battle.EnemyHp;
            string checkpoint=JsonUtility.ToJson(JsonUtility.FromJson<PendingBattleSaveProbe>(File.ReadAllText(WorldPath)).pendingItemBattle);
            Assert.That(session.HasPendingBattle,Is.True);
            yield return Launch();
            Assert.That(Object.FindAnyObjectByType<HomeScreen>(),Is.Not.Null);
            Assert.That(AppRoot.Instance.World.HasPendingBattle,Is.True);
            Assert.That(JsonUtility.ToJson(JsonUtility.FromJson<PendingBattleSaveProbe>(File.ReadAllText(WorldPath)).pendingItemBattle),Is.EqualTo(checkpoint));
            yield return WaitFor(()=>UnityEngine.EventSystems.EventSystem.current?.currentInputModule?.isActiveAndEnabled==true&&
                FindButton("ExploreButton").isActiveAndEnabled&&FindButton("ExploreButton").interactable&&
                Resources.FindObjectsOfTypeAll<CanvasGroup>().Where(group=>group.gameObject.scene==SceneManager.GetActiveScene()&&
                    group.isActiveAndEnabled&&group.GetComponent<Canvas>()!=null).All(group=>group.alpha>=.99f),"Home input must be ready.");
            yield return Click(FindButton("ExploreButton"));
            const string battleScene="Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";
            yield return WaitFor(()=>SceneManager.GetActiveScene().path==battleScene&&!GildedLoadingScreen.IsVisible&&
                Object.FindAnyObjectByType<BattleScreen>()?.State!=null,"Continue must resume the saved battle.",300);
            var resumed=Object.FindAnyObjectByType<BattleScreen>().State;
            Assert.That(resumed.TurnNumber,Is.EqualTo(turn));Assert.That(resumed.PlayerHp,Is.EqualTo(playerHp));Assert.That(resumed.EnemyHp,Is.EqualTo(enemyHp));
            Assert.That(AppRoot.Instance.World.HasPendingBattle,Is.True);
        }
#endif
        private static IEnumerator DestroyRoots(){foreach(var root in Resources.FindObjectsOfTypeAll<AppRoot>().Where(r=>r.gameObject.scene.IsValid()))Object.Destroy(root.gameObject);foreach(var loading in Resources.FindObjectsOfTypeAll<GildedLoadingScreen>().Where(r=>r.gameObject.scene.IsValid()))Object.Destroy(loading.gameObject);yield return null;}
        /// <summary>Title "Continue": New Game when nothing is saved, otherwise Load Game then Continue Autosave.</summary>
        private IEnumerator ContinueFromTitle()
        {
            if (!PortableJourneySaves.HasLocalSave) { yield return Click(FindButton("BeginJourneyButton")); yield break; }
            yield return Click(FindButton("LoadGameButton"));
            yield return Click(FindButton("Primary Action"));
        }
        private IEnumerator Launch()
        {
            yield return LaunchRaw();
            if (SceneManager.GetActiveScene().path == JourneyStartup.TitleScene && string.IsNullOrEmpty(AppRoot.Instance.ProfileLoadError))
            {
                yield return ContinueFromTitle();
                // Fresh journeys land on character creation; saved ones on their persisted checkpoint.
                yield return WaitFor(()=>SceneManager.GetActiveScene().path!=JourneyStartup.TitleScene&&!GildedLoadingScreen.IsVisible,"The title must route to the saved checkpoint.",120);
                yield return null;
            }
        }
        private static IEnumerator LaunchRaw(){yield return SceneManager.LoadSceneAsync(Bootstrap);// Native cold resource loads measured 205.793s and 83.953s; wait on scene activation, not a fixed sleep.
            yield return WaitFor(()=>SceneManager.GetActiveScene().path!=Bootstrap,"Bootstrap must route to the first unfinished stage.",300);yield return WaitFor(()=>!GildedLoadingScreen.IsVisible,"Loading presentation must settle.");yield return null;}
        private static IEnumerator WaitFor(Func<bool> condition,string message,float timeout=30){float end=Time.realtimeSinceStartup+timeout;while(!condition()&&Time.realtimeSinceStartup<end)yield return null;Assert.That(condition(),Is.True,message+" Scene="+SceneManager.GetActiveScene().path+"; saved stage="+(AppRoot.Instance!=null?AppRoot.Instance.SavedProfile.OnboardingStage.ToString():"no AppRoot")+"; profile error="+(AppRoot.Instance!=null?AppRoot.Instance.ProfileLoadError:"no AppRoot")+"; world error="+(AppRoot.Instance!=null?AppRoot.Instance.World.LastError:"no AppRoot")+"; recovery="+Resources.FindObjectsOfTypeAll<Button>().Any(button=>button.gameObject.scene==SceneManager.GetActiveScene()&&button.name=="Retry Journey Save"&&button.gameObject.activeInHierarchy)+"; loading="+GildedLoadingScreen.IsVisible+"; displayed progress="+(Object.FindAnyObjectByType<GildedLoadingScreen>()?.DisplayedProgress.ToString()??"no loader"));}
        private IEnumerator Click(Selectable button){Canvas.ForceUpdateCanvases();var rect=(RectTransform)button.transform;var canvas=button.GetComponentInParent<Canvas>();var point=RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,rect.TransformPoint(rect.rect.center));InputSystem.QueueStateEvent(_mouse,new MouseState{position=point});yield return null;InputSystem.QueueStateEvent(_mouse,new MouseState{position=point}.WithButton(MouseButton.Left));yield return null;InputSystem.QueueStateEvent(_mouse,new MouseState{position=point});yield return null;}
    }
}
