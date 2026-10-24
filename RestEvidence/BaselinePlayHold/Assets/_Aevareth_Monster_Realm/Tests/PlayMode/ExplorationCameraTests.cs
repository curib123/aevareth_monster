using System.Collections;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed class ExplorationCameraTests
    {
        private GameObject _root;
        private ScrollRect _scroll;
        private AdventureFieldCamera _camera;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Camera regression canvas", typeof(RectTransform), typeof(Canvas));
            _root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(ScrollRect));
            viewport.transform.SetParent(_root.transform, false);
            var viewportRect = viewport.GetComponent<RectTransform>();
            viewportRect.sizeDelta = new Vector2(1080f, 1920f);
            var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(viewport.transform, false);
            content.anchorMin = content.anchorMax = content.pivot = Vector2.zero;
            content.sizeDelta = new Vector2(3200f, 5600f);
            _scroll = viewport.GetComponent<ScrollRect>();
            _scroll.viewport = viewportRect;
            _scroll.content = content;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.inertia = false;
            _scroll.scrollSensitivity = 90f;
            _camera = viewport.AddComponent<AdventureFieldCamera>();
            _camera.Configure(_scroll);
            Canvas.ForceUpdateCanvases();
            _camera.Focus(new Vector2(1600f, 2800f), true);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        [UnityTest]
        public IEnumerator WheelAndDragCannotReleaseTheAutomaticCamera()
        {
            Vector2 before = _scroll.content.anchoredPosition;
            var pointer = new PointerEventData(EventSystem.current) { scrollDelta = Vector2.down * 3f };
            ExecuteEvents.Execute(_scroll.gameObject, pointer, ExecuteEvents.scrollHandler);
            pointer.position = new Vector2(400, 400);
            ExecuteEvents.Execute(_scroll.gameObject, pointer, ExecuteEvents.beginDragHandler);
            pointer.position += new Vector2(300, 400);
            ExecuteEvents.Execute(_scroll.gameObject, pointer, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(_scroll.gameObject, pointer, ExecuteEvents.endDragHandler);
            yield return null;
            Assert.That(Vector2.Distance(before, _scroll.content.anchoredPosition), Is.LessThan(.1f));
            _camera.Focus(new Vector2(1700f, 3000f));
            ExecuteEvents.Execute(_scroll.gameObject, pointer, ExecuteEvents.scrollHandler);
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.That(Vector2.Distance(before, _scroll.content.anchoredPosition), Is.GreaterThan(20f),
                "A wheel gesture must not cancel game-directed framing.");
        }

        [UnityTest]
        public IEnumerator HorizontalWheelCannotMoveTheAutomaticCamera()
        {
            Vector2 before = _scroll.content.anchoredPosition;
            var pointer = new PointerEventData(EventSystem.current) { scrollDelta = Vector2.left * 3f };
            ExecuteEvents.Execute(_scroll.gameObject, pointer, ExecuteEvents.scrollHandler);
            yield return null;
            float browsed = _scroll.content.anchoredPosition.x;
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.That(_scroll.content.anchoredPosition.x, Is.EqualTo(browsed).Within(0.1f));
            Assert.That(Vector2.Distance(before, _scroll.content.anchoredPosition), Is.LessThan(.1f));
        }

        [UnityTest]
        public IEnumerator ADisabledScrollViewCannotBeMovedByLingeringCameraEasing()
        {
            _camera.Focus(new Vector2(2400f, 4000f));
            _scroll.enabled = false;
            Vector2 before = _scroll.content.anchoredPosition;
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(Vector2.Distance(before, _scroll.content.anchoredPosition), Is.LessThan(0.1f),
                "A dialogue or collection modal must pause the entire camera.");
        }

        [UnityTest]
        public IEnumerator TravelStillFollowsTheAdventurerWhileManualScrollingIsLocked()
        {
            Vector2 before = _scroll.content.anchoredPosition;
            _scroll.enabled = false;
            _camera.Follow(new Vector2(2600f, 4200f), Vector2.up);
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.That(Vector2.Distance(before, _scroll.content.anchoredPosition), Is.GreaterThan(500f));
        }

        [UnityTest]
        public IEnumerator ModalPauseFreezesPositionAndZoomEvenIfAFollowRequestArrives()
        {
            _camera.FocusPair(new Vector2(1200, 2000), new Vector2(2200, 3200));
            _camera.SetPaused(true);
            Vector2 before = _scroll.content.anchoredPosition;
            float scale = _scroll.content.localScale.x;
            _camera.FollowPair(new Vector2(2500, 4000), new Vector2(2800, 4500));
            yield return new WaitForSecondsRealtime(.4f);
            Assert.That(Vector2.Distance(before, _scroll.content.anchoredPosition), Is.LessThan(.01f));
            Assert.That(_scroll.content.localScale.x, Is.EqualTo(scale));
        }

        [UnityTest]
        public IEnumerator ClosingAModalResumesTheInterruptedAutomaticFraming()
        {
            _camera.Focus(new Vector2(2400, 4300));
            _camera.SetPaused(true);
            Vector2 paused = _scroll.content.anchoredPosition;
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(Vector2.Distance(paused, _scroll.content.anchoredPosition), Is.LessThan(.01f));
            _camera.SetPaused(false);
            yield return new WaitForSecondsRealtime(.7f);
            Assert.That(Vector2.Distance(paused, _scroll.content.anchoredPosition), Is.GreaterThan(500f));
        }

        [UnityTest]
        public IEnumerator CurvedTravelKeepsAvatarAndDestinationInThePortraitSafeRegion()
        {
            Vector2 start = new Vector2(900, 1800), destination = new Vector2(1600, 2800);
            _camera.FocusPair(start, destination, true);
            float elapsed = 0f;
            while (elapsed < 1.2f)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / 1.2f);
                Vector2 player = Vector2.Lerp(start, destination, t) + Vector2.left * (Mathf.Sin(t * Mathf.PI) * 180f);
                _camera.FollowPair(player, destination);
                yield return new WaitForEndOfFrame();
                foreach (Vector2 point in new[] {player, destination})
                {
                    Vector2 visible = _scroll.content.anchoredPosition + point * _scroll.content.localScale.x;
                    Assert.That(visible.x, Is.InRange(45f, 1035f));
                    Assert.That(visible.y, Is.InRange(300f, 1630f));
                }
            }
        }
    }
}
