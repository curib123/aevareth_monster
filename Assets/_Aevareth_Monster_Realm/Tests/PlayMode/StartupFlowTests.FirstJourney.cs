using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Core;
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
        private static string ProfilePath=>Path.Combine(Application.persistentDataPath,"journey-profile.json");
        private static string WorldPath=>Path.Combine(Application.persistentDataPath,"world-progress.json");
        [UnitySetUp] public IEnumerator SetUp()
        {
            Assert.That(Application.companyName,Is.EqualTo("CodexValidation"),"Run scene fixtures only in the disposable validation project.");
            Assert.That(Application.productName,Is.EqualTo("AevarethExplorationValidated"),"Do not use the player's save identity.");
            _ownsFixture=true;
            yield return DestroyRoots();_profileScope=new JourneyProfileFileScope(ProfilePath);_worldScope=new JourneyProfileFileScope(WorldPath);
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
        [UnityTest] public IEnumerator FreshLaunchBeginsAtCharacterWithoutAnExtraTitleStep()
        {yield return Launch();Assert.That(SceneManager.GetActiveScene().path,Is.EqualTo(JourneyStartup.CharacterScene));Assert.That(Object.FindAnyObjectByType<ChoiceSelectionScreen>(),Is.Not.Null);}
        [UnityTest] public IEnumerator SavedCharacterRestartBypassesCharacterAndKeepsThePermanentChoice()
        {
            var profile=new JourneyProfile().WithCharacter("wayfarer").WithCharacterDetails("Aelia",21).ConfirmCharacter();new JourneyProfileStore(ProfilePath).Save(profile);
            yield return Launch();Assert.That(SceneManager.GetActiveScene().path,Is.EqualTo(JourneyStartup.StarterScene));
            Assert.That(AppRoot.Instance.Profile.CharacterId,Is.EqualTo("wayfarer"));Assert.Throws<InvalidOperationException>(()=>AppRoot.Instance.SelectCharacter("wanderer"));
        }
        [UnityTest] public IEnumerator LegacyReturningJourneyResumesItsSavedWorldWithoutRepeatingSelections()
        {
            File.WriteAllText(ProfilePath,"{\"version\":2,\"characterId\":\"wanderer\",\"starterId\":\"leafkit\",\"characterName\":\"Aelia\",\"characterAge\":21}");
            File.WriteAllText(WorldPath,"{\"version\":11,\"currentMapId\":\"verdant-reach\",\"currentNodes\":[{\"mapId\":\"verdant-reach\",\"nodeId\":\"keeper\"}],\"coins\":137}");
            yield return Launch();Assert.That(SceneManager.GetActiveScene().path,Is.EqualTo(JourneyStartup.WorldScene));
            yield return WaitFor(()=>Object.FindAnyObjectByType<WorldMapScreen>()?.IsFieldOpen==true,"Returning players should resume their saved exploration.");
            Assert.That(AppRoot.Instance.World.Progress.CurrentMapId,Is.EqualTo("verdant-reach"));Assert.That(AppRoot.Instance.World.Progress.Coins,Is.EqualTo(137));
            Assert.That(AppRoot.Instance.Profile.OnboardingStage,Is.EqualTo(JourneyOnboardingStage.Complete));
        }
        private static IEnumerator DestroyRoots(){foreach(var root in Resources.FindObjectsOfTypeAll<AppRoot>().Where(r=>r.gameObject.scene.IsValid()))Object.Destroy(root.gameObject);foreach(var loading in Resources.FindObjectsOfTypeAll<GildedLoadingScreen>().Where(r=>r.gameObject.scene.IsValid()))Object.Destroy(loading.gameObject);yield return null;}
        private static IEnumerator Launch(){yield return SceneManager.LoadSceneAsync(Bootstrap);// Native cold resource loads measured 205.793s and 83.953s; wait on scene activation, not a fixed sleep.
            yield return WaitFor(()=>SceneManager.GetActiveScene().path!=Bootstrap,"Bootstrap must route to the first unfinished stage.",300);yield return WaitFor(()=>!GildedLoadingScreen.IsVisible,"Loading presentation must settle.");yield return null;}
        private static IEnumerator WaitFor(Func<bool> condition,string message,float timeout=30){float end=Time.realtimeSinceStartup+timeout;while(!condition()&&Time.realtimeSinceStartup<end)yield return null;Assert.That(condition(),Is.True,message+" Scene="+SceneManager.GetActiveScene().path+"; saved stage="+(AppRoot.Instance!=null?AppRoot.Instance.SavedProfile.OnboardingStage.ToString():"no AppRoot")+"; profile error="+(AppRoot.Instance!=null?AppRoot.Instance.ProfileLoadError:"no AppRoot")+"; loading="+GildedLoadingScreen.IsVisible+"; displayed progress="+(Object.FindAnyObjectByType<GildedLoadingScreen>()?.DisplayedProgress.ToString()??"no loader"));}
        private IEnumerator Click(Selectable button){Canvas.ForceUpdateCanvases();var rect=(RectTransform)button.transform;var canvas=button.GetComponentInParent<Canvas>();var point=RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,rect.TransformPoint(rect.rect.center));InputSystem.QueueStateEvent(_mouse,new MouseState{position=point});yield return null;InputSystem.QueueStateEvent(_mouse,new MouseState{position=point}.WithButton(MouseButton.Left));yield return null;InputSystem.QueueStateEvent(_mouse,new MouseState{position=point});yield return null;}
    }
}
