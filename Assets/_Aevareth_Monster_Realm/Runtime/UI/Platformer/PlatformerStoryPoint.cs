using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Connects an authored platformer trigger to an existing adventure location.</summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class PlatformerStoryPoint : MonoBehaviour
    {
        [SerializeField] private WorldMapScreen _owner;
        [SerializeField] private Rigidbody2D _player;
        [SerializeField] private PlatformerRespawn _respawn;
        [SerializeField] private Transform _checkpoint;
        [SerializeField] private string _worldId;
        [SerializeField] private string _locationId;
        [SerializeField] private string _alternativeLocationId;
        [SerializeField] private PlatformerTreasureChest _chest;
        [SerializeField] private PlatformerLegendaryReveal _legendaryReveal;
        [SerializeField] private SpriteRenderer _tapArtwork;
        [SerializeField, Min(.1f)] private float _interactionDistance = 2f;
        [SerializeField] private bool _deliberateInteraction;
        [SerializeField] private bool _onlyWhenAvailable;
        [SerializeField, Min(0f)] private float _chestRetrySeconds = 1.5f;
        [SerializeField, Min(0.1f)] private float _closedRetrySeconds = .5f;
        private bool _handled;
        private float _retryAt;

        public bool RequiresTap => _deliberateInteraction || _chest != null || _legendaryReveal != null;

        internal bool ContainsTap(Camera camera, Vector2 screenPosition)
        {
            if (!RequiresTap || !isActiveAndEnabled || camera == null || _tapArtwork == null ||
                !_tapArtwork.enabled || !_tapArtwork.gameObject.activeInHierarchy) return false;
            Bounds bounds = _tapArtwork.bounds;
            bounds.Expand(new Vector3(.3f, .3f, 0f));
            Vector3 point = camera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y,
                _tapArtwork.transform.position.z - camera.transform.position.z));
            return point.x >= bounds.min.x && point.x <= bounds.max.x && point.y >= bounds.min.y && point.y <= bounds.max.y;
        }

        /// <summary>Only deliberate input may dispatch a chest or hidden refuge; the session still owns the transaction.</summary>
        public bool TryTap()
        {
            if (!RequiresTap || !isActiveAndEnabled || _player == null ||
                Vector2.Distance(_player.position, GuidePosition) > _interactionDistance) return false;
            return TryActivate(true);
        }

        public void BindOwner(WorldMapScreen owner)
        {
            if (_owner != owner) _handled = false;
            _owner = owner;
            if (_chest != null) _chest.Bind(owner, _worldId, _locationId);
        }

        // Aim horizontally at the real interaction trigger, but vertically at the
        // saved landing height. Quest triggers sit above the player's feet.
        public Vector2 GuidePosition => new Vector2(transform.position.x,
            _checkpoint != null ? _checkpoint.position.y : transform.position.y);

        public bool Matches(string worldId, string locationId) =>
            string.Equals(_worldId, worldId, System.StringComparison.Ordinal) &&
            (string.Equals(_locationId, locationId, System.StringComparison.Ordinal) ||
             !string.IsNullOrEmpty(_alternativeLocationId) && string.Equals(_alternativeLocationId, locationId, System.StringComparison.Ordinal));

        public bool RestoreCheckpoint()
        {
            if (_player == null || _respawn == null || _checkpoint == null) return false;
            var position = _checkpoint.position;
            _player.linearVelocity = Vector2.zero;
            _player.angularVelocity = 0f;
            _player.transform.position = new Vector3(position.x, position.y, _player.transform.position.z);
            _player.position = position;
            _respawn.SetCheckpoint(_checkpoint);
            return true;
        }

        // Returning to the saved position can place the player inside this trigger.
        // The existing exit handler rearms it after the player actually leaves.
        internal void SuppressReturnUntilExit(Rigidbody2D body)
        {
            if (body == null || body != _player || !TryGetComponent<Collider2D>(out var trigger)) return;
            foreach (var collider in body.GetComponentsInChildren<Collider2D>())
                if (collider != null && collider.enabled && collider.gameObject.activeInHierarchy &&
                    collider.attachedRigidbody == body && trigger.bounds.Intersects(collider.bounds))
                { _handled = true; return; }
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
            if (RequiresTap || _player == null || other.attachedRigidbody != _player) return;
            TryActivate(false);
        }

        private bool TryActivate(bool tapped)
        {
            if ((!tapped && _handled) || Time.unscaledTime < _retryAt || _owner == null || !_owner.CanProcessPlatformerStory ||
                _owner.CurrentMap == null || string.IsNullOrWhiteSpace(_worldId) ||
                !string.Equals(_owner.CurrentMap.Id, _worldId, System.StringComparison.Ordinal) ||
                _player == null || string.IsNullOrWhiteSpace(_locationId)) return false;
            if (_onlyWhenAvailable && (!_owner.TryGetPlatformerActorState(_worldId, _locationId, out bool visible, out _) || !visible)) return false;
            _handled = true;
            bool interaction = _chest != null && !_owner.IsPlatformerTreasureCollected(_worldId, _locationId);
            bool closed = false;
            bool entered = _chest != null ? _chest.TryOpen() : _owner.TryEnterPlatformerLocation(_locationId, _alternativeLocationId, out interaction, out closed);
            if (closed)
            {
                // Story state keeps this place closed for now (a later step, or an earlier one still unfinished). It stays
                // inert and silent: nothing opens, nobody is moved, and it re-checks quietly while the player stands in it.
                _handled = false;
                _retryAt = Time.unscaledTime + _closedRetrySeconds;
                return false;
            }
            if (entered)
            {
                if (interaction) _player.GetComponent<PlatformerAvatar>()?.PlayInteraction();
                if (interaction && _legendaryReveal != null &&
                    _owner.HasCommittedPlatformerLegendaryEncounter(_worldId, _locationId)) _legendaryReveal.PlayDiscovery();
                if (_respawn != null) _respawn.SetCheckpoint(_checkpoint);
            }
            else if (!tapped && _chest == null && _respawn != null) _respawn.ReturnToCheckpoint();
            else if (_chest != null)
            {
                // A chest that could not open (for example a failed save) tries again shortly instead of
                // staying shut until the player walks away and back. Collected chests never reach here.
                _handled = false;
                _retryAt = Time.unscaledTime + _chestRetrySeconds;
            }
            return entered;
        }
    }
}
