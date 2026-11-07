using System;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>
    /// Non-interactive, editor-authored waypoint medallion. The active journey route is
    /// always read from WorldMapScreen; this component never mutates progress or saves.
    /// </summary>
    public sealed class PlatformerQuestGuide : MonoBehaviour
    {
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
        [SerializeField] private Rigidbody2D _player;
        [SerializeField, Range(0.1f, 0.9f)] private float _opacity = 0.58f;
        [SerializeField, Min(0f)] private float _pulseAmount = .07f;
        [SerializeField, Min(.05f)] private float _refreshSeconds = .25f;
        [SerializeField, Min(.1f)] private float _nearDistance = 1.4f;
        [SerializeField, Min(.1f)] private float _verticalHintDistance = 6f;

        private WorldMapScreen _owner;
        private PlatformerAdventureView _course;
        private PlatformerStoryPoint[] _points = Array.Empty<PlatformerStoryPoint>();
        private PlatformerStoryPoint _target;
        private float _nextRefreshAt;
        private string _worldId;
        private string _locationId;
        private Transform[] _activeWaypoints = Array.Empty<Transform>();
        private int _lastReachedWaypoint = -1;
        public int NextWaypointIndex => Mathf.Min(_lastReachedWaypoint + 1, _activeWaypoints.Length);

        public string GuidedLocationId => _locationId;
        public bool HasTarget => _target != null;

        public void Bind(WorldMapScreen owner, PlatformerAdventureView course)
        {
            _owner = owner;
            _course = course;
            // Includes scene-only story points and authored prefab points.
            _points = course != null ? course.GetComponentsInChildren<PlatformerStoryPoint>(true) :
                Array.Empty<PlatformerStoryPoint>();
            _locationId = null;
            _activeWaypoints = Array.Empty<Transform>();
            _lastReachedWaypoint = -1;
            RefreshTarget();
        }

        public void RefreshTarget()
        {
            _nextRefreshAt = Time.unscaledTime + _refreshSeconds;
            PlatformerStoryPoint candidate = null;
            string world = null, location = null;
            if (_owner != null && _owner.CurrentMap != null && _course != null &&
                _owner.TryGetPlatformerGuideLocation(out world, out location))
            {
                foreach (var point in _points)
                    if (point != null && point.Matches(world, location))
                    { candidate = point; break; }
            }

            if (candidate != _target || !string.Equals(location, _locationId, StringComparison.Ordinal))
            {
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

        private Vector2 GuidancePosition(Vector2 player)
        {
            if (_activeWaypoints.Length == 0) return _target.GuidePosition;
            int next = SuggestNextWaypoint(player, _activeWaypoints, _lastReachedWaypoint,
                _waypointReach, _waypointVerticalTolerance);
            _lastReachedWaypoint = next - 1;
            if (next >= 0 && next < _activeWaypoints.Length && _activeWaypoints[next] != null)
                return _activeWaypoints[next].position;
            return _target.GuidePosition;
        }

        private void OnEnable()
        {
            _nextRefreshAt = 0f;
            if (_fade != null) _fade.alpha = 0f;
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime >= _nextRefreshAt) RefreshTarget();
            bool visible = _target != null && _player != null && _owner != null &&
                _course != null && !_course.IsPauseOpen && !_owner.IsModalOpen &&
                !_owner.IsLoading && !_owner.IsTravelling &&
                _owner.CurrentMap != null && _owner.CurrentMap.Id == _worldId;
            if (_fade == null) return;
            _fade.interactable = false;
            _fade.blocksRaycasts = false;
            if (!visible)
            {
                _fade.alpha = 0f;
                return;
            }

            Vector2 delta = GuidancePosition(_player.position) - _player.position;
            float magnitude = delta.magnitude;
            // Point toward the actual saved checkpoint, not toward distant quest text.
            float angle;
            if (magnitude <= _nearDistance) angle = 90f; // "Here": gentle upward resting cue.
            else if (Mathf.Abs(delta.y) > 1f && Mathf.Abs(delta.x) < _verticalHintDistance)
                angle = delta.y > 0f ? 90f : -90f;
            else angle = delta.x >= 0f ? 0f : 180f;

            if (_direction != null)
                _direction.localRotation = Quaternion.Euler(0f, 0f, angle);

            float wave = .5f + .5f * Mathf.Sin(Time.unscaledTime * 2.4f);
            _fade.alpha = Mathf.Clamp01(_opacity + wave * _pulseAmount);

            // Soft bronze when the player has moved past a required quest point.
            if (_arrow != null)
                _arrow.color = magnitude > _nearDistance &&
                    delta.x < -_nearDistance
                    ? new Color(1f, .75f, .42f, 1f)
                    : Color.white;
        }

        private void OnDisable()
        {
            if (_fade != null) _fade.alpha = 0f;
        }
    }
}
