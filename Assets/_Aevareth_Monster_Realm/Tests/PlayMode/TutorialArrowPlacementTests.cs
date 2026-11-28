using System.Collections;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    /// <summary>The reusable arrow follows a live RectTransform through different canvases, scalers and edges.</summary>
    public sealed class TutorialArrowPlacementTests
    {
        private const string ArrowPrefab = "Assets/_Aevareth_Monster_Realm/Prefabs/Tutorial/TutorialWayfarerArrow.prefab";
        private readonly System.Collections.Generic.List<GameObject> _roots = new System.Collections.Generic.List<GameObject>();
        private bool _hadMotion, _hadFlash;

        [SetUp] public void SetUp()
        {
            _hadMotion = AevarethUiPreferences.ReducedMotion; _hadFlash = AevarethUiPreferences.ReducedFlash;
            AevarethUiPreferences.ReducedMotion = false; AevarethUiPreferences.ReducedFlash = false;
        }

        [TearDown] public void TearDown()
        {
            AevarethUiPreferences.ReducedMotion = _hadMotion; AevarethUiPreferences.ReducedFlash = _hadFlash;
            foreach (var root in _roots) if (root != null) Object.Destroy(root);
            _roots.Clear();
        }

        private Canvas NewCanvas(string name, RenderMode mode, Vector2 reference, out Camera camera)
        {
            camera = null;
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _roots.Add(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = mode;
            if (mode != RenderMode.ScreenSpaceOverlay)
            {
                var cameraObject = new GameObject(name + " Camera", typeof(Camera));
                _roots.Add(cameraObject);
                camera = cameraObject.GetComponent<Camera>();
                camera.orthographic = true; camera.clearFlags = CameraClearFlags.SolidColor;
                canvas.worldCamera = camera; canvas.planeDistance = 100f;
            }
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = reference; scaler.matchWidthOrHeight = .5f;
            return canvas;
        }

        private static RectTransform NewTarget(Canvas canvas, Vector2 anchor, Vector2 size)
        {
            var go = new GameObject("Target", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvas.transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = anchor; rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = size; rect.anchoredPosition = Vector2.zero;
            return rect;
        }

        private static Rect Screen(RectTransform rect)
        {
            var canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            var a = (Vector2)RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            var b = (Vector2)RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

#if UNITY_EDITOR
        private TutorialArrowPresenter NewArrow(Canvas canvas)
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(ArrowPrefab);
            Assert.That(prefab, Is.Not.Null);
            var instance = Object.Instantiate(prefab, canvas.transform, false);
            return instance.GetComponent<TutorialArrowPresenter>();
        }

        private static IEnumerator Settle(TutorialArrowPresenter arrow)
        {
            // Batch frames are sub-millisecond, so wait in real time for the fade to finish.
            float deadline = Time.realtimeSinceStartup + 3f;
            while (arrow.Visibility < .99f && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        private static IEnumerator WaitUntilInactive(TutorialArrowPresenter arrow)
        {
            float deadline = Time.realtimeSinceStartup + 3f;
            while (arrow.gameObject.activeSelf && Time.realtimeSinceStartup < deadline) yield return null;
        }

        private static void AssertBeside(TutorialArrowPresenter arrow, RectTransform target, string label)
        {
            Rect screen = new Rect(0, 0, UnityEngine.Screen.width, UnityEngine.Screen.height);
            Rect arrowRect = Screen((RectTransform)arrow.transform.Find("Anchor")), targetRect = Screen(target);
            bool clear = arrow.PointsRight ? arrowRect.xMax <= targetRect.xMin + 2f :
                arrowRect.yMin >= targetRect.yMax - 2f || arrowRect.yMax <= targetRect.yMin + 2f;
            Assert.That(clear, Is.True, label + ": never covers the control. arrow=" + arrowRect + " target=" + targetRect);
            Assert.That(arrowRect.xMin >= screen.xMin - 2f && arrowRect.xMax <= screen.xMax + 2f, Is.True, label + ": stays within the screen width. arrow=" + arrowRect);
            Assert.That(arrowRect.yMin >= screen.yMin - 2f && arrowRect.yMax <= screen.yMax + 2f, Is.True, label + ": stays within the screen height. arrow=" + arrowRect);
        }

        [UnityTest] public IEnumerator ArrowTracksTargetsAcrossCanvasModesScalersAndScreenEdges()
        {
            var modes = new[] { RenderMode.ScreenSpaceOverlay, RenderMode.ScreenSpaceCamera };
            var references = new[] { new Vector2(1080, 1920), new Vector2(720, 1280), new Vector2(1440, 3200) };
            var anchors = new[] { new Vector2(.5f, .5f), new Vector2(.5f, .96f), new Vector2(.08f, .5f), new Vector2(.94f, .35f), new Vector2(.5f, .06f) };
            foreach (var mode in modes)
                foreach (var reference in references)
                {
                    var canvas = NewCanvas("Canvas " + mode + " " + reference, mode, reference, out _);
                    var arrow = NewArrow(canvas);
                    foreach (var anchor in anchors)
                    {
                        var target = NewTarget(canvas, anchor, new Vector2(reference.x * .22f, reference.y * .05f));
                        arrow.Show(target);
                        yield return Settle(arrow);
                        string label = mode + " " + reference + " anchor " + anchor;
                        AssertBeside(arrow, target, label);
                        Rect t = Screen(target), a = Screen((RectTransform)arrow.transform.Find("Anchor"));
                        if (anchor.x > .2f && anchor.x < .8f)
                            Assert.That(Mathf.Abs(a.center.x - t.center.x), Is.LessThan(t.width * .5f + 4f), label + ": horizontally centred on the control");
                        if (anchor.y > .9f) Assert.That(arrow.PointsUp, Is.True, label + ": flips below a control at the top edge");
                        if (anchor.y < .6f) Assert.That(arrow.PointsUp, Is.False, label + ": points down onto lower controls");
                        Object.Destroy(target.gameObject);
                    }
                }
        }

        [UnityTest] public IEnumerator ArrowCanPreferFromLeftAndFallBackAboveNearTheLeftEdge()
        {
            var canvas = NewCanvas("Arrow Preference", RenderMode.ScreenSpaceOverlay, new Vector2(1080, 1920), out _);
            var arrow = NewArrow(canvas);
            var target = NewTarget(canvas, new Vector2(.75f, .5f), new Vector2(100f, 80f));
            arrow.Show(target, preferFromLeft: true);
            yield return Settle(arrow);
            Assert.That(arrow.PointsRight, Is.True);
            AssertBeside(arrow, target, "Preferred placement to the left of the button");
            Assert.That(((RectTransform)arrow.transform.Find("Anchor")).localEulerAngles.z, Is.EqualTo(90f).Within(.1f));

            target.anchorMin = target.anchorMax = new Vector2(.08f, .5f);
            yield return null;
            yield return null;
            Assert.That(arrow.PointsRight, Is.False);
            Assert.That(arrow.PointsUp, Is.False);
            AssertBeside(arrow, target, "Vertical fallback beside the left edge");
        }

        [UnityTest] public IEnumerator ArrowFollowsAMovingTargetAndAnotherCanvasScale()
        {
            var home = NewCanvas("Home", RenderMode.ScreenSpaceCamera, new Vector2(1080, 1920), out _);
            var arrow = NewArrow(home);
            // A modal on a different canvas with a different scaler: the arrow converts through screen space.
            var modal = NewCanvas("Modal", RenderMode.ScreenSpaceOverlay, new Vector2(720, 1280), out _);
            var target = NewTarget(modal, new Vector2(.3f, .5f), new Vector2(200, 80));
            arrow.Show(target);
            yield return Settle(arrow);
            AssertBeside(arrow, target, "other canvas");
            float before = Screen((RectTransform)arrow.transform.Find("Anchor")).center.x;
            target.anchorMin = target.anchorMax = new Vector2(.7f, .5f);
            yield return null; yield return null;
            float after = Screen((RectTransform)arrow.transform.Find("Anchor")).center.x;
            Assert.That(after, Is.GreaterThan(before + 20f), "A layout change moves the arrow with the control.");
            AssertBeside(arrow, target, "moved");
        }

        [UnityTest] public IEnumerator ArrowIsPassiveBlinksGentlyAndHonoursReducedMotionAndFlash()
        {
            var canvas = NewCanvas("Home", RenderMode.ScreenSpaceCamera, new Vector2(1080, 1920), out _);
            var arrow = NewArrow(canvas);
            var button = NewTarget(canvas, new Vector2(.5f, .4f), new Vector2(300, 100));
            arrow.Show(button);
            yield return Settle(arrow);
            var group = arrow.GetComponent<CanvasGroup>();
            Assert.That(group.blocksRaycasts, Is.False);
            Assert.That(arrow.GetComponentsInChildren<Graphic>(true), Has.None.Matches<Graphic>(graphic => graphic.raycastTarget));

            float low = 1f, high = 0f;
            for (float t = 0; t < 2.4f; t += Time.unscaledDeltaTime) { low = Mathf.Min(low, group.alpha); high = Mathf.Max(high, group.alpha); yield return null; }
            Assert.That(high - low, Is.InRange(.2f, .6f), "Soft blink, not a strobe. visibility=" + arrow.Visibility + " active=" + arrow.gameObject.activeSelf + "");
            Assert.That(high, Is.GreaterThan(.95f));

            // A blink completes within roughly a second: opacity cannot flip faster than that. Sampled every 50 ms.
            float lastAlpha = group.alpha; int sign = 0, reversals = 0;
            for (int sample = 0; sample < 60; sample++)
            {
                yield return new WaitForSecondsRealtime(.05f);
                int direction = group.alpha > lastAlpha + .004f ? 1 : group.alpha < lastAlpha - .004f ? -1 : 0;
                if (direction != 0 && sign != 0 && direction != sign) reversals++;
                if (direction != 0) sign = direction;
                lastAlpha = group.alpha;
            }
            Assert.That(reversals, Is.InRange(4, 8), "About one blink per second (two reversals each).");

            AevarethUiPreferences.ReducedFlash = true;
            yield return null; yield return null;
            low = 1f; high = 0f;
            for (float t = 0; t < 1.5f; t += Time.unscaledDeltaTime) { low = Mathf.Min(low, group.alpha); high = Mathf.Max(high, group.alpha); yield return null; }
            Assert.That(high - low, Is.LessThan(.01f), "Reduced Flash: opacity stays constant.");
            Assert.That(low, Is.GreaterThan(.95f));

            AevarethUiPreferences.ReducedFlash = false; AevarethUiPreferences.ReducedMotion = true;
            yield return null; yield return null;
            var arrowImage = arrow.transform.Find("Anchor/Arrow");
            Vector2 resting = ((RectTransform)arrowImage).anchoredPosition;
            yield return new WaitForSecondsRealtime(.6f);
            Assert.That(((RectTransform)arrowImage).anchoredPosition, Is.EqualTo(resting), "Reduced Motion: no bobbing.");
            Assert.That(group.alpha, Is.GreaterThan(.95f), "Reduced Motion: a stable, visible indicator.");
        }

        [UnityTest] public IEnumerator HidingFadesOutAndRetargetingKeepsOneArrow()
        {
            var canvas = NewCanvas("Home", RenderMode.ScreenSpaceCamera, new Vector2(1080, 1920), out _);
            var arrow = NewArrow(canvas);
            var a = NewTarget(canvas, new Vector2(.3f, .5f), new Vector2(200, 80));
            var b = NewTarget(canvas, new Vector2(.7f, .5f), new Vector2(200, 80));
            arrow.Show(a); yield return Settle(arrow);
            arrow.Show(b); yield return Settle(arrow);
            Assert.That(arrow.Target, Is.SameAs(b));
            Assert.That(Object.FindObjectsByType<TutorialArrowPresenter>(FindObjectsInactive.Include).Length, Is.EqualTo(1));
            arrow.Hide();
            yield return WaitUntilInactive(arrow);
            Assert.That(arrow.gameObject.activeSelf, Is.False, "The arrow disappears smoothly, then deactivates. visibility=" + arrow.Visibility + " showing=" + arrow.IsShowing + " enabled=" + arrow.enabled + " dt=" + Time.unscaledDeltaTime + " alpha=" + arrow.GetComponent<CanvasGroup>().alpha);
            Object.Destroy(b.gameObject); // a destroyed target must never leave a stranded arrow
            arrow.Show(a); yield return Settle(arrow); Object.Destroy(a.gameObject);
            yield return WaitUntilInactive(arrow);
            Assert.That(arrow.gameObject.activeSelf, Is.False);
        }
#endif
    }
}
