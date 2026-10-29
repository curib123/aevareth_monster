using System;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Binds an authored platformer course to the existing adventure screen.</summary>
    public sealed class PlatformerAdventureView : MonoBehaviour
    {
        [SerializeField] private WorldMapScreen _owner;
        [SerializeField] private PlatformerTouchControls _controls;
        [SerializeField] private PlatformerCamera _camera;
        [SerializeField] private PlatformerStoryPoint[] _storyPoints = Array.Empty<PlatformerStoryPoint>();

        private void OnEnable() => Bind(_owner);

        public void Bind(WorldMapScreen owner)
        {
            _owner = owner;
            if (_controls != null) _controls.BindOwner(owner);
            if (_storyPoints == null) return;
            foreach (var point in _storyPoints)
                if (point != null) point.BindOwner(owner);
        }

        public bool TryRestoreSavedLocation()
        {
            if (_owner == null || _storyPoints == null ||
                !_owner.TryGetPlatformerLocation(out string worldId, out string locationId)) return false;
            foreach (var point in _storyPoints)
            {
                if (point == null || !point.Matches(worldId, locationId)) continue;
                if (!point.RestoreCheckpoint()) return false;
                if (_camera != null) _camera.SnapToTarget();
                return true;
            }
            return false;
        }
    }
}
