using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Aevareth.UI
{
    /// <summary>Binds an authored platformer course to the existing adventure screen.</summary>
    public sealed class PlatformerAdventureView : MonoBehaviour
    {
        [SerializeField] private WorldMapScreen _owner;
        [SerializeField] private PlatformerTouchControls _controls;
        [SerializeField] private PlatformerCamera _camera;
        [SerializeField] private PlatformerStoryPoint[] _storyPoints = Array.Empty<PlatformerStoryPoint>();
        [SerializeField] private string _placeholderWorldId, _placeholderEntryId;
        [FormerlySerializedAs("_locationsButton"), SerializeField] private Button _homeButton;
        [SerializeField] private Button _worldsButton, _journalButton;
        [SerializeField] private Button _pauseButton, _pauseBackdropButton, _codexButton;
        [SerializeField] private GameObject _pauseRoot;
        [SerializeField] private PlatformerObjectivePanel _objectivePanel;
        [SerializeField] private GameObject _feedbackRoot;
        [SerializeField] private Text _feedbackLabel;
        [SerializeField] private PlatformerRewardPanel _rewardPanel;
        [SerializeField] private float _feedbackSeconds = 5f;
        private Coroutine _feedbackRoutine;
        private bool _paused;
        private float _previousTimeScale;

        public Camera CourseCamera => _camera != null ? _camera.GetComponent<Camera>() : null;
        public bool IsRewardOpen => _rewardPanel != null && _rewardPanel.IsOpen;
        public bool IsPauseOpen => _paused;

        private void OnEnable()
        {
            Bind(_owner);
            if (_homeButton != null) _homeButton.onClick.AddListener(OpenHome);
            if (_worldsButton != null) _worldsButton.onClick.AddListener(OpenWorlds);
            if (_journalButton != null) _journalButton.onClick.AddListener(OpenJournal);
            if (_pauseButton != null) _pauseButton.onClick.AddListener(OpenPause);
            if (_pauseBackdropButton != null) _pauseBackdropButton.onClick.AddListener(ClosePause);
            if (_codexButton != null) _codexButton.onClick.AddListener(OpenCodex);
        }

        public void Bind(WorldMapScreen owner)
        {
            if (_owner != null && _owner != owner) _owner.UnregisterPlatformerView(this);
            _owner = owner;
            GetComponent<PlatformerStoryPresentation>()?.BindOwner(owner);
            if (isActiveAndEnabled && owner != null) owner.RegisterPlatformerView(this);
            if (_controls != null) _controls.BindOwner(owner);
            if (_objectivePanel != null) _objectivePanel.Bind(owner);
            if (_storyPoints == null) return;
            foreach (var point in _storyPoints)
                if (point != null) point.BindOwner(owner);
        }

        private void OnDisable()
        {
            ClosePause();
            if (_homeButton != null) _homeButton.onClick.RemoveListener(OpenHome);
            if (_worldsButton != null) _worldsButton.onClick.RemoveListener(OpenWorlds);
            if (_journalButton != null) _journalButton.onClick.RemoveListener(OpenJournal);
            if (_pauseButton != null) _pauseButton.onClick.RemoveListener(OpenPause);
            if (_pauseBackdropButton != null) _pauseBackdropButton.onClick.RemoveListener(ClosePause);
            if (_codexButton != null) _codexButton.onClick.RemoveListener(OpenCodex);
            if (_owner != null) _owner.UnregisterPlatformerView(this);
            if (_feedbackRoutine != null) StopCoroutine(_feedbackRoutine);
            _feedbackRoutine = null;
            if (_feedbackRoot != null) _feedbackRoot.SetActive(false);
            if (_rewardPanel != null) _rewardPanel.Close();
        }

        private void Update()
        {
            if (_paused && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                ClosePause();
        }

        private void OpenPause()
        {
            if (_paused || _pauseRoot == null || _owner == null || _owner.IsLoading ||
                _owner.IsTravelling || _owner.IsModalOpen) return;
            _controls?.CancelHeldInput();
            _previousTimeScale = Time.timeScale;
            _paused = true;
            Time.timeScale = 0f;
            _pauseRoot.SetActive(true);
            if (EventSystem.current != null && _homeButton != null)
                EventSystem.current.SetSelectedGameObject(_homeButton.gameObject);
        }

        private void ClosePause()
        {
            if (!_paused) return;
            _paused = false;
            Time.timeScale = _previousTimeScale;
            if (_pauseRoot != null) _pauseRoot.SetActive(false);
            if (isActiveAndEnabled) RestoreFocus();
        }

        private void OpenHome() { ClosePause(); _owner?.GoHome(); }
        private void OpenWorlds() { ClosePause(); _owner?.ShowWorldMap(); }
        private void OpenCodex() { ClosePause(); _owner?.OpenCodex(); }
        private void OpenJournal() => _owner?.ShowMapDetails();
        public void RefreshObjective() => _objectivePanel?.Refresh();

        public void RestoreFocus()
        {
            var button = _pauseButton != null ? _pauseButton : _worldsButton;
            if (EventSystem.current != null && button != null)
                EventSystem.current.SetSelectedGameObject(button.gameObject);
        }

        public bool SupportsLocation(string worldId, string locationId)
        {
            if (!string.IsNullOrWhiteSpace(_placeholderWorldId) && worldId == _placeholderWorldId && locationId == _placeholderEntryId)
                return true;
            if (_storyPoints == null) return false;
            foreach (var point in _storyPoints)
                if (point != null && point.Matches(worldId, locationId)) return true;
            return false;
        }

        public void ShowFeedback(string message)
        {
            if (_feedbackRoot == null || _feedbackLabel == null) return;
            if (_feedbackRoutine != null) StopCoroutine(_feedbackRoutine);
            _feedbackLabel.text = message;
            _feedbackRoot.SetActive(!string.IsNullOrWhiteSpace(message));
            _feedbackRoutine = _feedbackRoot.activeSelf && isActiveAndEnabled
                ? StartCoroutine(HideFeedback()) : null;
        }

        private IEnumerator HideFeedback()
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, _feedbackSeconds));
            if (_feedbackRoot != null) _feedbackRoot.SetActive(false);
            _feedbackRoutine = null;
        }

        internal bool TryGetPlayerPosition(out Vector2 position)
        {
            var body = _controls != null ? _controls.PlayerBody : null;
            position = body != null ? body.position : default;
            return body != null;
        }

        internal void RestoreBattlePosition(Vector2 position)
        {
            var body = _controls != null ? _controls.PlayerBody : null;
            if (body == null) return;
            _controls.CancelHeldInput();
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            body.transform.position = new Vector3(position.x, position.y, body.transform.position.z);
            body.position = position;
            Physics2D.SyncTransforms();
            if (_owner != null && _storyPoints != null && _owner.TryGetPlatformerLocation(out string worldId, out string locationId))
                foreach (var point in _storyPoints)
                    if (point != null && point.Matches(worldId, locationId)) point.SuppressReturnUntilExit(body);
            if (_camera != null) _camera.SnapToTarget();
            foreach (var parallax in GetComponentsInChildren<PlatformerParallax>()) parallax.RebaseCamera();
        }

        public bool TryRestoreSavedLocation()
        {
            if (_owner == null || _storyPoints == null ||
                !_owner.TryGetPlatformerLocation(out string worldId, out string locationId)) return false;
            if (!string.IsNullOrWhiteSpace(_placeholderWorldId) && worldId == _placeholderWorldId && locationId == _placeholderEntryId)
                return true;
            foreach (var point in _storyPoints)
            {
                if (point == null || !point.Matches(worldId, locationId)) continue;
                if (!point.RestoreCheckpoint()) return false;
                if (_camera != null) _camera.SnapToTarget();
                return true;
            }
            return false;
        }
    }
}
