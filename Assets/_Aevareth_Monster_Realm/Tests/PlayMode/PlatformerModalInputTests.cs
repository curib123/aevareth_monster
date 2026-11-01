using System.Collections;
using System.Reflection;
using System.Collections.Generic;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerModalInputTests
    {
        [UnityTest]
        public IEnumerator PauseFreezesAirbornePhysicsAndRestoresTimeOnResumeAndDisable()
        {
            float originalScale = Time.timeScale;
            var ownerObject = new GameObject("Adventure owner");
            ownerObject.SetActive(false);
            var owner = ownerObject.AddComponent<WorldMapScreen>();
            var course = new GameObject("Course");
            course.SetActive(false);
            var view = course.AddComponent<PlatformerAdventureView>();
            var open = new GameObject("Pause", typeof(RectTransform), typeof(Image), typeof(Button));
            var backdrop = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(Button));
            var panel = new GameObject("Pause panel");
            panel.SetActive(false);
            var player = new GameObject("Airborne player");
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.linearVelocity = Vector2.up * 3f;
            try
            {
                Set(view, "_pauseButton", open.GetComponent<Button>());
                Set(view, "_pauseBackdropButton", backdrop.GetComponent<Button>());
                Set(view, "_pauseRoot", panel);
                view.Bind(owner);
                course.SetActive(true);
                Time.timeScale = .65f;
                yield return new WaitForFixedUpdate();

                open.GetComponent<Button>().onClick.Invoke();
                Assert.That(panel.activeSelf, Is.True);
                Assert.That(owner.IsModalOpen, Is.True);
                Assert.That(Time.timeScale, Is.Zero);
                Vector2 position = body.position;
                yield return new WaitForSecondsRealtime(.12f);
                Assert.That(body.position, Is.EqualTo(position));

                backdrop.GetComponent<Button>().onClick.Invoke();
                Assert.That(panel.activeSelf, Is.False);
                Assert.That(Time.timeScale, Is.EqualTo(.65f));
                yield return new WaitForFixedUpdate();
                Assert.That(body.position.y, Is.GreaterThan(position.y));

                open.GetComponent<Button>().onClick.Invoke();
                course.SetActive(false);
                Assert.That(Time.timeScale, Is.EqualTo(.65f));
                Assert.That(panel.activeSelf, Is.False);
            }
            finally
            {
                Time.timeScale = originalScale;
                Object.Destroy(course); Object.Destroy(ownerObject); Object.Destroy(open);
                Object.Destroy(backdrop); Object.Destroy(panel); Object.Destroy(player);
            }
        }

        [UnityTest]
        public IEnumerator PauseClearsHeldMovementUntilPressedAgain()
        {
            float originalScale = Time.timeScale;
            var ownerObject = new GameObject("Adventure owner");
            ownerObject.SetActive(false);
            var owner = ownerObject.AddComponent<WorldMapScreen>();
            var player = new GameObject("Player");
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            var motor = player.AddComponent<PlatformerMotor>();
            var course = new GameObject("Course");
            course.SetActive(false);
            var view = course.AddComponent<PlatformerAdventureView>();
            var controls = course.AddComponent<PlatformerTouchControls>();
            var right = new GameObject("Right").AddComponent<PlatformerTouchButton>();
            var open = new GameObject("Pause", typeof(RectTransform), typeof(Image), typeof(Button));
            var backdrop = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(Button));
            var panel = new GameObject("Pause panel");
            panel.SetActive(false);
            var events = new GameObject("EventSystem").AddComponent<EventSystem>();
            var pointer = new PointerEventData(events) { pointerId = 1 };
            try
            {
                Set(controls, "_motor", motor);
                Set(controls, "_right", right);
                Set(view, "_controls", controls);
                Set(view, "_pauseButton", open.GetComponent<Button>());
                Set(view, "_pauseBackdropButton", backdrop.GetComponent<Button>());
                Set(view, "_pauseRoot", panel);
                view.Bind(owner);
                course.SetActive(true);
                Time.timeScale = 1f;
                right.OnPointerDown(pointer);
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.GreaterThan(0f));

                open.GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.That(owner.IsModalOpen, Is.True);
                Assert.That(body.linearVelocity.x, Is.Zero.Within(.01f));
                backdrop.GetComponent<Button>().onClick.Invoke();
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.Zero.Within(.01f));
                right.OnPointerUp(pointer);
                right.OnPointerDown(pointer);
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.GreaterThan(0f));
            }
            finally
            {
                Time.timeScale = originalScale;
                Object.Destroy(course); Object.Destroy(ownerObject); Object.Destroy(player);
                Object.Destroy(right.gameObject); Object.Destroy(open); Object.Destroy(backdrop);
                Object.Destroy(panel); Object.Destroy(events.gameObject);
            }
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator StoryModalReceivesTouchesInsteadOfTheOverlaidMovementControls()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var course = Object.Instantiate(prefab);
            var ownerObject = new GameObject("Adventure owner");
            ownerObject.SetActive(false);
            var owner = ownerObject.AddComponent<WorldMapScreen>();
            var modal = Object.Instantiate(Resources.Load<GameObject>("Aevareth/UI/StoryDialogue"));
            var dialogue = modal.GetComponent<StoryDialogueView>();
            var modalCanvas = modal.GetComponent<Canvas>();
            modalCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            modalCanvas.sortingOrder = 10;
            modal.SetActive(false);
            Set(owner, "_storyDialogue", dialogue);
            course.GetComponent<PlatformerAdventureView>().Bind(owner);
            var surface = course.transform.Find("Platformer HUD/Safe Controls/Gesture Surface");
            Assert.That(surface, Is.Not.Null);
            var events = new GameObject("EventSystem").AddComponent<EventSystem>();
            try
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                var surfaceRect = (RectTransform)surface;
                Vector2 position = RectTransformUtility.WorldToScreenPoint(null, surfaceRect.TransformPoint(new Vector2(0f, surfaceRect.rect.yMin + surfaceRect.rect.height * .2f)));
                var hits = new List<RaycastResult>();
                events.RaycastAll(new PointerEventData(events) { position = position }, hits);
                Assert.That(hits[0].gameObject, Is.EqualTo(surface.gameObject));

                dialogue.Open(new[] { new DialogueLine { Speaker = "Traveler", Text = "Hello." } }, null);
                yield return null;
                Canvas.ForceUpdateCanvases();
                hits.Clear();
                events.RaycastAll(new PointerEventData(events) { position = position }, hits);
                Assert.That(hits[0].gameObject.GetComponentInParent<StoryDialogueView>(), Is.EqualTo(dialogue), "The dialogue must receive touches while it is open.");

                dialogue.Close();
                yield return null;
                hits.Clear();
                events.RaycastAll(new PointerEventData(events) { position = position }, hits);
                Assert.That(hits[0].gameObject, Is.EqualTo(surface.gameObject));
            }
            finally
            {
                Object.Destroy(course); Object.Destroy(ownerObject); Object.Destroy(modal); Object.Destroy(events.gameObject);
            }
        }
#endif

        [UnityTest]
        public IEnumerator ModalStopsMovementAndRequiresAReleasedTouchToMoveAgain()
        {
            var ownerObject = new GameObject("Adventure owner");
            ownerObject.SetActive(false);
            var owner = ownerObject.AddComponent<WorldMapScreen>();
            var modal = Object.Instantiate(Resources.Load<GameObject>("Aevareth/UI/StoryDialogue"));
            var dialogue = modal.GetComponent<StoryDialogueView>();
            Set(owner, "_storyDialogue", dialogue);
            var player = new GameObject("Player");
            player.AddComponent<BoxCollider2D>();
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            var motor = player.AddComponent<PlatformerMotor>();
            var controlsObject = new GameObject("Controls");
            controlsObject.SetActive(false);
            var controls = controlsObject.AddComponent<PlatformerTouchControls>();
            var right = new GameObject("Right").AddComponent<PlatformerTouchButton>();
            right.transform.SetParent(controlsObject.transform);
            Set(controls, "_owner", owner);
            Set(controls, "_motor", motor);
            Set(controls, "_right", right);
            controlsObject.SetActive(true);
            var events = new GameObject("EventSystem").AddComponent<EventSystem>();
            var pointer = new PointerEventData(events) { pointerId = 1 };
            try
            {
                right.OnPointerDown(pointer);
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.GreaterThan(0f));
                dialogue.Open(new[] { new DialogueLine { Speaker = "Traveler", Text = "Hello." } }, null);
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.EqualTo(0f).Within(.01f));
                dialogue.Close();
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.EqualTo(0f).Within(.01f));
                right.OnPointerUp(pointer);
                right.OnPointerDown(pointer);
                yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.GreaterThan(0f));
            }
            finally
            {
                Object.Destroy(ownerObject); Object.Destroy(modal); Object.Destroy(player);
                Object.Destroy(controlsObject); Object.Destroy(events.gameObject);
            }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
