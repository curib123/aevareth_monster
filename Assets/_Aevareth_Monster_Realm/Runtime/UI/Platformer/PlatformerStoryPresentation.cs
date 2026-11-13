using System;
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
        }

        [SerializeField] private WorldMapScreen _owner;
        [SerializeField] private Transform _player;
        [SerializeField] private Actor[] _actors = Array.Empty<Actor>();
        private WorldProgress _progress;
        private bool[] _available;

        /// <summary>The course's player, used to pick the nearest copy of a character and to let a player through a story barrier.</summary>
        internal Transform Player => _player;

        public void BindOwner(WorldMapScreen owner)
        {
            _owner = owner;
            _progress = null;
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
                foreach (var renderer in actor.Visual.GetComponentsInChildren<SpriteRenderer>())
                {
                    if (renderer.sprite == null || !renderer.enabled) continue;
                    if (!any) { bounds = renderer.bounds; any = true; } else bounds.Encapsulate(renderer.bounds);
                }
                if (!any) continue;
                // The title label floats above the head. The marker goes above the label, never over its words.
                float top = bounds.max.y;
                foreach (var label in actor.Visual.GetComponentsInChildren<Renderer>())
                    if (!(label is SpriteRenderer) && label.enabled && label.gameObject.name.StartsWith("Location Label", StringComparison.Ordinal))
                        // A text mesh has no size until it has been drawn once; until then assume a two-line label.
                        top = Mathf.Max(top, label.bounds.size.y > .01f ? label.bounds.max.y : label.transform.position.y + .55f);
                bounds.max = new Vector3(bounds.max.x, top, bounds.max.z);
                return true;
            }
            return false;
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
            if (!ReferenceEquals(progress, _progress) || _available == null || _available.Length != _actors.Length)
            {
                _progress = progress;
                _available = new bool[_actors.Length];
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
                    // A finished step can leave its character standing in the world, quiet and without a trigger. A wild creature is never
                    // one of them: once it was fought it is gone until its habitat is visited again.
                    bool stays = found && !string.IsNullOrEmpty(actor.StaysAfterStepId) && _owner.IsStoryStepComplete(actor.StaysAfterStepId) &&
                        !_owner.IsPlatformerCreatureLocation(actor.WorldId, actor.LocationId);
                    _available[i] = found && visible || stays;
                    if (actor.Trigger != null && found) actor.Trigger.enabled = needed && !stays || needed && visible;
                }
            }

            for (int i = 0; i < _actors.Length; i++)
            {
                var actor = _actors[i];
                if (actor.Visual == null) continue;
                bool show = _available[i];
                if (show && _player != null && !string.IsNullOrEmpty(actor.Identity))
                {
                    float distance = Mathf.Abs(actor.Visual.transform.position.x - _player.position.x);
                    for (int j = 0; j < _actors.Length; j++)
                    {
                        if (i == j || !_available[j] || _actors[j].Visual == null ||
                            !string.Equals(actor.Identity, _actors[j].Identity, StringComparison.Ordinal)) continue;
                        float other = Mathf.Abs(_actors[j].Visual.transform.position.x - _player.position.x);
                        if (other < distance || (Mathf.Approximately(other, distance) && j < i)) { show = false; break; }
                    }
                }
                if (actor.Visual.activeSelf != show) actor.Visual.SetActive(show);
            }
        }
    }
}
