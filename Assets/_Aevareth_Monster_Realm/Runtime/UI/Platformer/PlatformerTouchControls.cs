using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using System.Collections.Generic;

namespace Aevareth.UI
{
    /// <summary>Combines the authored gesture surface with keyboard controls.</summary>
    public sealed class PlatformerTouchControls : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
    {
        [SerializeField] private WorldMapScreen _owner;
        [SerializeField] private PlatformerMotor _motor;
        [SerializeField] private PlatformerTouchButton _left, _right, _jump;
        [SerializeField] private PlatformerTouchButton _up, _down;
        [SerializeField] private CanvasGroup _presentation;
        [SerializeField] private Camera _camera;
        [SerializeField] private PlatformerStoryPoint[] _tapTargets = System.Array.Empty<PlatformerStoryPoint>();
        [SerializeField, Min(.05f)] private float _holdSeconds = .4f;
        [SerializeField, Min(.01f)] private float _tapStepSeconds = .16f;
        [SerializeField, Range(.01f, .5f)] private float _swipeScreenFraction = .08f;
        [SerializeField, Range(0f, .3f)] private float _jumpClearanceScreenFraction = .03f;
        [SerializeField, Min(.05f)] private float _repeatTapSeconds = .35f;
        private sealed class Gesture
        {
            public Vector2 Start;
            public float Started, Direction, Climb;
            public bool Jump, Swiped;
            public PlatformerStoryPoint Target;
        }
        private readonly Dictionary<int, Gesture> _gestures = new Dictionary<int, Gesture>();
        private float _stepUntil, _stepDirection, _lastTapTime = -10f, _lastTapDirection;
        private bool _stepRunning;
        private bool _focused = true, _blocked, _waitForKeyboardRelease;
        private float _visibleAlpha;
        private bool _visibleInteractable, _visibleRaycasts;
        private bool Blocked => _owner != null && (_owner.IsModalOpen || _owner.IsLoading || _owner.IsTravelling);
        public void BindOwner(WorldMapScreen owner) => _owner = owner;
        internal Rigidbody2D PlayerBody => _motor != null ? _motor.Body : null;
        internal PlatformerMotor.Movement PerformedMovement => _motor != null ? _motor.PerformedMovement : PlatformerMotor.Movement.None;

        public void CancelHeldInput()
        {
            ClearButtons();
            ClearGestures();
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
            if (_blocked) CancelHeldInput();
            ApplyModalState();
            if (_motor != null) _motor.SetInputEnabled(!_blocked);
            if (_jump != null) _jump.Pressed += Jump;
        }

        private void OnDisable()
        {
            if (_jump != null) _jump.Pressed -= Jump;
            CancelHeldInput();
            if (_motor != null) _motor.SetInputEnabled(false);
            _blocked = false;
            ApplyModalState();
        }

        private void OnApplicationFocus(bool focused)
        {
            _focused = focused;
            if (focused) return;
            CancelHeldInput();
        }

        private void Update()
        {
            if (_motor == null) return;
            bool blocked = Blocked;
            if (blocked != _blocked)
            {
                _blocked = blocked;
                if (blocked) CancelHeldInput();
                _motor.SetInputEnabled(!blocked);
                ApplyModalState();
            }
            if (_blocked) return;
            var keyboard = Keyboard.current;
            bool keyboardHeld = keyboard != null && (keyboard.leftArrowKey.isPressed || keyboard.aKey.isPressed ||
                keyboard.rightArrowKey.isPressed || keyboard.dKey.isPressed || keyboard.spaceKey.isPressed ||
                keyboard.upArrowKey.isPressed || keyboard.downArrowKey.isPressed || keyboard.wKey.isPressed || keyboard.sKey.isPressed ||
                keyboard.shiftKey.isPressed || keyboard.ctrlKey.isPressed);
            if (_waitForKeyboardRelease && !keyboardHeld) _waitForKeyboardRelease = false;
            bool keyboardEnabled = !_waitForKeyboardRelease && keyboard != null;
            float touchMove = 0f;
            float touchClimb = 0f;
            bool running = _stepRunning && Time.unscaledTime < _stepUntil;
            foreach (var gesture in _gestures.Values)
            {
                if (gesture.Target != null && !gesture.Swiped && Time.unscaledTime - gesture.Started < _holdSeconds) continue;
                if (gesture.Climb != 0f) { touchClimb += gesture.Climb; continue; }
                if (gesture.Swiped || gesture.Jump) continue;
                touchMove += gesture.Direction;
                if (Time.unscaledTime - gesture.Started >= _holdSeconds) running = true;
            }
            if (touchMove == 0f && Time.unscaledTime < _stepUntil) touchMove = _stepDirection;
            float move = ReadMove(keyboard, keyboardEnabled);
            _motor.SetMove(Mathf.Clamp(move + touchMove, -1f, 1f));
            _motor.SetRunning(running || _focused && keyboardEnabled && keyboard.shiftKey.isPressed);
            if (_focused && keyboardEnabled && keyboard.ctrlKey.wasPressedThisFrame)
                _motor.RequestSlide(move);
            float vertical = (_up != null && _up.IsPressed ? 1f : 0f) -
                             (_down != null && _down.IsPressed ? 1f : 0f);
            if (_focused && keyboardEnabled)
            {
                if (keyboard.upArrowKey.isPressed || keyboard.wKey.isPressed) vertical += 1f;
                if (keyboard.downArrowKey.isPressed || keyboard.sKey.isPressed) vertical -= 1f;
            }
            _motor.SetVertical(Mathf.Clamp(vertical + touchClimb, -1f, 1f));
            if (_focused && keyboardEnabled && (keyboard.spaceKey.wasPressedThisFrame ||
                (!_motor.NearLadder && keyboard.upArrowKey.wasPressedThisFrame)))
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
        private void ClearButtons() { _left?.Clear(); _right?.Clear(); _jump?.Clear(); _up?.Clear(); _down?.Clear(); }

        private PlatformerStoryPoint FindTapTarget(Vector2 position)
        {
            if (_tapTargets == null) return null;
            foreach (var target in _tapTargets)
                if (target != null && target.ContainsTap(_camera, position)) return target;
            return null;
        }

        private bool OverOtherControl(PointerEventData eventData)
        {
            var hit = eventData.pointerCurrentRaycast.gameObject;
            var receiver = hit != null ? ExecuteEvents.GetEventHandler<IPointerDownHandler>(hit) : null;
            return receiver != null && receiver != gameObject;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || !_focused || Blocked ||
                _motor == null || OverOtherControl(eventData) || _gestures.ContainsKey(eventData.pointerId)) return;
            var body = _motor.Body;
            Vector3 player = body.transform.position;
            var collider = body.GetComponent<Collider2D>();
            if (collider != null && collider.isActiveAndEnabled) player.y = collider.bounds.max.y;
            player = _camera != null ? _camera.WorldToScreenPoint(player) :
                new Vector3(Screen.width * .5f, Screen.height * .5f, 0f);
            bool jump = eventData.position.y > player.y + Screen.height * _jumpClearanceScreenFraction;
            _gestures.Add(eventData.pointerId, new Gesture
            {
                Start = eventData.position,
                Started = Time.unscaledTime,
                Jump = jump,
                Direction = eventData.position.x < Screen.width * .5f ? -1f : 1f,
                Target = FindTapTarget(eventData.position)
            });
            _stepUntil = 0f;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_focused || Blocked || _motor == null || !_gestures.TryGetValue(eventData.pointerId, out var gesture) || gesture.Swiped) return;
            Vector2 delta = eventData.position - gesture.Start;
            if (_motor.NearLadder && Mathf.Abs(delta.y) > Screen.height * _swipeScreenFraction &&
                Mathf.Abs(delta.y) > Mathf.Abs(delta.x))
            {
                gesture.Climb = Mathf.Sign(delta.y);
                gesture.Swiped = true;
                return;
            }
            if (Mathf.Abs(delta.x) < Screen.width * _swipeScreenFraction || Mathf.Abs(delta.x) <= Mathf.Abs(delta.y)) return;
            gesture.Swiped = true;
            _motor.RequestSlide(delta.x);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_gestures.TryGetValue(eventData.pointerId, out var gesture)) return;
            _gestures.Remove(eventData.pointerId);
            if (!_focused || Blocked || _motor == null || gesture.Swiped || OverOtherControl(eventData)) return;
            float now = Time.unscaledTime;
            if (gesture.Target != null && now - gesture.Started < _holdSeconds &&
                Vector2.Distance(eventData.position, gesture.Start) < Screen.height * .025f)
            {
                if (gesture.Target.ContainsTap(_camera, eventData.position)) gesture.Target.TryTap();
                return;
            }
            if (gesture.Jump)
            {
                _motor.RequestJump();
                return;
            }
            if (now - gesture.Started >= _holdSeconds) return;
            _stepDirection = gesture.Direction;
            _stepUntil = now + _tapStepSeconds;
            _stepRunning = gesture.Direction == _lastTapDirection && now - _lastTapTime <= _repeatTapSeconds;
            _lastTapDirection = gesture.Direction;
            _lastTapTime = now;
        }

        private void ClearGestures()
        {
            _gestures.Clear();
            _stepUntil = 0f;
            _stepRunning = false;
            _lastTapTime = -10f;
        }

        private void ApplyModalState()
        {
            if (_presentation == null) return;
            _presentation.alpha = _blocked ? 0f : _visibleAlpha;
            _presentation.interactable = !_blocked && _visibleInteractable;
            _presentation.blocksRaycasts = !_blocked && _visibleRaycasts;
        }
    }
}
