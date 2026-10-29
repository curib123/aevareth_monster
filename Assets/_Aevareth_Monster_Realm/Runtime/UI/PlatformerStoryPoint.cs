using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Connects an authored platformer trigger to an existing adventure location.</summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class PlatformerStoryPoint : MonoBehaviour
    {
        [SerializeField] private WorldMapScreen _owner;
        [SerializeField] private Rigidbody2D _player;
        [SerializeField] private string _worldId;
        [SerializeField] private string _locationId;
        private bool _handled;

        public void BindOwner(WorldMapScreen owner)
        {
            if (_owner != owner) _handled = false;
            _owner = owner;
        }

        private void OnTriggerEnter2D(Collider2D other) => TryEnter(other);
        private void OnTriggerStay2D(Collider2D other) => TryEnter(other);
        private void OnTriggerExit2D(Collider2D other)
        {
            if (_player != null && other.attachedRigidbody == _player) _handled = false;
        }
        private void OnDisable() => _handled = false;

        private void TryEnter(Collider2D other)
        {
            if (_handled || _owner == null || !_owner.CanProcessPlatformerStory ||
                _owner.CurrentMap == null || string.IsNullOrWhiteSpace(_worldId) ||
                !string.Equals(_owner.CurrentMap.Id, _worldId, System.StringComparison.Ordinal) ||
                _player == null || other.attachedRigidbody != _player ||
                string.IsNullOrWhiteSpace(_locationId)) return;
            _handled = true;
            _owner.TryEnterPlatformerLocation(_locationId);
        }
    }
}
