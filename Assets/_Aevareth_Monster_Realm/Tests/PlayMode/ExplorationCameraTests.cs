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
            viewportRect.sizeDelta = new Vector2(800f, 1000f);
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
        public IEnumerator WheelBrowsingRemainsWhereThePlayerScrolledAfterAutomaticFocus()
        {
            _camera.Focus(new Vector2(1700f, 3000f));
            Vector2 before = _scroll.content.anchoredPosition;
            var pointer = new PointerEventData(EventSystem.current) { scrollDelta = Vector2.down * 3f };
            ExecuteEvents.Execute(_scroll.gameObject, pointer, ExecuteEvents.scrollHandler);
            yield return null;
            Vector2 browsed = _scroll.content.anchoredPosition;
            Assert.That(Vector2.Distance(before, browsed), Is.GreaterThan(50f));
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.That(Vector2.Distance(browsed, _scroll.content.anchoredPosition), Is.LessThan(0.1f),
                "Camera easing must release the viewport when the player uses the wheel.");
        }

        [UnityTest]
        public IEnumerator HorizontalWheelBrowsingAlsoCancelsCameraFocus()
        {
            var pointer = new PointerEventData(EventSystem.current) { scrollDelta = Vector2.left * 3f };
            ExecuteEvents.Execute(_scroll.gameObject, pointer, ExecuteEvents.scrollHandler);
            yield return null;
            float browsed = _scroll.content.anchoredPosition.x;
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.That(_scroll.content.anchoredPosition.x, Is.EqualTo(browsed).Within(0.1f));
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
    }
}
