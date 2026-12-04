using System;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>
    /// Non-interactive, editor-authored quest guidance. The active journey objective is always read
    /// from WorldMapScreen; this component never mutates progress, moves the player or saves.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class PlatformerQuestGuide : MonoBehaviour
    {
        /// <summary>Where the small arrow points. Only the active objective decides it, never the player's heading.</summary>
        public enum Aim { Arrived, Right, Left, Up, Down }

        [Serializable]
        private sealed class AuthoredRoute
        {
            public string LocationId;
            // Order is physical travel order from the safe ground entrance to this location.
            // These are prefab-authored references; never create navigation anchors at runtime.
            public Transform[] Waypoints = Array.Empty<Transform>();
        }

        [Header("Physical route authoring (optional per location)")]
        [SerializeField] private AuthoredRoute[] _routes = Array.Empty<AuthoredRoute>();
        [SerializeField, Range(.5f, 2f)] private float _waypointReach = 1.15f;
        [SerializeField, Range(.2f, 1.5f)] private float _waypointVerticalTolerance = .75f;

        [Header("Author the art and layout in the course prefab")]
        [SerializeField] private RectTransform _direction;
        [SerializeField] private CanvasGroup _fade;
        [SerializeField] private Image _medallion;
        [SerializeField] private Image _arrow;
        [SerializeField] private Text _distance;
        [SerializeField] private Rigidbody2D _player;
        [Tooltip("Brightest opacity of the slow blink.")]
        [SerializeField, Range(0.1f, 1f)] private float _opacity = 0.95f;
        [Tooltip("How far the blink dips below the brightest opacity.")]
        [SerializeField, Range(0f, 0.9f)] private float _pulseAmount = .65f;
        [Tooltip("Blink speed in radians per second; 1.5 is one fade cycle every four seconds.")]
        [SerializeField, Min(.1f)] private float _blinkSpeed = 1.5f;
        [Tooltip("Direction the arrow sprite points when unrotated, in degrees (0 right, 90 up, -90 down).")]
        [SerializeField] private float _spriteForwardDegrees = 0f;
        [SerializeField, Min(.05f)] private float _refreshSeconds = .25f;
        [SerializeField, Min(.1f)] private float _nearDistance = 1.4f;
        [SerializeField, Min(.1f)] private float _verticalHint = .45f;
        [SerializeField, Range(0f, 1f)] private float _arrivalScale = .12f;
        [SerializeField, Min(1f)] private float _turnDegreesPerSecond = 900f;

        [Header("Wayfarer palette")]
        [SerializeField] private Color _ahead = new Color(.96f, .90f, .74f, 1f);   // warm cream
        [SerializeField] private Color _behind = new Color(.80f, .58f, .32f, 1f);  // muted bronze

        [Header("Floating question mark over the character or object the objective needs")]
        [SerializeField] private PlatformerQuestMarker _marker;

        private WorldMapScreen _owner;
        private Aevareth.Adventure.WorldProgress _guidedProgress;
        private bool _lookingForOffer;
        private PlatformerAdventureView _course;
        private PlatformerStoryPresentation _presentation;
        private PlatformerStoryProp[] _props = Array.Empty<PlatformerStoryProp>();
        private PlatformerStoryPoint[] _points = Array.Empty<PlatformerStoryPoint>();
        private PlatformerStoryPoint _target;
        private PlatformerRoutePlanner.Graph _graph;
        private Vector2 _plannedFrom, _plannedGoal, _plannedStop;
        private float _nextPlanAt;
        private float _nextRefreshAt;
        private readonly System.Collections.Generic.List<(PlatformerStoryPoint Point, string Location)> _offers =
            new System.Collections.Generic.List<(PlatformerStoryPoint Point, string Location)>();
        private string _worldId;
        private string _locationId;
        private Transform[] _activeWaypoints = Array.Empty<Transform>();
        private int _lastReachedWaypoint = -1;
        private float _angle;
        private bool _lastLeft;
        private int _shownDistance = -1;
        private Vector3 _medallionScale = Vector3.one;
        public int NextWaypointIndex => Mathf.Min(_lastReachedWaypoint + 1, _activeWaypoints.Length);

        public string GuidedLocationId => _locationId;
        public bool HasTarget => _target != null;
        public PlatformerQuestMarker Marker => _marker;
        /// <summary>The location the question mark is over right now, or null while it is hidden.</summary>
        public string MarkedLocationId => _marker != null && _marker.IsShowing ? _locationId : null;
        /// <summary>The most recent aim shown, for tests and diagnostics.</summary>
        public Aim CurrentAim { get; private set; } = Aim.Arrived;
        /// <summary>The spot the arrow currently aims at (a route stop, or the objective itself).</summary>
        public Vector2 CurrentGuidePoint { get; private set; }

        public void Bind(WorldMapScreen owner, PlatformerAdventureView course)
        {
            _owner = owner;
            _course = course;
            // Includes scene-only story points and authored prefab points.
            _points = course != null ? course.GetComponentsInChildren<PlatformerStoryPoint>(true) :
                Array.Empty<PlatformerStoryPoint>();
            _presentation = course != null ? course.GetComponent<PlatformerStoryPresentation>() : null;
            _props = course != null ? course.GetComponentsInChildren<PlatformerStoryProp>(true) : Array.Empty<PlatformerStoryProp>();
            // Only courses with an active arrow need to analyze their platforms and ladders.
            _graph = null;
            _locationId = null;
            _activeWaypoints = Array.Empty<Transform>();
            _lastReachedWaypoint = -1;
            if (_medallion != null) _medallionScale = _medallion.rectTransform.localScale;
            RefreshTarget();
        }

        public void RefreshTarget()
        {
            _guidedProgress = _owner?.PlatformerProgress;
            _nextRefreshAt = Time.unscaledTime + _refreshSeconds;
            PlatformerStoryPoint candidate = null;
            string world = null, location = null;
            _lookingForOffer=false;
            _offers.Clear();
            if (_owner != null && _owner.CurrentMap != null && _course != null)
            {
                if (!_owner.TryGetPlatformerGuideLocation(out world, out location) && _player != null)
                {
                    _lookingForOffer=true;
                    _owner.CollectLocalOffers(_points, _offers);
                    SelectNearbyOffer(world);
                    return;
                }
                foreach (var point in _points)
                    if (!string.IsNullOrEmpty(location) && point != null && point.Matches(world, location))
                    { candidate = point; break; }
            }

            SelectTarget(world, location, candidate);
        }

        private void SelectNearbyOffer(string world)
        {
            float nearest = 25f;
            PlatformerStoryPoint candidate = null;
            string location = null;
            foreach (var offer in _offers)
            {
                float distance = ((Vector2)_player.position - offer.Point.GuidePosition).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                candidate = offer.Point;
                location = offer.Location;
            }
            SelectTarget(world, location, candidate);
        }

        private void SelectTarget(string world, string location, PlatformerStoryPoint candidate)
        {
            if (candidate != _target || !string.Equals(location, _locationId, StringComparison.Ordinal))
            {
                _marker?.ClearTarget();
                _nextPlanAt = 0f;
                _activeWaypoints = Array.Empty<Transform>();
                _lastReachedWaypoint = -1;
                foreach (var route in _routes ?? Array.Empty<AuthoredRoute>())
                    if (route != null && string.Equals(route.LocationId, location, StringComparison.Ordinal))
                    {
                        _activeWaypoints = route.Waypoints ?? Array.Empty<Transform>();
                        break;
                    }
            }
            _target = candidate;
            _worldId = world;
            _locationId = candidate != null ? location : null;
        }

        /// <summary>
        /// Advances only after physically reaching an authored ledge. Dropping below the
        /// first ledge resets guidance to the safe entrance; returning to a saved upper
        /// checkpoint recovers the correct waypoint without requiring earlier footsteps.
        /// </summary>
        public static int SuggestNextWaypoint(Vector2 player, Transform[] waypoints,
            int lastReached, float horizontalTolerance, float verticalTolerance)
        {
            if (waypoints == null || waypoints.Length == 0) return 0;
            Transform entrance = waypoints[0];
            if (entrance == null) return 0;
            // The character's Rigidbody2D position is near its feet. Returning to
            // the ground must re-route through the first accessible ledge.
            if (player.y < entrance.position.y - Mathf.Min(.45f, verticalTolerance))
                lastReached = -1;
            lastReached = Mathf.Clamp(lastReached, -1, waypoints.Length - 1);
            for (int i = 0; i < waypoints.Length; i++)
            {
                Transform point = waypoints[i];
                if (point == null) continue;
                if (Mathf.Abs(point.position.x - player.x) <= horizontalTolerance &&
                    Mathf.Abs(point.position.y - player.y) <= verticalTolerance)
                    lastReached = Mathf.Max(lastReached, i);
            }
            return lastReached + 1;
        }

        /// <summary>
        /// Chooses the arrow direction from where the next stop lies. Facing never matters: an objective
        /// behind the player points left even if the previous one was to the right.
        /// </summary>
        public static Aim Classify(Vector2 delta, float nearDistance, float verticalHint, bool previouslyLeft)
        {
            if (delta.magnitude <= nearDistance) return Aim.Arrived;
            float across = Mathf.Abs(delta.x), height = Mathf.Abs(delta.y);
            if (height >= verticalHint && across <= height * .75f + .6f) return delta.y > 0f ? Aim.Up : Aim.Down;
            if (across < .15f) return previouslyLeft ? Aim.Left : Aim.Right;
            return delta.x < 0f ? Aim.Left : Aim.Right;
        }

        private Vector2 GuidancePosition(Vector2 player)
        {
            if (_activeWaypoints.Length > 0)
            {
                int next = SuggestNextWaypoint(player, _activeWaypoints, _lastReachedWaypoint,
                    _waypointReach, _waypointVerticalTolerance);
                _lastReachedWaypoint = next - 1;
                if (next >= 0 && next < _activeWaypoints.Length && _activeWaypoints[next] != null)
                    return _activeWaypoints[next].position;
                return _target.GuidePosition;
            }
            // No authored route: follow the course's real platforms. Falling, respawning or a new
            // objective simply plans again from wherever the avatar now stands.
            Vector2 goal = _target.GuidePosition;
            _graph ??= PlatformerRoutePlanner.FromCourse(_course.transform);
            if (_nextPlanAt <= 0f || Time.unscaledTime >= _nextPlanAt &&
                ((player - _plannedFrom).sqrMagnitude > .09f || (goal - _plannedGoal).sqrMagnitude > .04f))
            {
                _plannedStop = _graph.TryNext(player, goal, out Vector2 stop, out _) ? stop : goal;
                _plannedFrom = player; _plannedGoal = goal; _nextPlanAt = Time.unscaledTime + .1f;
            }
            return _plannedStop;
        }

        private void OnEnable()
        {
            _nextRefreshAt = 0f;
            if (_fade != null) _fade.alpha = 0f;
        }

        // The question mark and the arrow read the same objective location, so they can never disagree.
        private void UpdateMarker(bool visible)
        {
            if (_marker == null) return;
            Bounds bounds = default;
            bool show = visible && TryGetMarkerBounds(out bounds);
            _marker.Present(show, bounds);
        }

        private bool TryGetMarkerBounds(out Bounds bounds)
        {
            bounds = default;
            if (string.IsNullOrEmpty(_locationId)) return false;
            if (_presentation != null && _presentation.TryGetVisibleBounds(_worldId, _locationId, out bounds)) return true;
            foreach (var prop in _props)
                if (prop != null && prop.isActiveAndEnabled && string.Equals(prop.MarkerLocationId, _locationId, StringComparison.Ordinal) &&
                    prop.TryGetShownBounds(out bounds)) return true;
            return false;
        }

        private void LateUpdate()
        {
            if (!ReferenceEquals(_guidedProgress, _owner?.PlatformerProgress) ||
                !_lookingForOffer && _target == null && Time.unscaledTime >= _nextRefreshAt) RefreshTarget();
            else if (_lookingForOffer && _player != null) SelectNearbyOffer(_worldId);
            bool onCourse = _target != null && _owner != null &&
                _course != null && !_course.IsPauseOpen && !_owner.IsModalOpen &&
                !_owner.IsLoading && !_owner.IsTravelling &&
                _owner.CurrentMap != null && _owner.CurrentMap.Id == _worldId;
            bool visible = onCourse && _player != null;
            UpdateMarker(onCourse);
            if (_fade == null) return;
            _fade.interactable = false;
            _fade.blocksRaycasts = false;
            if (!visible || _arrow == null || !_arrow.gameObject.activeInHierarchy)
            {
                _fade.alpha = 0f;
                if (_distance != null) _distance.enabled = false;
                return;
            }

            Vector2 guide = GuidancePosition(_player.position);
            CurrentGuidePoint = guide;
            Vector2 delta = guide - _player.position;
            // Arrival is judged against the objective itself, not a take-off spot along the way.
            float distance = Vector2.Distance(_target.GuidePosition, _player.position);
            Aim aim = distance <= _nearDistance ? Aim.Arrived
                : Classify(delta, 0f, _verticalHint, _lastLeft);
            if (aim == Aim.Left) _lastLeft = true; else if (aim == Aim.Right) _lastLeft = false;
            CurrentAim = aim;

            bool still = AevarethUiPreferences.ReducedMotion;
            bool steady = still || AevarethUiPreferences.ReducedFlash;
            float wave = steady ? 1f : .5f + .5f * Mathf.Sin(Time.unscaledTime * _blinkSpeed);
            float scale = 1f;
            if (aim == Aim.Arrived)
            {
                // A quiet "you are here": the arrow rests and the medallion breathes a little.
                if (!still) scale = 1f + wave * _arrivalScale;
            }
            else
            {
                float target = aim == Aim.Right ? 0f : aim == Aim.Left ? 180f : aim == Aim.Up ? 90f : -90f;
                _angle = still ? target - _spriteForwardDegrees :
                    Mathf.MoveTowardsAngle(_angle, target - _spriteForwardDegrees, _turnDegreesPerSecond * Time.unscaledDeltaTime);
                if (_direction != null) _direction.localRotation = Quaternion.Euler(0f, 0f, _angle);
            }
            _arrow.enabled = aim != Aim.Arrived;
            // Bronze while the objective lies behind the player, cream when it is ahead or above.
            _arrow.color = aim == Aim.Left ? _behind : _ahead;
            if (_distance != null)
            {
                _distance.enabled = _arrow.enabled;
                int meters = Mathf.RoundToInt(distance);
                if (_distance.enabled && meters != _shownDistance)
                {
                    _shownDistance = meters;
                    _distance.text = $"{meters} m";
                }
            }
            if (_medallion != null) _medallion.rectTransform.localScale = _medallionScale * scale;
            _fade.alpha = Mathf.Clamp01(_opacity - (1f - wave) * _pulseAmount);
        }

        private void OnDisable()
        {
            _marker?.ClearTarget();
            if (_fade != null) _fade.alpha = 0f;
            if (_distance != null) _distance.enabled = false;
            if (_medallion != null) _medallion.rectTransform.localScale = _medallionScale;
        }
    }
}
