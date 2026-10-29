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

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_owner == null || _owner.CurrentMap == null || string.IsNullOrWhiteSpace(_worldId) ||
                !string.Equals(_owner.CurrentMap.Id, _worldId, System.StringComparison.Ordinal) ||
                _player == null || other.attachedRigidbody != _player ||
                string.IsNullOrWhiteSpace(_locationId)) return;
            _owner.TryEnterPlatformerLocation(_locationId);
        }
    }
}
