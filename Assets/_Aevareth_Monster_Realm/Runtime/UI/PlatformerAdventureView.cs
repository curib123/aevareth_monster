using System;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Binds an authored platformer course to the existing adventure screen.</summary>
    public sealed class PlatformerAdventureView : MonoBehaviour
    {
        [SerializeField] private WorldMapScreen _owner;
        [SerializeField] private PlatformerTouchControls _controls;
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
    }
}
