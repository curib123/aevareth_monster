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

        public string GuidedLocationId => _locationId;
        public bool HasTarget => _target != null;

        public void Bind(WorldMapScreen owner, PlatformerAdventureView course)
        {
            _owner = owner;
            _course = course;
            // Includes scene-only story points and authored prefab points.
            _points = course != null ? course.GetComponentsInChildren<PlatformerStoryPoint>(true) :
                Array.Empty<PlatformerStoryPoint>();
            RefreshTarget();
        }

        public void RefreshTarget()
        {
            _nextRefreshAt = Time.unscaledTime + _refreshSeconds;
            _target = null;
            _worldId = _locationId = null;
            if (_owner == null || _owner.CurrentMap == null || _course == null) return;
            if (!_owner.TryGetPlatformerGuideLocation(out string world, out string location)) return;
            foreach (var point in _points)
            {
                if (point == null || !point.Matches(world, location)) continue;
                _target = point;
                _worldId = world;
                _locationId = location;
                break;
            }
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

            Vector2 delta = _target.GuidePosition - _player.position;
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
