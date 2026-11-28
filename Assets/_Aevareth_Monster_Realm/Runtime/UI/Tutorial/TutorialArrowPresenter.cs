using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>
    /// One reusable Wayfarer guidance arrow. It follows the live RectTransform of the highlighted control (any canvas
    /// render mode, scaler or safe area), never blocks input, and falls back to a stable indicator under Reduced Motion / Flash.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TutorialArrowPresenter : MonoBehaviour
    {
        [SerializeField] private RectTransform _root;
        [SerializeField] private RectTransform _anchor;
        [SerializeField] private RectTransform _arrow;
        [SerializeField] private Graphic _glow;
        [SerializeField] private CanvasGroup _group;
        [Header("Placement (canvas units)")]
        [SerializeField, Min(0)] private float _gap = 18f;
        [SerializeField, Min(0)] private float _edgeMargin = 24f;
        [Header("Motion")]
        [SerializeField, Min(0)] private float _bobAmplitude = 16f;
        [SerializeField, Min(.2f)] private float _bobSeconds = 1.1f;
        [SerializeField, Min(.4f)] private float _blinkSeconds = 1f;
        [SerializeField, Range(0f, 1f)] private float _blinkLow = .55f;
        [SerializeField, Min(0)] private float _fadeSeconds = .2f;

        private RectTransform _target;
        private float _visibility;
        private float _clock;
        private bool _wanted;
        private bool _preferFromLeft;
        private bool _wasShown;
        private readonly Vector3[] _corners = new Vector3[4];

        public bool IsShowing => _wanted;
        public RectTransform Target => _target;
        /// <summary>The arrow is currently pointing from below the target.</summary>
        public bool PointsUp { get; private set; }
        public bool PointsRight { get; private set; }
        public float Visibility => _visibility;

        private void Awake()
        {
            if (_root == null) _root = transform as RectTransform;
            SetBlocking();
            if (!_wanted) SetVisible(0f);
        }

        /// <summary>Starts highlighting the target. Re-showing the same target keeps its animation phase.</summary>
        public void Show(RectTransform target) => Show(target, false);

        public void Show(RectTransform target, bool preferFromLeft)
        {
            if (target == null) { Hide(); return; }
            bool changed = _target != target || _preferFromLeft != preferFromLeft || !_wanted;
            _target = target;
            _preferFromLeft = preferFromLeft;
            _wanted = true;
            if (changed)
            {
                if (!gameObject.activeSelf) gameObject.SetActive(true);
                _clock = 0f;
                if (!_wasShown) { _visibility = 0f; AevarethUiRuntime.PlayCue("sfx_tutorial_arrow"); }
                Place();
            }
            _wasShown = true;
        }

        public void Hide()
        {
            _wanted = false;
            _wasShown = false;
            _target = null;
            if (!isActiveAndEnabled) { SetVisible(0f); return; }
            if (_visibility <= 0f) gameObject.SetActive(false);
        }

        private void OnEnable() => SetBlocking();

        private void SetBlocking()
        {
            // The arrow is decoration: it must never intercept pointers, focus or navigation.
            if (_group != null) { _group.blocksRaycasts = false; _group.interactable = false; }
            foreach (var graphic in GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        }

        private void LateUpdate()
        {
            if (_target == null || !_target.gameObject.activeInHierarchy) _wanted = false;
            bool reducedMotion = AevarethUiPreferences.ReducedMotion;
            bool reducedFlash = AevarethUiPreferences.ReducedFlash;
            float dt = Time.unscaledDeltaTime;
            float goal = _wanted ? 1f : 0f;
            _visibility = reducedMotion || _fadeSeconds <= 0f ? goal : Mathf.MoveTowards(_visibility, goal, dt / _fadeSeconds);
            if (!_wanted && _visibility <= 0f) { SetVisible(0f); gameObject.SetActive(false); return; }
            _clock += dt;
            Place();

            // Reduced Motion removes the bob and glow pulse; Reduced Flash removes opacity blinking. Either way the
            // arrow stays fully visible rather than disappearing.
            float bob = reducedMotion ? 0f : Mathf.Sin(_clock * Mathf.PI * 2f / _bobSeconds) * _bobAmplitude;
            float blink = reducedMotion || reducedFlash ? 1f :
                Mathf.Lerp(_blinkLow, 1f, .5f + .5f * Mathf.Cos(_clock * Mathf.PI * 2f / _blinkSeconds));
            if (_arrow != null)
                _arrow.anchoredPosition = new Vector2(0f, bob);
            if (_glow != null)
            {
                float pulse = reducedMotion ? 1f : 1f + .06f * Mathf.Sin(_clock * Mathf.PI * 2f / _blinkSeconds);
                _glow.rectTransform.localScale = Vector3.one * pulse;
            }
            SetVisible(_visibility, blink);
        }

        private void SetVisible(float visibility, float blink = 1f)
        {
            if (_group != null) _group.alpha = Mathf.SmoothStep(0f, 1f, visibility) * blink;
            if (_anchor != null && !AevarethUiPreferences.ReducedMotion)
                _anchor.localScale = Vector3.one * Mathf.Lerp(.85f, 1f, Mathf.SmoothStep(0f, 1f, visibility));
            else if (_anchor != null) _anchor.localScale = Vector3.one;
        }

        /// <summary>Converts the target's live corners into this canvas's space and positions the arrow beside it.</summary>
        private void Place()
        {
            if (_target == null || _root == null || _anchor == null) return;
            var targetCanvas = _target.GetComponentInParent<Canvas>();
            if (targetCanvas != null) targetCanvas = targetCanvas.rootCanvas;
            Camera targetCamera = CameraFor(targetCanvas);
            var rootCanvas = _root.GetComponentInParent<Canvas>();
            if (rootCanvas != null) rootCanvas = rootCanvas.rootCanvas;
            Camera localCamera = CameraFor(rootCanvas);

            _target.GetWorldCorners(_corners);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(targetCamera, _corners[i]);
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, localCamera, out var local)) return;
                min = Vector2.Min(min, local); max = Vector2.Max(max, local);
            }

            Rect safe = SafeRect(rootCanvas, localCamera);
            Vector2 size = _anchor.rect.size * _anchor.localScale.y;
            float half = size.x * .5f;
            float gap = _gap + _bobAmplitude;
            PointsRight = _preferFromLeft && min.x - gap - size.y >= safe.xMin + _edgeMargin;
            PointsUp = false;
            float rotation = 90f;
            Vector2 tip;
            if (PointsRight)
            {
                float y = Mathf.Clamp((min.y + max.y) * .5f, safe.yMin + _edgeMargin + half, safe.yMax - _edgeMargin - half);
                tip = new Vector2(min.x - gap, y);
            }
            else
            {
                float x = Mathf.Clamp((min.x + max.x) * .5f, safe.xMin + _edgeMargin + half, safe.xMax - _edgeMargin - half);
                float above = max.y + _gap + size.y + _bobAmplitude;
                PointsUp = above > safe.yMax - _edgeMargin;
                rotation = PointsUp ? 180f : 0f;
                tip = new Vector2(x, PointsUp ? min.y - gap : max.y + gap);
            }

            _anchor.anchorMin = _anchor.anchorMax = _root.pivot;
            // The authored arrow points down. Rotate around the tip so it always stays beside the control.
            _anchor.pivot = new Vector2(.5f, 0f);
            _anchor.localRotation = Quaternion.Euler(0f, 0f, rotation);
            _anchor.anchoredPosition = tip;
        }

        private Rect SafeRect(Canvas canvas, Camera camera)
        {
            // Same display/safe-area source as every other presenter (also correct for camera preview render targets).
            PortraitResponsiveLayout.GetDisplayBounds(canvas, out Vector2 display, out Rect screenSafe);
            if (screenSafe.width < 1f || screenSafe.height < 1f) screenSafe = new Rect(0, 0, display.x, display.y);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screenSafe.min, camera, out var lo);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screenSafe.max, camera, out var hi);
            return Rect.MinMaxRect(Mathf.Min(lo.x, hi.x), Mathf.Min(lo.y, hi.y), Mathf.Max(lo.x, hi.x), Mathf.Max(lo.y, hi.y));
        }

        private static Camera CameraFor(Canvas canvas)
        {
            if (canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay) return null;
            return canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
        }
    }
}
