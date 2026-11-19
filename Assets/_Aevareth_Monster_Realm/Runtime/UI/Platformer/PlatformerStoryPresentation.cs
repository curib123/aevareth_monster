using System;
using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Shows authored course characters and encounter art for the current saved story state.</summary>
    public sealed class PlatformerStoryPresentation : MonoBehaviour
    {
        [Serializable]
        public struct Actor
        {
            public GameObject Visual;
            public Collider2D Trigger;
            public string WorldId;
            public string LocationId;
            public string AlternativeLocationId;
            public string Identity;
            [Tooltip("Optional main-story step id. Once it is finished the character stays in the world (idle, no trigger) instead of leaving.")]
            public string StaysAfterStepId;
            [Tooltip("Shown in place of the original individual after this reserve has been discovered.")]
            public GameObject PracticeSign;
        }

        [SerializeField] private WorldMapScreen _owner;
        [SerializeField] private Transform _player;
        [SerializeField] private Actor[] _actors = Array.Empty<Actor>();
        private WorldProgress _progress;
        private bool[] _available, _needsTrigger;
        private float _lastPlayerX, _reviewAt;
        private readonly Dictionary<GameObject, (SpriteRenderer[] Sprites, Renderer[] Labels)> _renderers =
            new Dictionary<GameObject, (SpriteRenderer[], Renderer[])>();
        private readonly Dictionary<string, int> _nearest = new Dictionary<string, int>(StringComparer.Ordinal);
        private string _objective;

        /// <summary>The course's player, used to pick the nearest copy of a character and to let a player through a story barrier.</summary>
        internal Transform Player => _player;

        internal bool IsResidentVisible(string identity) =>
            !string.IsNullOrEmpty(identity) && _nearest.TryGetValue(identity, out int index) &&
            _actors[index].Visual != null && _actors[index].Visual.activeInHierarchy;

        internal bool IsResidentOnScreen(string identity, Camera camera)
        {
            if (!IsResidentVisible(identity) || camera == null) return false;
            var parts = Artwork(_actors[_nearest[identity]].Visual);
            foreach (var body in parts.Sprites)
            {
                if (!body.enabled || !body.gameObject.activeInHierarchy || body.sprite == null || body.color.a <= .01f) continue;
                Bounds bounds = body.bounds;
                var lower = camera.WorldToViewportPoint(bounds.min);
                var upper = camera.WorldToViewportPoint(bounds.max);
                if (upper.z > 0f && lower.x < 1f && upper.x > 0f && lower.y < 1f && upper.y > 0f) return true;
            }
            return false;
        }

        public void BindOwner(WorldMapScreen owner)
        {
            _owner = owner;
            _progress = null;
            GetComponentInChildren<PlatformerAmbientFlights>(true)?.Bind(owner);
            foreach (var patrol in GetComponentsInChildren<PlatformerResidentPatrol>(true)) patrol.Bind(owner);
        }

        /// <summary>World bounds of the visible character (sprites only, not labels) shown for a location. False while none is shown.</summary>
        public bool TryGetVisibleBounds(string worldId, string locationId, out Bounds bounds)
        {
            bounds = default;
            if (_actors == null || string.IsNullOrEmpty(locationId)) return false;
            foreach (var actor in _actors)
            {
                if (actor.Visual == null || !actor.Visual.activeInHierarchy ||
                    !string.Equals(actor.WorldId, worldId, StringComparison.Ordinal)) continue;
                bool match = string.Equals(actor.LocationId, locationId, StringComparison.Ordinal) ||
                    !string.IsNullOrEmpty(actor.AlternativeLocationId) &&
                    string.Equals(actor.AlternativeLocationId, locationId, StringComparison.Ordinal);
                if (!match) continue;
                bool any = false;
                var parts = Artwork(actor.Visual);
                foreach (var renderer in parts.Sprites)
                {
                    if (renderer.sprite == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                    if (!any) { bounds = renderer.bounds; any = true; } else bounds.Encapsulate(renderer.bounds);
                }
                if (!any) continue;
                // The title label floats above the head. The marker goes above the label, never over its words.
                float top = bounds.max.y;
                foreach (var label in parts.Labels)
                    if (label.enabled && label.gameObject.activeInHierarchy)
                        // A text mesh has no size until it has been drawn once; until then assume a two-line label.
                        top = Mathf.Max(top, label.bounds.size.y > .01f ? label.bounds.max.y : label.transform.position.y + .55f);
                bounds.max = new Vector3(bounds.max.x, top, bounds.max.z);
                return true;
            }
            return false;
        }

        private (SpriteRenderer[] Sprites, Renderer[] Labels) Artwork(GameObject visual)
        {
            if (_renderers.TryGetValue(visual,out var parts)) return parts;
            parts = (visual.GetComponentsInChildren<SpriteRenderer>(true),
                Array.FindAll(visual.GetComponentsInChildren<Renderer>(true),
                    r => !(r is SpriteRenderer) && r.name.StartsWith("Location Label",StringComparison.Ordinal)));
            _renderers.Add(visual,parts);
            return parts;
        }

        private void OnEnable()
        {
            _progress = null;
            Refresh();
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            WorldProgress progress = _owner != null ? _owner.PlatformerProgress : null;
            if (progress == null || _actors == null) return;
            bool stateChanged = !ReferenceEquals(progress, _progress) || _available == null || _available.Length != _actors.Length;
            float x = _player != null ? _player.position.x : 0f;
            if (!stateChanged && Mathf.Abs(x - _lastPlayerX) < .12f && Time.unscaledTime < _reviewAt) return;
            _lastPlayerX = x;
            _reviewAt = Time.unscaledTime + .25f;
            if (stateChanged)
            {
                _progress = progress;
                if (_available == null || _available.Length != _actors.Length)
                {
                    _available = new bool[_actors.Length];
                    _needsTrigger = new bool[_actors.Length];
                }
                _owner.TryGetPlatformerGuideLocation(out _, out _objective);
                for (int i = 0; i < _actors.Length; i++)
                {
                    var actor = _actors[i];
                    bool found = _owner.TryGetPlatformerActorState(actor.WorldId, actor.LocationId, out bool visible, out bool needed);
                    if (!string.IsNullOrWhiteSpace(actor.AlternativeLocationId) &&
                        _owner.TryGetPlatformerActorState(actor.WorldId, actor.AlternativeLocationId, out bool otherVisible, out bool otherNeeded))
                    {
                        found = true;
                        visible |= otherVisible;
                        needed |= otherNeeded;
                    }
                    // A finished step can leave a friendly character standing quietly.
                    bool stays = found && !string.IsNullOrEmpty(actor.StaysAfterStepId) && _owner.IsStoryStepComplete(actor.StaysAfterStepId) &&
                        !_owner.IsPlatformerCreatureLocation(actor.WorldId, actor.LocationId);
                    bool reserve = actor.PracticeSign != null && found && progress.HasCompleted(actor.WorldId, actor.LocationId);
                    if (actor.PracticeSign != null) actor.PracticeSign.SetActive(reserve);
                    _available[i] = found && visible && !reserve || stays;
                    _needsTrigger[i] = found ? needed && (!stays || visible) : actor.Trigger != null && actor.Trigger.enabled;
                }
            }

            _nearest.Clear();
            if (_player != null)
                for (int i = 0; i < _actors.Length; i++)
                {
                    var actor = _actors[i];
                    if (!_available[i] || actor.Visual == null || string.IsNullOrEmpty(actor.Identity)) continue;
                    if (!_nearest.TryGetValue(actor.Identity, out int previous)) { _nearest.Add(actor.Identity, i); continue; }
                    var other = _actors[previous];
                    bool isTarget = !string.IsNullOrEmpty(_objective) && (actor.LocationId == _objective || actor.AlternativeLocationId == _objective);
                    bool otherTarget = !string.IsNullOrEmpty(_objective) && (other.LocationId == _objective || other.AlternativeLocationId == _objective);
                    float distance = Mathf.Abs(actor.Visual.transform.position.x - _player.position.x);
                    if (isTarget != otherTarget ? isTarget : distance < Mathf.Abs(other.Visual.transform.position.x - _player.position.x))
                        _nearest[actor.Identity] = i;
                }
            for (int i = 0; i < _actors.Length; i++)
            {
                var actor = _actors[i];
                if (actor.Visual == null) continue;
                bool show = _available[i];
                if (show && _player != null && !string.IsNullOrEmpty(actor.Identity)) show = _nearest[actor.Identity] == i;
                if (actor.Visual.activeSelf != show) actor.Visual.SetActive(show);
                bool enableTrigger = _needsTrigger[i] && (!_available[i] || show);
                if (actor.Trigger != null && actor.Trigger.enabled != enableTrigger) actor.Trigger.enabled = enableTrigger;
            }
        }
    }
}
