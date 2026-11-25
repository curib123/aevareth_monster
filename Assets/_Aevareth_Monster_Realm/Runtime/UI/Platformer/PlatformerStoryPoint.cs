using Aevareth.Adventure;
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
        [Tooltip("Optional. Where opening the course on this location places the character instead of the checkpoint.")]
        [SerializeField] private Transform _entry;
        [SerializeField] private string _worldId;
        [SerializeField] private string _locationId;
        [SerializeField] private string _alternativeLocationId;
        [SerializeField] private PlatformerTreasureChest _chest;
        [SerializeField] private PlatformerLegendaryReveal _legendaryReveal;
        [SerializeField] private SpriteRenderer _tapArtwork;
        [SerializeField] private GameObject _practiceSign;
        [SerializeField] private bool _passage;
        [SerializeField] private TextMesh _passageLabel, _passageLabelShadow;
        [SerializeField] private Color _passageReadyColor = new Color(.79f, 1f, .85f);
        [SerializeField] private Color _passageLockedColor = new Color(1f, .84f, .65f);
        [SerializeField, Min(.1f)] private float _interactionDistance = 2.4f;
        [SerializeField] private bool _onlyWhenAvailable;
        [SerializeField] private bool _tapToInteract;
        [SerializeField, Min(0f)] private float _chestRetrySeconds = 1.5f;
        [SerializeField, Min(0.1f)] private float _closedRetrySeconds = .5f;
        private bool _handled;
        private float _retryAt;
        private bool _inDiscovery;
        private string _scenarioSpawnId, _discoveryLocationId;

        /// <summary>The presentation's actor binding is the single authored authority for this trigger's scenario role.</summary>
        internal void BindScenarioSpawn(string spawnId)
        {
            if (_scenarioSpawnId == spawnId) return;
            CancelDiscovery();
            _scenarioSpawnId = spawnId;
            _handled = false;
        }

        private bool PracticeSignShown => _practiceSign != null && _practiceSign.activeInHierarchy;
        private bool WithinInteractionRange => _player != null &&
            Vector2.Distance(_player.position, GuidePosition) <= _interactionDistance;
        public bool RequiresTap => _passage || _tapToInteract || _chest != null || _legendaryReveal != null || PracticeSignShown;

        private WorldProgress _lastPassageProgress;
        private bool _passageLabelBound, _lastPassageInRange, _lastPassageTravelling;

        private void LateUpdate()
        {
            if (!_passage || _owner == null || _passageLabel == null) return;
            bool near = WithinInteractionRange;
            bool travelling = _owner.IsTravelling;
            var progress = _owner.PlatformerProgress;
            if (_passageLabelBound && ReferenceEquals(progress, _lastPassageProgress) &&
                near == _lastPassageInRange && travelling == _lastPassageTravelling) return;
            if (!_owner.TryDescribePlatformerPassage(_worldId, _locationId, out string destination, out var status)) return;
            _passageLabelBound = true;
            _lastPassageProgress = progress;
            _lastPassageInRange = near;
            _lastPassageTravelling = travelling;
            string hint = status == WorldMapScreen.PassageStatus.Crossing ? "Entering..." :
                status == WorldMapScreen.PassageStatus.Locked ? "Locked" :
                status == WorldMapScreen.PassageStatus.Unavailable ? "Unavailable" :
                !near ? string.Empty : status == WorldMapScreen.PassageStatus.Finish ? "Tap / click to complete" : "Tap / click to travel";
            string text = destination + (hint.Length > 0 ? "\n" + hint : string.Empty);
            _passageLabel.text = text;
            _passageLabel.color = status == WorldMapScreen.PassageStatus.Ready || status == WorldMapScreen.PassageStatus.Finish ||
                status == WorldMapScreen.PassageStatus.Crossing ?
                _passageReadyColor : _passageLockedColor;
            if (_passageLabelShadow != null) _passageLabelShadow.text = text;
        }

        internal bool ContainsTap(Camera camera, Vector2 screenPosition)
        {
            if (!RequiresTap || !isActiveAndEnabled || (_passage || _tapToInteract) && !WithinInteractionRange ||
                camera == null || _tapArtwork == null ||
                !_tapArtwork.enabled || !_tapArtwork.gameObject.activeInHierarchy ||
                !TryGetComponent<BoxCollider2D>(out var hitbox) || !hitbox.enabled || !hitbox.isTrigger) return false;
            Vector3 position = camera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y,
                _tapArtwork.transform.position.z - camera.transform.position.z));
            if (_passage || _tapToInteract)
            {
                Bounds art = _tapArtwork.bounds;
                if (art.Contains(new Vector3(position.x, position.y, art.center.z))) return true;
            }
            Vector3 scale = hitbox.transform.lossyScale;
            if (Mathf.Abs(scale.x) < .0001f || Mathf.Abs(scale.y) < .0001f) return false;
            Vector2 local = (Vector2)hitbox.transform.InverseTransformPoint(position) - hitbox.offset;
            Vector2 padding = new Vector2(.15f / Mathf.Abs(scale.x), .15f / Mathf.Abs(scale.y));
            Vector2 half = hitbox.size * .5f + padding;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y;
        }

        /// <summary>Deliberate nearby input activates the authored interaction.</summary>
        public bool TryTap()
        {
            if (!RequiresTap || !isActiveAndEnabled || _inDiscovery || !WithinInteractionRange) return false;
            if (!_passage) return TryActivate(true);
            if (_tapArtwork == null || !_tapArtwork.enabled || !_tapArtwork.gameObject.activeInHierarchy ||
                _owner == null || !_owner.TryUsePlatformerPassage(_worldId, _locationId)) return false;
            if (!_owner.IsTravelling) _respawn?.SetCheckpoint(_checkpoint);
            _player.GetComponent<PlatformerAvatar>()?.PlayInteraction();
            return true;
        }

        public void BindOwner(WorldMapScreen owner)
        {
            if (_owner != owner) { CancelDiscovery(); _handled = false; }
            _owner = owner;
            _passageLabelBound = false;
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

        internal bool HasCheckpoint => _player != null && _respawn != null && _checkpoint != null;

        public bool RestoreCheckpoint() => RestoreAt(_checkpoint);

        // Opening the course on this location starts at its authored first respawn; walking onto the location still saves its checkpoint.
        public bool RestoreEntry() => RestoreAt(_entry != null ? _entry : _checkpoint);

        private bool RestoreAt(Transform at)
        {
            if (!HasCheckpoint) return false;
            var position = at.position;
            _player.linearVelocity = Vector2.zero;
            _player.angularVelocity = 0f;
            _player.transform.position = new Vector3(position.x, position.y, _player.transform.position.z);
            _player.position = position;
            _respawn.SetCheckpoint(at);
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
        private void OnDisable() { CancelDiscovery(); _handled = false; }

        private void CancelDiscovery()
        {
            if (!_inDiscovery) return;
            _inDiscovery = false;
            _legendaryReveal?.CancelDiscovery();
            if (_owner == null) return;
            _owner.EndPlatformerDiscovery(this);
            _owner.CancelPlatformerLegendaryReveal(_worldId, _discoveryLocationId ?? _locationId);
            _discoveryLocationId = null;
        }

        private void TryEnter(Collider2D other)
        {
            if (RequiresTap || _player == null || other.attachedRigidbody != _player) return;
            TryActivate(false);
        }

        private bool TryActivate(bool tapped)
        {
            if ((!tapped && _handled) || _inDiscovery || Time.unscaledTime < _retryAt || _owner == null || !_owner.CanProcessPlatformerStory ||
                _owner.CurrentMap == null || string.IsNullOrWhiteSpace(_worldId) ||
                !string.Equals(_owner.CurrentMap.Id, _worldId, System.StringComparison.Ordinal) ||
                _player == null || string.IsNullOrWhiteSpace(_locationId)) return false;
            string locationId = _locationId, alternativeLocationId = _alternativeLocationId;
            bool scenarioActor = _owner.PlatformerScenariosEnabled && !string.IsNullOrEmpty(_scenarioSpawnId);
            if (scenarioActor)
            {
                var spawn = _owner.GetPlatformerSpawnDefinition(_scenarioSpawnId);
                if (spawn == null || !Matches(_worldId, spawn.LocationId) ||
                    !_owner.TryGetPlatformerActorState(_worldId, spawn.LocationId, _scenarioSpawnId, out bool scenarioVisible, out bool scenarioNeeded) ||
                    !scenarioVisible || !scenarioNeeded) return false;
                locationId = spawn.LocationId; alternativeLocationId = null;
            }
            else if (_onlyWhenAvailable && (!_owner.TryGetPlatformerActorState(_worldId, _locationId, out bool visible, out _) || !visible)) return false;
            if (!scenarioActor && tapped && PracticeSignShown) return _owner.TryPracticePlatformerReserve(_locationId);
            if (tapped && _legendaryReveal != null)
            {
                if (!_owner.TryCommitPlatformerLegendaryEncounter(_worldId, locationId)) return false;
                if (!_owner.BeginPlatformerDiscovery(this)) return false;
                _inDiscovery = true;
                _discoveryLocationId = locationId;
                _handled = true;
                _player.GetComponent<PlatformerAvatar>()?.PlayInteraction();
                if (_respawn != null) _respawn.SetCheckpoint(_checkpoint);
                if (!_legendaryReveal.PlayDiscovery(() =>
                    {
                        _inDiscovery = false;
                        _owner.EndPlatformerDiscovery(this);
                        _owner.PresentPlatformerLegendaryEncounter(_worldId, locationId);
                        _discoveryLocationId = null;
                    }, CancelDiscovery))
                {
                    CancelDiscovery();
                    return false;
                }
                return true;
            }
            _handled = true;
            bool interaction = !scenarioActor && _chest != null && !_owner.IsPlatformerTreasureCollected(_worldId, _locationId);
            bool closed = false;
            bool entered = !scenarioActor && _chest != null ? _chest.TryOpen() : _owner.TryEnterPlatformerLocation(locationId, alternativeLocationId, out interaction, out closed);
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
