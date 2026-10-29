using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Returns the adventurer to an authored safe point after a fall.</summary>
    public sealed class PlatformerRespawn : MonoBehaviour
    {
        [SerializeField] private Rigidbody2D _player;
        [SerializeField] private Transform _spawn;
        [SerializeField] private float _fallHeight = -5f;

        public void SetCheckpoint(Transform checkpoint)
        {
            if (checkpoint != null) _spawn = checkpoint;
        }

        private void FixedUpdate()
        {
            if (_player == null || _spawn == null || _player.position.y >= _fallHeight) return;
            _player.linearVelocity = Vector2.zero;
            _player.angularVelocity = 0f;
            _player.position = _spawn.position;
        }
    }
}
