using UnityEngine;
using UnityEngine.InputSystem;

namespace Aevareth.UI
{
    /// <summary>Combines authored touch buttons with keyboard controls.</summary>
    public sealed class PlatformerTouchControls : MonoBehaviour
    {
        [SerializeField] private WorldMapScreen _owner;
        [SerializeField] private PlatformerMotor _motor;
        [SerializeField] private PlatformerTouchButton _left, _right, _jump;
        [SerializeField] private CanvasGroup _presentation;
        private bool _focused = true, _blocked, _waitForKeyboardRelease;
        private float _visibleAlpha;
        private bool _visibleInteractable, _visibleRaycasts;
        private bool Blocked => _owner != null && (_owner.IsModalOpen || _owner.IsLoading || _owner.IsTravelling);
        public void BindOwner(WorldMapScreen owner) => _owner = owner;
        internal Rigidbody2D PlayerBody => _motor != null ? _motor.GetComponent<Rigidbody2D>() : null;

        public void CancelHeldInput()
        {
            ClearButtons();
            _waitForKeyboardRelease = true;
            if (_motor != null) _motor.ClearInput();
        }

        private void OnEnable()
        {
            if (_presentation != null)
            {
                _visibleAlpha = _presentation.alpha;
                _visibleInteractable = _presentation.interactable;
                _visibleRaycasts = _presentation.blocksRaycasts;
            }
            _blocked = Blocked;
            ApplyModalState();
            if (_motor != null) _motor.SetInputEnabled(!_blocked);
            if (_jump != null) _jump.Pressed += Jump;
        }

        private void OnDisable()
        {
            if (_jump != null) _jump.Pressed -= Jump;
            ClearButtons();
            if (_motor != null) _motor.SetInputEnabled(false);
            _blocked = false;
            ApplyModalState();
        }

        private void OnApplicationFocus(bool focused)
        {
            _focused = focused;
            if (focused) return;
            ClearButtons();
            if (_motor != null) _motor.SetMove(0f);
        }

        private void Update()
        {
            if (_motor == null) return;
            bool blocked = Blocked;
            if (blocked != _blocked)
            {
                _blocked = blocked;
                if (blocked) ClearButtons();
                _motor.SetInputEnabled(!blocked);
                ApplyModalState();
            }
            if (_blocked) return;
            var keyboard = Keyboard.current;
            bool keyboardHeld = keyboard != null && (keyboard.leftArrowKey.isPressed || keyboard.aKey.isPressed ||
                keyboard.rightArrowKey.isPressed || keyboard.dKey.isPressed || keyboard.spaceKey.isPressed || keyboard.upArrowKey.isPressed);
            if (_waitForKeyboardRelease && !keyboardHeld) _waitForKeyboardRelease = false;
            bool keyboardEnabled = !_waitForKeyboardRelease && keyboard != null;
            _motor.SetMove(ReadMove(keyboard, keyboardEnabled));
            if (_focused && keyboardEnabled && (keyboard.spaceKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame))
                _motor.RequestJump();
        }

        private float ReadMove(Keyboard keyboard, bool keyboardEnabled)
        {
            bool left = _focused && ((_left != null && _left.IsPressed) ||
                (keyboardEnabled && (keyboard.leftArrowKey.isPressed || keyboard.aKey.isPressed)));
            bool right = _focused && ((_right != null && _right.IsPressed) ||
                (keyboardEnabled && (keyboard.rightArrowKey.isPressed || keyboard.dKey.isPressed)));
            return (right ? 1f : 0f) - (left ? 1f : 0f);
        }

        private void Jump()
        {
            if (!_focused || Blocked || _motor == null) return;
            var keyboard = Keyboard.current;
            _motor.SetMove(ReadMove(keyboard, !_waitForKeyboardRelease && keyboard != null));
            _motor.RequestJump();
        }
        private void ClearButtons() { _left?.Clear(); _right?.Clear(); _jump?.Clear(); }

        private void ApplyModalState()
        {
            if (_presentation == null) return;
            _presentation.alpha = _blocked ? 0f : _visibleAlpha;
            _presentation.interactable = !_blocked && _visibleInteractable;
            _presentation.blocksRaycasts = !_blocked && _visibleRaycasts;
        }
    }
}
