using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Plays the authored chest presentation after the existing treasure event is saved.</summary>
    public sealed class PlatformerTreasureChest : MonoBehaviour
    {
        [SerializeField] private Animator _animator;
        private WorldMapScreen _owner;
        private string _worldId, _locationId;
        private static readonly int Open = Animator.StringToHash("Open");

        internal void Bind(WorldMapScreen owner, string worldId, string locationId)
        {
            _owner = owner; _worldId = worldId; _locationId = locationId;
            if (isActiveAndEnabled) RefreshSavedState();
        }

        private void OnEnable() => RefreshSavedState();

        private void RefreshSavedState()
        {
            if (_animator == null || _owner == null) return;
            bool open = _owner.IsPlatformerTreasureCollected(_worldId, _locationId);
            _animator.SetBool(Open, open);
            _animator.Play(open ? "Opened" : "Idle", 0, 0f);
        }

        internal bool TryOpen()
        {
            if (_owner == null || !_owner.TryCollectPlatformerTreasureIcons(_locationId, out bool collected,
                    out string title, out string rewards, out Sprite[] icons, out string[] labels))
                return false;
            if (_animator != null)
            {
                _animator.SetBool(Open, true);
                if (!collected) _animator.Play("Opened", 0, 0f);
            }
            if (collected)
            {
                AevarethUiRuntime.PlayCue("sfx_world_treasure_open");
                _owner.ShowPlatformerTreasureDialogue(title, rewards, icons, labels);
            }
            return true;
        }
    }
}
