using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>
    /// The passage transition overlay (authored as <c>Resources/Aevareth/UI/PortalTransition</c>): a vortex blooms over the old course from
    /// the portal, waits while the destination loads, then unwinds from the arrival point to reveal it. Reduced motion cross-fades instead.
    /// </summary>
    public sealed class PortalTransitionPresenter : MonoBehaviour
    {
        private const string ResourcePath = "Aevareth/UI/PortalTransition";
        private enum Phase { Closing, Covered, Opening }

        [SerializeField] private PortalVortexGraphic _vortex;
        [SerializeField] private CanvasGroup _fade;
        [SerializeField, Min(.1f)] private float _closeSeconds = .55f, _openSeconds = .75f, _reducedSeconds = .2f;
        [Tooltip("Safety net: if nobody reveals the destination within this time the overlay opens by itself.")]
        [SerializeField, Min(1f)] private float _maxCoveredSeconds = 20f;
        [SerializeField, Min(0f)] private float _spinTurns = 1.2f, _coveredTurnsPerSecond = .25f;

        private static PortalTransitionPresenter _current;
        private Phase _phase;
        private float _elapsed, _spin, _time, _openSecondsActive;
        private Vector2 _closeCenter, _openCenter;
        private Color _element;
        private bool _reduced, _steady, _openRequested;

        public static bool IsShowing => _current != null;

        /// <summary>True once the veil fully covers the screen: the old course can be swapped out without being seen.</summary>
        public bool IsCovered => _phase != Phase.Closing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _current = null;

        /// <summary>Starts closing over the screen from <paramref name="screenPoint"/> (display pixels). Returns null if the overlay is not authored.</summary>
        public static PortalTransitionPresenter Begin(MapElement element, Vector2 screenPoint)
        {
            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab == null) return null;
            if (_current != null) _current.Dismiss();
            var instance = Instantiate(prefab).GetComponent<PortalTransitionPresenter>();
            if (instance == null || instance._vortex == null || instance._fade == null)
            {
                if (instance != null) Destroy(instance.gameObject);
                return null;
            }
            _current = instance;
            instance._element = MapElementGraphic.ElementColor(element);
            instance._reduced = AevarethUiPreferences.ReducedMotion;
            instance._steady = AevarethUiPreferences.ReducedFlash;
            instance._closeCenter = instance.ToLocal(screenPoint);
            instance._fade.alpha = instance._reduced ? 0f : 1f;
            instance.Draw(true, 0f, 0f, 1f, 1f, instance._closeCenter);
            return instance;
        }

        /// <summary>Starts revealing the destination from <paramref name="screenPoint"/>. Call once <see cref="IsCovered"/>.</summary>
        public void Open(Vector2 screenPoint) => Open(ToLocal(screenPoint), _openSeconds);

        /// <summary>The journey did not continue: recede from where the portal was, quickly.</summary>
        public void Cancel() => Open(_closeCenter, _openSeconds * .5f);

        /// <summary>Removes the overlay at once (the screen is going away).</summary>
        public void Dismiss()
        {
            if (_current == this) _current = null;
            Destroy(gameObject);
        }

        private void Open(Vector2 localPoint, float seconds)
        {
            if (_openRequested) return;
            _openRequested = true;
            _openCenter = localPoint;
            _openSecondsActive = seconds;
        }

        /// <summary>One deterministic frame for camera captures and tests; stops the live animation.</summary>
        public void ShowPreview(bool closing, float progress, Vector2 localCenter)
        {
            enabled = false;
            _time = 1.7f + progress * 3f;
            _closeCenter = _openCenter = localCenter;
            _element = _element == default ? Color.white : _element;
            _spin = closing ? progress * _spinTurns * Mathf.PI * 2f : (1f - progress * .8f) * _spinTurns * Mathf.PI * 2f;
            Draw(closing, progress, _spin, closing ? 1f : Mathf.Lerp(1f, .35f, progress), closing ? 1f : 1f - Mathf.SmoothStep(.55f, 1f, progress), localCenter);
        }

        public void SetElement(Color element) => _element = element;

        private Vector2 ToLocal(Vector2 screenPoint)
        {
            var canvas = _vortex.canvas;
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)_vortex.transform, screenPoint, camera, out Vector2 local)
                ? local : Vector2.zero;
        }

        private void OnDestroy()
        {
            if (_current == this) _current = null;
        }

        private void Update()
        {
            float delta = Mathf.Min(Time.unscaledDeltaTime, .05f);
            _time += delta;
            _elapsed += delta;
            if (_phase == Phase.Closing)
            {
                float t = Mathf.Clamp01(_elapsed / (_reduced ? _reducedSeconds : _closeSeconds));
                if (_reduced) { _fade.alpha = Mathf.SmoothStep(0f, 1f, t); Draw(true, 1f, 0f, .15f, 0f, _closeCenter); }
                else { _spin = t * _spinTurns * Mathf.PI * 2f; Draw(true, t, _spin, 1f, 1f, _closeCenter); }
                if (t < 1f) return;
                _phase = Phase.Covered;
                _elapsed = 0f;
                return;
            }
            if (_phase == Phase.Covered)
            {
                _spin += delta * _coveredTurnsPerSecond * Mathf.PI * 2f;
                Draw(true, 1f, _spin, _reduced ? .15f : 1f, _reduced ? 0f : 1f, _closeCenter);
                if (!_openRequested && _elapsed > _maxCoveredSeconds) Open(_closeCenter, _openSeconds);
                if (!_openRequested) return;
                _phase = Phase.Opening;
                _elapsed = 0f;
                // The cover no longer needs to stop touches: the player may act as soon as the world shows.
                _vortex.raycastTarget = false;
                _fade.blocksRaycasts = false;
                return;
            }
            float open = Mathf.Clamp01(_elapsed / Mathf.Max(.05f, _reduced ? _reducedSeconds : _openSecondsActive));
            if (_reduced) { _fade.alpha = 1f - Mathf.SmoothStep(0f, 1f, open); Draw(true, 1f, 0f, .15f, 0f, _openCenter); }
            else
            {
                Vector2 center = Vector2.Lerp(_closeCenter, _openCenter, Mathf.SmoothStep(0f, 1f, open / .45f));
                Draw(false, open, _spin - open * _spinTurns * Mathf.PI * 2f * .8f, Mathf.Lerp(1f, .35f, open),
                    1f - Mathf.SmoothStep(.55f, 1f, open), center);
            }
            if (open >= 1f) Dismiss();
        }

        private void Draw(bool veilInside, float extent, float spin, float glow, float sparkle, Vector2 center) =>
            _vortex.SetFrame(new PortalVortexGraphic.Frame
            {
                VeilInside = veilInside, Extent = extent, Spin = spin, Glow = glow, Sparkle = sparkle, Time = _time,
                Center = center, Element = _element, Steady = _steady
            });
    }
}
