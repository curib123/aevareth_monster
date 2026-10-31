using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Plays the authored chest presentation after the existing treasure event is saved.</summary>
    public sealed class PlatformerTreasureChest : MonoBehaviour
    {
        [SerializeField] private Animator _animator;
        [SerializeField] private PlatformerRewardPanel _rewardPanel;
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
            if (_owner == null || !_owner.TryCollectPlatformerTreasureWithAmounts(_locationId, out bool collected,
                    out string title, out string rewards, out var amounts))
                return false;
            if (_animator != null)
            {
                _animator.SetBool(Open, true);
                if (!collected) _animator.Play("Opened", 0, 0f);
            }
            if (collected && _rewardPanel != null) _rewardPanel.Show(title, rewards, amounts);
            return true;
        }
    }
}
