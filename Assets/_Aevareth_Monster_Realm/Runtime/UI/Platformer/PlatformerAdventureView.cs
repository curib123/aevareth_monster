using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;
using UnityEngine.EventSystems;

namespace Aevareth.UI
{
    /// <summary>Binds an authored platformer course to the existing adventure screen.</summary>
    public sealed class PlatformerAdventureView : MonoBehaviour
    {
        [SerializeField] private WorldMapScreen _owner;
        [SerializeField] private PlatformerTouchControls _controls;
        [SerializeField] private PlatformerCamera _camera;
        [SerializeField] private PlatformerStoryPoint[] _storyPoints = Array.Empty<PlatformerStoryPoint>();
        [FormerlySerializedAs("_locationsButton"), SerializeField] private Button _homeButton;
        [SerializeField] private Button _worldsButton, _journalButton;
        [SerializeField] private GameObject _feedbackRoot;
        [SerializeField] private Text _feedbackLabel;
        [SerializeField] private PlatformerRewardPanel _rewardPanel;
        [SerializeField] private float _feedbackSeconds = 5f;
        private Coroutine _feedbackRoutine;

        public Camera CourseCamera => _camera != null ? _camera.GetComponent<Camera>() : null;
        public bool IsRewardOpen => _rewardPanel != null && _rewardPanel.IsOpen;

        private void OnEnable()
        {
            Bind(_owner);
            if (_homeButton != null) _homeButton.onClick.AddListener(OpenHome);
            if (_worldsButton != null) _worldsButton.onClick.AddListener(OpenWorlds);
            if (_journalButton != null) _journalButton.onClick.AddListener(OpenJournal);
        }

        public void Bind(WorldMapScreen owner)
        {
            if (_owner != null && _owner != owner) _owner.UnregisterPlatformerView(this);
            _owner = owner;
            if (isActiveAndEnabled && owner != null) owner.RegisterPlatformerView(this);
            if (_controls != null) _controls.BindOwner(owner);
            if (_storyPoints == null) return;
            foreach (var point in _storyPoints)
                if (point != null) point.BindOwner(owner);
        }

        private void OnDisable()
        {
            if (_homeButton != null) _homeButton.onClick.RemoveListener(OpenHome);
            if (_worldsButton != null) _worldsButton.onClick.RemoveListener(OpenWorlds);
            if (_journalButton != null) _journalButton.onClick.RemoveListener(OpenJournal);
            if (_owner != null) _owner.UnregisterPlatformerView(this);
            if (_feedbackRoutine != null) StopCoroutine(_feedbackRoutine);
            _feedbackRoutine = null;
            if (_feedbackRoot != null) _feedbackRoot.SetActive(false);
            if (_rewardPanel != null) _rewardPanel.Close();
        }

        private void OpenHome() => _owner?.GoHome();
        private void OpenWorlds() => _owner?.ShowWorldMap();
        private void OpenJournal() => _owner?.ShowMapDetails();

        public void RestoreFocus()
        {
            if (EventSystem.current != null && _worldsButton != null)
                EventSystem.current.SetSelectedGameObject(_worldsButton.gameObject);
        }

        public bool SupportsLocation(string worldId, string locationId)
        {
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

        public bool TryRestoreSavedLocation()
        {
            if (_owner == null || _storyPoints == null ||
                !_owner.TryGetPlatformerLocation(out string worldId, out string locationId)) return false;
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
