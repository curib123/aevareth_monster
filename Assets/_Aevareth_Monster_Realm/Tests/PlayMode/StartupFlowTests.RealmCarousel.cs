using System.Collections;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
namespace Aevareth.Tests.PlayMode
{
    public sealed partial class StartupFlowTests
    {
        [UnityTest] public IEnumerator StarterSwipesSelectOnlyTheDraftWithoutArrowIndicators()
        {
            var profile=new JourneyProfile().WithCharacter("wayfarer").WithCharacterDetails("Aelia",21).ConfirmCharacter();new JourneyProfileStore(ProfilePath).Save(profile);
            yield return Launch();var selection=Object.FindAnyObjectByType<ChoiceSelectionScreen>();var carousel=Object.FindAnyObjectByType<CompanionCarousel>();
            string saved=System.IO.File.ReadAllText(ProfilePath);var scroll=carousel.GetComponent<ScrollRect>();
            foreach(int index in new[]{1,2,1,0})
            {
                Canvas.ForceUpdateCanvases();
                var viewport=scroll.viewport;var canvas=carousel.GetComponentInParent<Canvas>();
                float direction=index>selection.SelectedIndex?-1f:1f;
                Vector2 offset=new Vector2(viewport.rect.width*.30f*direction,0);
                Vector2 start=RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,viewport.TransformPoint(viewport.rect.center-offset));
                Vector2 end=RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,viewport.TransformPoint(viewport.rect.center+offset));
                InputSystem.QueueStateEvent(_mouse,new MouseState{position=start});yield return null;
                InputSystem.QueueStateEvent(_mouse,new MouseState{position=start}.WithButton(MouseButton.Left));yield return null;
                for(int step=1;step<=12;step++)
                {InputSystem.QueueStateEvent(_mouse,new MouseState{position=Vector2.Lerp(start,end,step/12f)}.WithButton(MouseButton.Left));yield return null;}
                InputSystem.QueueStateEvent(_mouse,new MouseState{position=end});yield return null;
                yield return new WaitForSecondsRealtime(.3f);
                Assert.That(selection.SelectedIndex,Is.EqualTo(index));
                Assert.That(scroll.horizontalNormalizedPosition,Is.EqualTo(index*.5f).Within(.03f));
                Assert.That(carousel.PreviousArrow.gameObject.activeSelf,Is.False);
                Assert.That(carousel.NextArrow.gameObject.activeSelf,Is.False);
            }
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
