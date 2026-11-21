using System.Collections;
using System.IO;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class StartupFlowTests
    {
        [UnityTest] public IEnumerator CharacterEnterMovesThroughFieldsAndRequiresASeparateConfirmation()
        {
            yield return Launch();
            yield return Type(Field("CharacterNameInput"), "Aelia");
            yield return Press(Key.Enter);
            yield return WaitFor(() => Field("CharacterAgeInput").isFocused, "Name Enter must focus Age.");
            Assert.That(File.Exists(ProfilePath), Is.False);
            yield return Type(Field("CharacterAgeInput"), "21");
            yield return Press(Key.Enter);
            var confirm = FindButton("ConfirmSelectionButton");
            yield return WaitFor(() => EventSystem.current.currentSelectedGameObject == confirm.gameObject,
                "Age Enter must focus Continue after the key is released.");
            yield return null;
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(JourneyStartup.CharacterScene));
            Assert.That(File.Exists(ProfilePath), Is.False, "Finishing a field must not save the journey.");
            yield return Press(Key.Enter);
            yield return WaitScene(JourneyStartup.StarterScene);
            Assert.That(AppRoot.Instance.SavedProfile.CharacterName, Is.EqualTo("Aelia"));
            Assert.That(AppRoot.Instance.SavedProfile.CharacterAge, Is.EqualTo(21));
        }

        [UnityTest] public IEnumerator CharacterTabAndShiftTabFollowTheFormWithoutSaving()
        {
            yield return Launch();
            yield return Click(Field("CharacterNameInput"));
            yield return WaitFor(() => Field("CharacterNameInput").isFocused, "Name must own editing.");
            yield return Press(Key.Tab);
            yield return WaitFor(() => Field("CharacterAgeInput").isFocused, "Tab must focus Age.");
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.LeftShift, Key.Tab));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            yield return WaitFor(() => Field("CharacterNameInput").isFocused, "Shift-Tab must return to Name.");
            yield return Press(Key.Tab);
            yield return Press(Key.Tab);
            yield return WaitFor(() => EventSystem.current.currentSelectedGameObject == FindButton("ConfirmSelectionButton").gameObject,
                "Tab from Age must focus Continue.");
            Assert.That(File.Exists(ProfilePath), Is.False);
        }

        [UnityTest] public IEnumerator CharacterEscapeDismissesEditingAndReenableKeepsTheUnsavedDraft()
        {
            yield return Launch();
            var screen = Object.FindAnyObjectByType<ChoiceSelectionScreen>();
            screen.SelectChoice(1);
            yield return Type(Field("CharacterNameInput"), "Aelia");
            yield return Press(Key.Escape);
            Assert.That(Field("CharacterNameInput").isFocused, Is.False);
            Assert.That(Field("CharacterNameInput").text, Is.EqualTo("Aelia"));
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(JourneyStartup.CharacterScene));
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(FindButton("ConfirmSelectionButton").gameObject));
            Field("CharacterAgeInput").text = "21";
            screen.gameObject.SetActive(false);
            yield return null;
            screen.gameObject.SetActive(true);
            yield return null;
            Assert.That(screen.SelectedId, Is.EqualTo("wayfarer"));
            Assert.That(Field("CharacterNameInput").text, Is.EqualTo("Aelia"));
            Assert.That(Field("CharacterAgeInput").text, Is.EqualTo("21"));
            Assert.That(File.Exists(ProfilePath), Is.False);
            Assert.That(AppRoot.Instance.SavedProfile.HasCharacterDetails, Is.False);
        }

        [UnityTest] public IEnumerator CharacterNativeCancelRetainsCommittedTextAndNeverAdvances()
        {
            yield return Launch();
            var name = Field("CharacterNameInput");
            yield return Type(name, "Aelia");
            // Exercise uGUI's cancellation path, including its rollback to the activation-time text.
            name.ProcessEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.Escape });
            name.DeactivateInputField();
            Assert.That(name.wasCanceled, Is.True);
            Assert.That(name.text, Is.EqualTo("Aelia"));
            name.onSubmit.Invoke(name.text);
            yield return null;
            yield return null;
            Assert.That(Field("CharacterAgeInput").isFocused, Is.False);
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(JourneyStartup.CharacterScene));
            Assert.That(File.Exists(ProfilePath), Is.False);
        }

        [UnityTest] public IEnumerator CharacterCompositionAndItsCommitFrameCannotAdvanceTheForm()
        {
            yield return Launch();
            var name = Field("CharacterNameInput");
            yield return Click(name);
            yield return WaitFor(() => name.isFocused, "Name must own the IME edit.");
            _keyboard.OnIMECompositionChanged(new IMECompositionString("\u3042"));
            name.onSubmit.Invoke(name.text);
            yield return Press(Key.Enter);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(name.gameObject));
            Assert.That(Field("CharacterAgeInput").isFocused, Is.False);
            // uGUI may finish the edit on Return even when form navigation is suppressed.
            yield return Click(name);
            yield return WaitFor(() => name.isFocused, "The next composition must begin in Name.");
            yield return null;
            // An IME may send committed text without a final empty composition event.
            _keyboard.OnIMECompositionChanged(new IMECompositionString("\u3042"));
            _keyboard.OnTextInput('\u3042');
            name.onSubmit.Invoke(name.text);
            yield return null;
            yield return null;
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(name.gameObject));
            name.onSubmit.Invoke(name.text);
            name.onSubmit.Invoke(name.text);
            yield return WaitFor(() => Field("CharacterAgeInput").isFocused, "A later explicit submit must advance once.");
            Assert.That(File.Exists(ProfilePath), Is.False);
        }

        [UnityTest] public IEnumerator CharacterPointerBlurAndPendingSubmitDoNotStealTheTappedChoice()
        {
            yield return Launch();
            var name = Field("CharacterNameInput");
            var age = Field("CharacterAgeInput");
            yield return Click(name);
            yield return WaitFor(() => name.isFocused, "Name must own editing.");
            yield return Click(age);
            yield return WaitFor(() => age.isFocused, "An ordinary pointer blur must keep the tapped Age field.");
            yield return null;
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(age.gameObject));
            yield return Click(name);
            yield return WaitFor(() => name.isFocused, "Name must own editing again.");
            var choice = FindButton("CharacterChoice_wayfarer");
            Vector2 point = Point(choice);
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = point });
            yield return null;
            name.onSubmit.Invoke(name.text);
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = point });
            yield return null;
            yield return null;
            Assert.That(Object.FindAnyObjectByType<ChoiceSelectionScreen>().SelectedId, Is.EqualTo("wayfarer"));
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(choice.gameObject));
            Assert.That(age.isFocused, Is.False);
            Assert.That(File.Exists(ProfilePath), Is.False);
        }

        [UnityTest] public IEnumerator CharacterRaisedContinueKeepsItsPointerPressAndSavesOnTheFirstRelease()
        {
            yield return Launch();
            SetDetails();
            yield return Click(Field("CharacterNameInput"));
            yield return WaitFor(() => Field("CharacterNameInput").isFocused, "The form must begin in an editing state.");
            var layout = Object.FindAnyObjectByType<ChoiceSelectionLayout>();
            var confirm = FindButton("ConfirmSelectionButton");
            var rect = (RectTransform)confirm.transform;
            var canvas = confirm.GetComponentInParent<Canvas>();
            Canvas.ForceUpdateCanvases();
            var display = new Vector2(Screen.width, Screen.height);
            var safe = Screen.safeArea;
            if (safe.width <= 0 || safe.height <= 0) safe = new Rect(Vector2.zero, display);
            // Inject platform geometry; pointer down/up still travel through the saved scene's real EventSystem.
            layout.enabled = false;
            layout.ApplyKeyboardLayout(display, safe, new Rect(0, 0, display.x, display.y * .42f), true, true, false);
            Vector2 raised = rect.anchoredPosition;
            Vector2 point = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, rect.TransformPoint(rect.rect.center));
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = point });
            yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
            yield return null;
            layout.ApplyKeyboardLayout(display, safe, Rect.zero, false, false, false, pointerInteractionActive: true);
            Assert.That(rect.anchoredPosition, Is.EqualTo(raised), "Blur must not move Continue during its active pointer press.");
            Assert.That(File.Exists(ProfilePath), Is.False, "Pointer down must not confirm.");
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = point });
            yield return null;
            yield return WaitScene(JourneyStartup.StarterScene);
            Assert.That(new JourneyProfileStore(ProfilePath).Load().OnboardingStage, Is.EqualTo(JourneyOnboardingStage.StarterSelection));
        }
    }
}
