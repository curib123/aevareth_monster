using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Linq;
using Aevareth.Core;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class StartupFlowTests
    {
        [UnityTest] public IEnumerator ReturningJourneyCanRetryBlockedPrismConversionWithoutReplayingOnboarding()
        {
            SaveFixture(JourneyOnboardingStage.Complete);string profile=File.ReadAllText(ProfilePath);
            string directory=Path.Combine(Path.GetTempPath(),"aevareth-returning-world-block-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
            string blocked=Path.Combine(directory,"world.json");
            string original="{\"version\":12,\"currentMapId\":\"verdant-reach\",\"currentNodes\":[{\"mapId\":\"verdant-reach\",\"nodeId\":\"keeper\"}],\"coins\":137,\"inventory\":[{\"itemId\":\"capture-sigil\",\"count\":2}]}";
            File.WriteAllText(blocked,original);var session=new WorldSession(blocked);File.Delete(blocked);Directory.CreateDirectory(blocked);
            var root=new GameObject("Isolated returning-world AppRoot").AddComponent<AppRoot>();var field=typeof(AppRoot).GetField("_world",BindingFlags.Instance|BindingFlags.NonPublic);field.SetValue(root,session);
            try
            {
                yield return Launch();
                Assert.That(Object.FindAnyObjectByType<HomeScreen>(),Is.Not.Null,"Completed journeys start at Home before world recovery.");
                Assert.That(session.Progress.GetCurrentNodeId("verdant-reach"),Is.EqualTo("keeper"));
                Assert.That(session.Progress.GetItemCount(ItemIds.CaptureSigil),Is.EqualTo(2));
                Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
                yield return WaitFor(()=>UnityEngine.EventSystems.EventSystem.current?.currentInputModule?.isActiveAndEnabled==true&&
                    FindButton("ExploreButton").isActiveAndEnabled&&FindButton("ExploreButton").interactable&&
                    Resources.FindObjectsOfTypeAll<CanvasGroup>().Where(group=>group.gameObject.scene==UnityEngine.SceneManagement.SceneManager.GetActiveScene()&&
                        group.isActiveAndEnabled&&group.GetComponent<Canvas>()!=null).All(group=>group.alpha>=.99f),"Home input must be ready.");
                yield return Click(FindButton("ExploreButton"));
                yield return WaitFor(()=>Resources.FindObjectsOfTypeAll<Button>().Any(b=>b.gameObject.scene.IsValid()&&b.name=="Retry Journey Save"&&b.gameObject.activeInHierarchy),"Continuing must offer retry when conversion cannot commit.",180);
                Assert.That(root.SavedProfile.OnboardingStage,Is.EqualTo(JourneyOnboardingStage.Complete));
                Assert.That(session.Progress.GetItemCount(ItemIds.CaptureSigil),Is.EqualTo(2));Assert.That(session.Progress.GetItemCount(ItemIds.Prism(MapElement.Grass)),Is.Zero);
                Assert.That(Object.FindAnyObjectByType<JourneyIntroductionView>().IsPlaying,Is.False);Assert.That(Object.FindAnyObjectByType<FirstWorldTutorialView>(),Is.Null);
                Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
                Directory.Delete(blocked);File.WriteAllText(blocked,original);yield return Click(FindButton("Retry Journey Save"));
                yield return WaitFor(()=>Object.FindAnyObjectByType<WorldMapScreen>() is WorldMapScreen map&&(map.IsPlatformerOpen||map.IsWorldSelectionOpen)&&!map.IsModalOpen,"Retry must restore the completed journey's usable map, without onboarding.",4);
                Assert.That(session.Progress.GetItemCount(ItemIds.CaptureSigil),Is.Zero);Assert.That(session.Progress.GetItemCount(ItemIds.Prism(MapElement.Grass)),Is.EqualTo(2));
                Assert.That(session.Progress.Coins,Is.EqualTo(137));Assert.That(session.Progress.GetCurrentNodeId("verdant-reach"),Is.EqualTo("keeper"));
                Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));Assert.That(Object.FindAnyObjectByType<JourneyIntroductionView>(),Is.Null);Assert.That(Object.FindAnyObjectByType<FirstWorldTutorialView>(),Is.Null);
            }
            finally
            {
                if(root!=null)field.SetValue(root,null);
                if(Directory.Exists(blocked))Directory.Delete(blocked);
                foreach(var file in Directory.GetFiles(directory))File.Delete(file);Directory.Delete(directory);
            }
        }
        [UnityTest] public IEnumerator BlockedInitialWorldSaveShowsRecoveryAndCanRetryWithoutRepeatingSelections()
        {
            SaveFixture(JourneyOnboardingStage.Introduction);string profile=File.ReadAllText(ProfilePath);
            string directory=Path.Combine(Path.GetTempPath(),"aevareth-first-world-block-"+Guid.NewGuid().ToString("N"));string blocked=Path.Combine(directory,"world.json");Directory.CreateDirectory(blocked);
            var root=new GameObject("Isolated first-world AppRoot").AddComponent<AppRoot>();var field=typeof(AppRoot).GetField("_world",BindingFlags.Instance|BindingFlags.NonPublic);field.SetValue(root,new WorldSession(blocked));
            try
            {
                yield return Launch();
                yield return WaitFor(()=>Resources.FindObjectsOfTypeAll<Button>().Any(b=>b.gameObject.scene.IsValid()&&b.name=="Retry Journey Save"&&b.gameObject.activeInHierarchy),"An initial world-write failure needs an accessible recovery action.",4);
                Assert.That(root.SavedProfile.OnboardingStage,Is.EqualTo(JourneyOnboardingStage.Introduction));Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
                Assert.That(Object.FindAnyObjectByType<JourneyIntroductionView>().IsPlaying,Is.False,"Uncommitted first-world initialization must remain on recovery, not start the story.");
                Directory.Delete(blocked);yield return Click(FindButton("Retry Journey Save"));
                yield return WaitFor(()=>Object.FindAnyObjectByType<JourneyIntroductionView>()?.IsPlaying==true,"Restored storage must resume the full pending story.",4);
                Assert.That(File.Exists(blocked),Is.True);Assert.That(root.SavedProfile.StarterId,Is.EqualTo("aquafin"));Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
                var commerce=CommerceCatalog.Load();var catalog=Resources.FindObjectsOfTypeAll<MonsterDefinition>();
                Assert.That(root.World.Progress.GetItemCount(ItemIds.Prism(MapElement.Water)),Is.EqualTo(GameBalance.Current.FreePrismFloor));
                Assert.That(root.World.TryInitializeAdventure(RealmAdventureCatalog.Load(),commerce,"aquafin",catalog),Is.True,root.World.LastError);
                Assert.That(root.World.Progress.GetItemCount(ItemIds.Prism(MapElement.Water)),Is.EqualTo(GameBalance.Current.FreePrismFloor),"Retrying initialization must not duplicate its first-bond kit.");
            }
            finally
            {
                if(root!=null)field.SetValue(root,null);
                if(Directory.Exists(blocked))Directory.Delete(blocked);
                foreach(var file in Directory.GetFiles(directory))File.Delete(file);Directory.Delete(directory);
            }
        }
        [UnityTest] public IEnumerator FinalTutorialCommitSurvivesImmediateFlowDisableAndRestoresInputOnReenable()
        {
            SaveFixture(JourneyOnboardingStage.Tutorial,3);yield return Launch();yield return WaitTutorial();
            var owner=Object.FindAnyObjectByType<WorldMapScreen>();var flow=Object.FindAnyObjectByType<FirstJourneyFlow>();
            bool motion=AevarethUiPreferences.ReducedMotion;
            try
            {
                AevarethUiPreferences.ReducedMotion=true;yield return null;
                var dialogue=Object.FindAnyObjectByType<StoryDialogueView>();
                while(dialogue.PageIndex+1<dialogue.PageCount){yield return new WaitForSecondsRealtime(.14f);yield return Click(dialogue);}
                yield return new WaitForSecondsRealtime(.14f);dialogue.Advance();
                Assert.That(AppRoot.Instance.SavedProfile.OnboardingStage,Is.EqualTo(JourneyOnboardingStage.Complete));flow.gameObject.SetActive(false);yield return null;flow.gameObject.SetActive(true);
                yield return WaitFor(()=>!owner.IsModalOpen,"Re-enabled completed flow must reconcile its saved completion and release input.",4);
                Assert.That(owner.GetComponent<CanvasGroup>().interactable,Is.True);Assert.That(owner.IsPlatformerOpen,Is.True);Assert.That(Object.FindAnyObjectByType<FirstWorldTutorialView>(),Is.Null);
            }
            finally{AevarethUiPreferences.ReducedMotion=motion;}
        }
    }
}
