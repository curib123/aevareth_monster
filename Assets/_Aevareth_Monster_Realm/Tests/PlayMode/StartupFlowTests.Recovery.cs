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
                Directory.Delete(blocked);yield return Click(FindButton("Retry Journey Save"));
                yield return WaitFor(()=>Object.FindAnyObjectByType<JourneyIntroductionView>()?.IsPlaying==true,"Restored storage must resume the full pending story.",4);
                Assert.That(File.Exists(blocked),Is.True);Assert.That(root.SavedProfile.StarterId,Is.EqualTo("aquafin"));Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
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
            var owner=Object.FindAnyObjectByType<WorldMapScreen>();var flow=Object.FindAnyObjectByType<FirstJourneyFlow>();FindButton("TutorialContinueButton").onClick.Invoke();
            Assert.That(AppRoot.Instance.SavedProfile.OnboardingStage,Is.EqualTo(JourneyOnboardingStage.Complete));flow.gameObject.SetActive(false);yield return null;flow.gameObject.SetActive(true);
            yield return WaitFor(()=>!owner.IsModalOpen,"Re-enabled completed flow must reconcile its saved completion and release input.",4);
            Assert.That(owner.GetComponent<CanvasGroup>().interactable,Is.True);Assert.That(owner.IsFieldOpen,Is.True);Assert.That(Object.FindAnyObjectByType<FirstWorldTutorialView>(),Is.Null);
        }
    }
}
