using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Applies the existing adventurer poses to the physical player.</summary>
    public sealed class PlatformerAvatar : MonoBehaviour
    {
        [SerializeField] private Rigidbody2D _body;
        [SerializeField] private ExplorationAvatarView _view;

        private void OnEnable()
        {
            if (_view == null) return;
            var app = AppRoot.Instance;
            _view.Configure(app != null ? app.Profile.CharacterId : "wanderer");
            _view.SetFacing(NodeFacing.Right);
        }

        private void Update()
        {
            if (_body == null || _view == null) return;
            float speed = _body.linearVelocity.x;
            if (Mathf.Abs(speed) > 0.05f)
                _view.SetFacing(speed < 0f ? NodeFacing.Left : NodeFacing.Right);
            _view.SetWalking(Mathf.Abs(speed) > 0.05f);
        }

        private void OnDisable()
        {
            if (_view != null) _view.SetWalking(false);
        }
    }
}
