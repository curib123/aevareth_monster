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
        [UnityTest] public IEnumerator StarterChevronButtonsScrollOnlyTheDraftAndRespectBothEnds()
        {
            var profile=new JourneyProfile().WithCharacter("wayfarer").WithCharacterDetails("Aelia",21).ConfirmCharacter();new JourneyProfileStore(ProfilePath).Save(profile);
            yield return Launch();var selection=Object.FindAnyObjectByType<ChoiceSelectionScreen>();var carousel=Object.FindAnyObjectByType<CompanionCarousel>();
            string saved=System.IO.File.ReadAllText(ProfilePath);var scroll=carousel.GetComponent<ScrollRect>();
            Assert.That(carousel.PreviousArrow.interactable,Is.False);Assert.That(carousel.NextArrow.interactable,Is.True);
            yield return Click(carousel.NextArrow);yield return new WaitForSecondsRealtime(.3f);
            Assert.That(selection.SelectedId,Is.EqualTo("aquafin"));Assert.That(scroll.horizontalNormalizedPosition,Is.EqualTo(.5f).Within(.03f));
            Assert.That(carousel.PreviousArrow.interactable&&carousel.NextArrow.interactable,Is.True);
            yield return Click(carousel.NextArrow);yield return new WaitForSecondsRealtime(.3f);
            Assert.That(selection.SelectedId,Is.EqualTo("flampio"));Assert.That(scroll.horizontalNormalizedPosition,Is.EqualTo(1).Within(.03f));Assert.That(carousel.NextArrow.interactable,Is.False);
            carousel.NextArrow.onClick.Invoke();Assert.That(selection.SelectedId,Is.EqualTo("flampio"));
            yield return Click(carousel.PreviousArrow);yield return Click(carousel.PreviousArrow);yield return new WaitForSecondsRealtime(.3f);
            Assert.That(selection.SelectedId,Is.EqualTo("leafkit"));Assert.That(scroll.horizontalNormalizedPosition,Is.EqualTo(0).Within(.03f));
            Assert.That(System.IO.File.ReadAllText(ProfilePath),Is.EqualTo(saved));Assert.That(AppRoot.Instance.SavedProfile.StarterId,Is.Empty);
        }
        [UnityTest] public IEnumerator RealmStarterHorizontalFocusSelectsTheCenteredCardBeforeConfirm()
        {
            var profile=new JourneyProfile().WithCharacter("wayfarer").WithCharacterDetails("Aelia",21).ConfirmCharacter();new JourneyProfileStore(ProfilePath).Save(profile);
            yield return Launch();var selection=Object.FindAnyObjectByType<ChoiceSelectionScreen>();var carousel=Object.FindAnyObjectByType<CompanionCarousel>();
            Assert.That(carousel,Is.Not.Null);var scroll=carousel.GetComponent<ScrollRect>();Assert.That(scroll.horizontal,Is.True);Assert.That(scroll.vertical,Is.False);
            EventSystem.current.SetSelectedGameObject(FindButton("StarterChoice_leafkit").gameObject);
            yield return Press(Key.RightArrow);Assert.That(selection.SelectedId,Is.EqualTo("aquafin"));
            yield return new WaitForSecondsRealtime(.3f);Assert.That(scroll.horizontalNormalizedPosition,Is.EqualTo(.5f).Within(.03f));
            Assert.That(selection.SelectedIndex,Is.EqualTo(1));
            Assert.That(selection.GetComponentsInChildren<Text>().Any(t=>t.text=="2 / 3"),Is.True,"The compact counter follows the selected card.");
            yield return UiAuditRecorder.Capture("realm-starter-horizontal-selected-aquafin");
            yield return Press(Key.DownArrow);Assert.That(EventSystem.current.currentSelectedGameObject,Is.EqualTo(FindButton("ConfirmSelectionButton").gameObject));
            yield return Press(Key.Enter);yield return WaitScene(JourneyStartup.WorldScene);
            Assert.That(AppRoot.Instance.SavedProfile.StarterId,Is.EqualTo("aquafin"));
        }
    }
}
