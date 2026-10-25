using System.Collections;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;
namespace Aevareth.Tests.PlayMode
{
    public sealed partial class StartupFlowTests
    {
        [UnityTest] public IEnumerator RealmStarterHorizontalFocusSelectsTheCenteredCardBeforeConfirm()
        {
            var profile=new JourneyProfile().WithCharacter("wayfarer").WithCharacterDetails("Aelia",21).ConfirmCharacter();new JourneyProfileStore(ProfilePath).Save(profile);
            yield return Launch();var selection=Object.FindAnyObjectByType<ChoiceSelectionScreen>();var carousel=Object.FindAnyObjectByType<CompanionCarousel>();
            Assert.That(carousel,Is.Not.Null);var scroll=carousel.GetComponent<ScrollRect>();Assert.That(scroll.horizontal,Is.True);Assert.That(scroll.vertical,Is.False);
            EventSystem.current.SetSelectedGameObject(FindButton("StarterChoice_leafkit").gameObject);
            yield return Press(Key.RightArrow);Assert.That(selection.SelectedId,Is.EqualTo("aquafin"));
            yield return new WaitForSecondsRealtime(.3f);Assert.That(scroll.horizontalNormalizedPosition,Is.EqualTo(.5f).Within(.03f));
            Assert.That(selection.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("Aquafin")&&t.text.Contains("selected")),Is.True);
            yield return UiAuditRecorder.Capture("realm-starter-horizontal-selected-aquafin");
            yield return Press(Key.DownArrow);Assert.That(EventSystem.current.currentSelectedGameObject,Is.EqualTo(FindButton("ConfirmSelectionButton").gameObject));
            yield return Press(Key.Enter);yield return WaitScene(JourneyStartup.WorldScene);
            Assert.That(AppRoot.Instance.SavedProfile.StarterId,Is.EqualTo("aquafin"));
        }
    }
}
