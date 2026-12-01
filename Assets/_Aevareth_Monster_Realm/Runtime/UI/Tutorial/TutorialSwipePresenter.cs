using System;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>
    /// Teaches a horizontal swipe. A fingertip lands on the start anchor, sweeps to the end anchor leaving a soft trail, lifts,
    /// and an arrow beyond the end shows the way. Like the Wayfarer arrow it is authored in a prefab with its own sorting, never
    /// blocks input and holds one still picture under Reduced Motion. Both anchors must share its canvas.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TutorialSwipePresenter : MonoBehaviour
    {
        /// <summary>One frame of the loop. Positions are shares of the swipe, from its start (0) to its end (1).</summary>
        public readonly struct Pose
        {
            public readonly float Travel, TouchAlpha, TouchScale, TrailFrom, TrailTo, TrailAlpha, HeadAlpha;

            public Pose(float travel, float touchAlpha, float touchScale, float trailFrom, float trailTo, float trailAlpha, float headAlpha)
            {
                Travel = travel; TouchAlpha = touchAlpha; TouchScale = touchScale;
                TrailFrom = trailFrom; TrailTo = trailTo; TrailAlpha = trailAlpha; HeadAlpha = headAlpha;
            }
        }

        [SerializeField] private RectTransform _root;
        [SerializeField, Tooltip("Whole guide, then the soft trail, the fingertip and the direction arrow.")] private CanvasGroup _group, _trail, _touch, _head;
        [Header("Motion (seconds)")]
        [SerializeField, Min(.05f)] private float _pressSeconds = .25f;
        [SerializeField, Min(.2f)] private float _swipeSeconds = .75f;
        [SerializeField, Min(.05f)] private float _releaseSeconds = .3f;
        [SerializeField, Min(0f)] private float _restSeconds = .7f;
        [SerializeField, Min(0f)] private float _fadeSeconds = .2f;
        [Header("Shape")]
        [SerializeField, Range(.1f, 1f), Tooltip("Trail length as a share of the swipe.")] private float _trailShare = .9f;
        [SerializeField, Min(0f), Tooltip("Canvas units from the end of the swipe to the tip of the arrow.")] private float _headReach = 240f;

        // Reduced Motion: one picture of a finished swipe, the fingertip at the end of its trail and the arrow beyond it.
        private static readonly Pose Still = new Pose(1f, 1f, 1f, 0f, 1f, .9f, 1f);

        private RectTransform _start, _end;
        private float _clock, _visibility;
        private bool _wanted, _wasShown;

        public bool IsShowing => _wanted;

        /// <summary>The loop at <paramref name="time"/> seconds: land, sweep, lift, rest. It repeats seamlessly.</summary>
        public static Pose Sample(float time, float press, float swipe, float release, float rest, float trailShare)
        {
            float cycle = press + swipe + release + rest;
            float t = cycle > 0f ? Mathf.Repeat(time, cycle) : 0f;
            // The arrow shows the way from the moment the finger lands, and firms up as the finger nears it.
            const float HeadAtLanding = .6f;
            if (t < press)
            {
                float land = AevarethMotion.EaseOutCubic(t / press);
                return new Pose(0f, land, Mathf.Lerp(.6f, 1f, land), 0f, 0f, 0f, land * HeadAtLanding);
            }
            t -= press;
            if (t < swipe)
            {
                float travel = Mathf.SmoothStep(0f, 1f, t / swipe);
                float trail = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .12f, travel));
                return new Pose(travel, 1f, 1f, Mathf.Max(0f, travel - trailShare), travel, trail, Mathf.Lerp(HeadAtLanding, 1f, travel));
            }
            t -= swipe;
            if (t < release)
            {
                float lift = AevarethMotion.EaseOutCubic(t / release);
                return new Pose(1f, 1f - lift, Mathf.Lerp(1f, 1.25f, lift), Mathf.Lerp(Mathf.Max(0f, 1f - trailShare), 1f, lift), 1f, 1f - lift, 1f);
            }
            t -= release;
            return new Pose(1f, 0f, 1f, 1f, 1f, 0f, 1f - Mathf.Clamp01(t / Mathf.Max(.0001f, rest * .4f)));
        }

        private void Awake()
        {
            Bind();
            if (!_wanted) _group.alpha = 0f;
        }

        /// <summary>Starts the demonstration. Showing the same swipe again keeps its phase.</summary>
        public void Show(RectTransform start, RectTransform end)
        {
            if (start == null || end == null) { Hide(); return; }
            bool changed = _start != start || _end != end || !_wanted;
            _start = start; _end = end; _wanted = true;
            if (changed)
            {
                if (!gameObject.activeSelf) gameObject.SetActive(true);
                Bind();
                _clock = 0f;
                if (!_wasShown) { _visibility = 0f; AevarethUiRuntime.PlayCue("sfx_tutorial_arrow"); }
                Apply();
            }
            _wasShown = true;
        }

        public void Hide()
        {
            _wanted = false;
            _wasShown = false;
            _start = _end = null;
            if (!isActiveAndEnabled) { if (_group != null) _group.alpha = 0f; return; }
            if (_visibility <= 0f) gameObject.SetActive(false);
        }

        /// <summary>Edit-mode camera previews: freezes the loop at <paramref name="seconds"/>.</summary>
        public void Preview(RectTransform start, RectTransform end, float seconds)
        {
            if (Application.isPlaying) throw new InvalidOperationException("Preview is edit-mode only.");
            _start = start; _end = end; _wanted = true; _visibility = 1f; _clock = seconds;
            gameObject.SetActive(true);
            Bind();
            Apply();
        }

        private void Bind()
        {
            if (_root == null) _root = transform as RectTransform;
            // The guide is decoration: it must never intercept pointers, focus or navigation.
            _group.blocksRaycasts = false; _group.interactable = false;
            foreach (var graphic in GetComponentsInChildren<UnityEngine.UI.Graphic>(true)) graphic.raycastTarget = false;
            foreach (var part in new[] { _trail, _touch, _head })
            {
                var rect = (RectTransform)part.transform;
                rect.anchorMin = rect.anchorMax = _root.pivot;
            }
        }

        private void LateUpdate()
        {
            if (_start == null || _end == null || !_start.gameObject.activeInHierarchy || !_end.gameObject.activeInHierarchy) _wanted = false;
            float dt = Time.unscaledDeltaTime, goal = _wanted ? 1f : 0f;
            _visibility = AevarethUiPreferences.ReducedMotion || _fadeSeconds <= 0f ? goal : Mathf.MoveTowards(_visibility, goal, dt / _fadeSeconds);
            if (!_wanted && _visibility <= 0f) { _group.alpha = 0f; gameObject.SetActive(false); return; }
            _clock += dt;
            Apply();
        }

        private void Apply()
        {
            if (_start == null || _end == null) return;
            Vector2 a = Local(_start), axis = Local(_end) - a;
            Vector2 direction = axis.sqrMagnitude > .0001f ? axis.normalized : Vector2.right;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            Pose pose = AevarethUiPreferences.ReducedMotion ? Still
                : Sample(_clock, _pressSeconds, _swipeSeconds, _releaseSeconds, _restSeconds, _trailShare);

            var touch = (RectTransform)_touch.transform;
            touch.anchoredPosition = a + axis * pose.Travel;
            touch.localScale = Vector3.one * pose.TouchScale;
            _touch.alpha = pose.TouchAlpha;

            // The trail is a glow whose far half is drawn (a filled image), centred on the fingertip so it is brightest there and
            // fades toward its tail, like a comet. Its width is twice the visible tail.
            Vector2 from = a + axis * pose.TrailFrom, to = a + axis * pose.TrailTo;
            var trail = (RectTransform)_trail.transform;
            trail.anchoredPosition = to;
            trail.localRotation = Quaternion.Euler(0f, 0f, angle);
            trail.sizeDelta = new Vector2(2f * Mathf.Max((to - from).magnitude, trail.sizeDelta.y * .5f), trail.sizeDelta.y);
            _trail.alpha = pose.TrailAlpha;

            var head = (RectTransform)_head.transform;
            head.anchoredPosition = a + axis + direction * _headReach;
            head.localRotation = Quaternion.Euler(0f, 0f, angle + 90f);   // the authored arrow points down, with its tip at the pivot
            _head.alpha = pose.HeadAlpha;

            _group.alpha = Mathf.SmoothStep(0f, 1f, _visibility);
        }

        private Vector2 Local(RectTransform target) => _root.InverseTransformPoint(target.TransformPoint(target.rect.center));
    }
}
