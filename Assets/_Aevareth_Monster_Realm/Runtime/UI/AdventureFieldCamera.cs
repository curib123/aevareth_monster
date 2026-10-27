using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Game-controlled portrait framing over the native exploration terrain.</summary>
    public sealed class AdventureFieldCamera : MonoBehaviour
    {
        [SerializeField] private ScrollRect _scroll;
        [SerializeField, Min(0.01f)] private float _easeTime = 0.24f;
        [SerializeField, Range(1.2f, 1.65f)] private float _guidedZoom = 1.32f;
        [SerializeField, Min(0f)] private float _guidedLookAhead = 100f;
        private Vector2 _target, _velocity;
        private float _targetScale = 1f, _scaleVelocity;
        private bool _following, _travelFollow, _guidedFollow, _paused;
        private Rect _safeArea;
        private Vector2 _player, _destination;

        public void Configure(ScrollRect scroll) { _scroll = scroll; LockManualInput(); }
        private void OnEnable() => LockManualInput();
        private void LockManualInput()
        {
            if (_scroll == null) return;
            _scroll.horizontal = _scroll.vertical = _scroll.inertia = false;
            _scroll.scrollSensitivity = 0f;
            _scroll.StopMovement();
        }
        public void SetSafeArea(Rect area) => _safeArea = area;
        public void SetPaused(bool paused)
        {
            _paused = paused;
            if (!paused) return;
            _velocity = Vector2.zero;
            _scaleVelocity = 0f;
            if (_scroll != null) _scroll.StopMovement();
        }
        // Single-point focus remains available for editor terrain previews.
        public void Focus(Vector2 worldPoint, bool immediate = false) => RecenterPair(worldPoint, worldPoint, immediate);
        public void RecenterPair(Vector2 player,Vector2 destination,bool immediate=true)
        {_travelFollow=false;_guidedFollow=false;Frame(player,destination,immediate,false,true);}
        public void FocusPair(Vector2 player, Vector2 destination, bool immediate = false)
        {
            _travelFollow = false;
            _guidedFollow = false;
            Frame(player, destination, immediate, false);
        }
        public void FollowPair(Vector2 player, Vector2 destination)
        {
            _guidedFollow = false;
            Frame(player, destination, false, true);
            _travelFollow = true;
        }
        public void Follow(Vector2 worldPoint, Vector2 direction) =>
            FollowPair(worldPoint, worldPoint + direction.normalized * 175f);

        // Keep the adventurer readable instead of zooming out to frame distant branches.
        // The GO NEXT action remains available when the next node is outside this view.
        public void FocusGuided(Vector2 player, Vector2 destination, bool immediate = false)
        {
            _travelFollow = false;
            _guidedFollow = true;
            FrameGuided(player, destination, immediate);
        }

        public void FollowGuided(Vector2 player, Vector2 destination)
        {
            _travelFollow = true;
            _guidedFollow = true;
            FrameGuided(player, destination, false);
        }

        private void FrameGuided(Vector2 player, Vector2 destination, bool immediate)
        {
            if (_paused || _scroll == null || _scroll.content == null || _scroll.viewport == null) return;
            LockManualInput();
            _player = player;
            _destination = destination;
            RectTransform content = _scroll.content;
            Vector2 viewport = _scroll.viewport.rect.size;
            Rect safe = SafeArea(viewport);
            _targetScale = Mathf.Clamp(_guidedZoom, 1.2f, 1.65f);
            Vector2 lookAhead = Vector2.ClampMagnitude((destination - player) * 0.18f, _guidedLookAhead);
            Vector2 aim = player + lookAhead;
            Vector2 position = safe.center - aim * _targetScale;
            // Center on the avatar; do not shrink to fit every branch or far destination.
            Vector2 lower = player - new Vector2(65f, 95f);
            Vector2 upper = player + new Vector2(65f, 145f);
            _target = Fit(position, lower, upper, _targetScale, safe, viewport, content.rect.size);
            Vector2 covered = new Vector2(Mathf.Clamp(_target.x, Mathf.Min(0f,viewport.x-content.rect.width*_targetScale),0f),
                Mathf.Clamp(_target.y,Mathf.Min(0f,viewport.y-content.rect.height*_targetScale),0f));
            // Prefer painted terrain at a boundary whenever the avatar's readable bounds
            // still fit. This changes the eased target, never snapping a moving camera.
            if (covered.x+lower.x*_targetScale>=safe.xMin && covered.x+upper.x*_targetScale<=safe.xMax) _target.x=covered.x;
            if (covered.y+lower.y*_targetScale>=safe.yMin && covered.y+upper.y*_targetScale<=safe.yMax) _target.y=covered.y;
            _following = !immediate;
            if (!immediate) return;
            content.localScale = Vector3.one * _targetScale;
            content.anchoredPosition = _target;
            _velocity = Vector2.zero;
            _scaleVelocity = 0f;
        }
        private Rect SafeArea(Vector2 viewport) => _safeArea.width > 0f && _safeArea.height > 0f ? _safeArea :
            new Rect(45f, 300f, Mathf.Max(1f, viewport.x - 90f), Mathf.Max(1f, viewport.y - 590f));
        private void Frame(Vector2 player, Vector2 destination, bool immediate, bool keepZoom, bool center=false)
        {
            if (_paused || _scroll == null || _scroll.content == null || _scroll.viewport == null) return;
            LockManualInput();
            _player = player;
            _destination = destination;
            RectTransform content = _scroll.content;
            Vector2 viewport = _scroll.viewport.rect.size;
            Rect safe = SafeArea(viewport);
            // Reserve room for the grounded avatar, landing and short caption as well as their centers.
            Vector2 lower = Vector2.Min(player, destination) - new Vector2(90f, 100f);
            Vector2 upper = Vector2.Max(player, destination) + new Vector2(90f, 160f);
            Vector2 span = upper - lower;
            float scale = Mathf.Min(1f, safe.width / Mathf.Max(1f, span.x), safe.height / Mathf.Max(1f, span.y));
            // Do not pump the zoom as the remaining walking distance gets shorter.
            _targetScale = keepZoom ? Mathf.Min(_targetScale, scale) : scale;
            Vector2 position = content.anchoredPosition + player * (content.localScale.x - _targetScale);
            if(center)position=safe.center-(lower+upper)*(.5f*_targetScale);
            _target = Fit(position, lower, upper, _targetScale, safe, viewport, content.rect.size);
            _following = !immediate;
            if (!immediate) return;
            content.localScale = Vector3.one * _targetScale;
            content.anchoredPosition = _target;
            _velocity = Vector2.zero; _scaleVelocity = 0f;
        }
        private static Vector2 Fit(Vector2 position, Vector2 lower, Vector2 upper, float scale,
            Rect safe, Vector2 viewport, Vector2 content)
        {
            // The interval leaves the camera untouched while both subjects remain comfortably in view.
            Vector2 min = safe.min - lower * scale;
            Vector2 max = safe.max - upper * scale;
            position.x = Mathf.Clamp(position.x, Mathf.Min(min.x, max.x), Mathf.Max(min.x, max.x));
            position.y = Mathf.Clamp(position.y, Mathf.Min(min.y, max.y), Mathf.Max(min.y, max.y));
            // Edge locations still need their avatar/caption inside the unobscured view.
            // Bound the gutter just as on the vertical axis; a hard terrain-edge clamp
            // otherwise overrides the fitted pair and clips newly authored branches.
            return new Vector2(Mathf.Clamp(position.x,
                    Mathf.Min(0f, viewport.x - content.x * scale) - (viewport.x - safe.xMax + 90f), safe.xMin + 90f),
                Mathf.Clamp(position.y, Mathf.Min(0f, viewport.y - content.y * scale) - (viewport.y - safe.yMax + 160f), safe.yMin + 100f));
        }
        private void LateUpdate()
        {
            if (!_following || _paused || _scroll == null || _scroll.content == null) return;
            if (!_scroll.isActiveAndEnabled && !_travelFollow) { _following = false; return; }
            _scroll.StopMovement();
            RectTransform content = _scroll.content;
            float scale = Mathf.SmoothDamp(content.localScale.x, _targetScale, ref _scaleVelocity,
                _easeTime, Mathf.Infinity, Time.unscaledDeltaTime);
            Vector2 position = Vector2.SmoothDamp(content.anchoredPosition, _target,
                ref _velocity, _easeTime, Mathf.Infinity, Time.unscaledDeltaTime);
            // Keep the avatar inside the unobscured view even during a long curved walk.
            if (_travelFollow && !_guidedFollow)
            {
                Rect safe=SafeArea(_scroll.viewport.rect.size);
                Vector2 lower=Vector2.Min(_player,_destination)-new Vector2(90f,100f);
                Vector2 upper=Vector2.Max(_player,_destination)+new Vector2(90f,160f);
                Vector2 span=upper-lower;
                // Zoom easing may lag a widening curve. Keep both subjects in the usable
                // region now; ease the return to a closer view after arrival.
                scale=Mathf.Min(scale,safe.width/Mathf.Max(1f,span.x),safe.height/Mathf.Max(1f,span.y));
                position=Fit(position,lower,upper,scale,safe,_scroll.viewport.rect.size,content.rect.size);
            }
            else if (_guidedFollow)
            {
                // Easing may lag a fast curve or a resumed frame. Constrain only the
                // avatar's readable bounds; a distant destination must never reduce zoom.
                position = Fit(position, _player - new Vector2(65f, 95f), _player + new Vector2(65f, 145f),
                    scale, SafeArea(_scroll.viewport.rect.size), _scroll.viewport.rect.size, content.rect.size);
            }
            content.localScale = Vector3.one * scale;
            content.anchoredPosition = position;
            if ((position - _target).sqrMagnitude < 0.01f && Mathf.Abs(scale - _targetScale) < 0.0001f)
            {
                content.localScale = Vector3.one * _targetScale;
                content.anchoredPosition = _target;
                _following = false;
                _velocity = Vector2.zero; _scaleVelocity = 0f;
            }
        }
        private void OnDisable()
        {
            // A temporary view disable pauses framing; its saved target resumes on enable.
            _velocity = Vector2.zero; _scaleVelocity = 0f;
            if (_scroll != null) _scroll.StopMovement();
        }
    }
}
