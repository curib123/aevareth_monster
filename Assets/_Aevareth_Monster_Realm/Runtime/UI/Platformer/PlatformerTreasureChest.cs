using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Plays the authored chest presentation after the existing treasure event is saved.</summary>
    public sealed class PlatformerTreasureChest : MonoBehaviour
    {
        [SerializeField] private Animator _animator;
        [SerializeField] private PlatformerDiscoveryMotion _motion;
        private WorldMapScreen _owner;
        private string _worldId, _locationId;
        private static readonly int Open = Animator.StringToHash("Open");
        private bool _opening;

        internal void Bind(WorldMapScreen owner, string worldId, string locationId)
        {
            if (_owner != owner || _worldId != worldId || _locationId != locationId) CancelOpening();
            _owner = owner; _worldId = worldId; _locationId = locationId;
            if (isActiveAndEnabled) RefreshSavedState();
        }

        private void OnEnable() => RefreshSavedState();

        private void RefreshSavedState()
        {
            if (_owner == null || _opening) return;
            bool open = _owner.IsPlatformerTreasureCollected(_worldId, _locationId);
            _motion?.SetSettled(open);
            if (_animator != null)
            {
                _animator.SetBool(Open, open);
                _animator.Play(open ? "Opened" : "Idle", 0, 0f);
            }
        }

        internal bool TryOpen()
        {
            if (_opening || _owner == null || !_owner.TryCollectPlatformerTreasureIcons(_locationId, out bool collected,
                    out string title, out string rewards, out Sprite[] icons, out string[] labels))
                return false;
            if (!collected)
            {
                RefreshSavedState();
                return true;
            }
            if (_motion != null && _owner.BeginPlatformerDiscovery(this))
            {
                _opening = true;
                if (_motion.PlayReaction(() =>
                    {
                        if (_animator != null) _animator.SetBool(Open, true);
                        _motion.SetSettled(true);
                    }, () =>
                    {
                        _opening = false;
                        _owner.EndPlatformerDiscovery(this);
                        _owner.ShowPlatformerTreasureDialogue(title, rewards, icons, labels);
                    }, CancelOpening)) return true;
                _opening = false;
                _owner.EndPlatformerDiscovery(this);
            }
            if (_animator != null)
            {
                _animator.SetBool(Open, true);
                if (AevarethUiPreferences.ReducedMotion) _animator.Play("Opened", 0, 0f);
            }
            _motion?.SetSettled(true);
            AevarethUiRuntime.PlayCue("sfx_world_treasure_open");
            _owner.ShowPlatformerTreasureDialogue(title, rewards, icons, labels);
            return true;
        }

        private void CancelOpening()
        {
            if (!_opening) return;
            _opening = false;
            _motion?.CancelReaction();
            _owner?.EndPlatformerDiscovery(this);
            if (isActiveAndEnabled) RefreshSavedState();
        }

        private void OnDisable() => CancelOpening();
    }
}
