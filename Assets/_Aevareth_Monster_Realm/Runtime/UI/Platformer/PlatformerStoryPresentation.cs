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
        }

        [SerializeField] private WorldMapScreen _owner;
        [SerializeField] private Transform _player;
        [SerializeField] private Actor[] _actors = Array.Empty<Actor>();
        private WorldProgress _progress;
        private bool[] _available;

        public void BindOwner(WorldMapScreen owner)
        {
            _owner = owner;
            _progress = null;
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
                    _available[i] = found && visible;
                    if (actor.Trigger != null && found) actor.Trigger.enabled = needed;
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
