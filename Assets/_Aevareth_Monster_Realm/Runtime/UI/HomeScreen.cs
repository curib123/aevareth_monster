using System;
using Aevareth.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Shows the saved party at the end of setup and provides a way back.</summary>
    public sealed class HomeScreen : MonoBehaviour
    {
        [SerializeField] private Text _characterName;
        [SerializeField] private Text _starterName;
        [SerializeField] private Text _identityLabel;
        [SerializeField] private Image _characterPortrait;
        [SerializeField] private Image _starterPortrait;
        [SerializeField] private Sprite _wandererSprite;
        [SerializeField] private Sprite _wayfarerSprite;
        [SerializeField] private Sprite _leafkitSprite;
        [SerializeField] private Sprite _aquafinSprite;
        [SerializeField] private Sprite _flampioSprite;
        [SerializeField] private Button _editPartyButton;
        [SerializeField] private Button _returnToTitleButton;
        [SerializeField] private Text _errorLabel;
        [SerializeField] private string _characterScenePath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Character Creation/Character Creation.unity";
        [SerializeField] private string _titleScenePath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Onboarding/Onboarding.unity";

        private Button _listeningEditButton;
        private Button _listeningTitleButton;
        private bool _isLoading;

        private void OnEnable()
        {
            BindButtons();
            RefreshParty();
        }

        private void Start()
        {
            BindButtons();
            RefreshParty();
            if (EventSystem.current != null && _editPartyButton != null)
                EventSystem.current.SetSelectedGameObject(_editPartyButton.gameObject);
        }

        private void OnDisable()
        {
            UnbindButtons();
        }

        public void EditParty()
        {
            Navigate(_characterScenePath);
        }

        public void ReturnToTitle()
        {
            Navigate(_titleScenePath);
        }

        private void RefreshParty()
        {
            AppRoot root = AppRoot.Instance != null
                ? AppRoot.Instance : new GameObject("AppRoot").AddComponent<AppRoot>();
            JourneyProfile profile = root.Profile;
            string character = "Choose your adventurer";
            Sprite characterSprite = null;
            switch (profile.CharacterId)
            {
                case "wanderer": character = "Wanderer"; characterSprite = _wandererSprite; break;
                case "wayfarer": character = "Wayfarer"; characterSprite = _wayfarerSprite; break;
            }
            string starter = "Choose your companion";
            Sprite starterSprite = null;
            switch (profile.StarterId)
            {
                case "leafkit": starter = "Leafkit"; starterSprite = _leafkitSprite; break;
                case "aquafin": starter = "Aquafin"; starterSprite = _aquafinSprite; break;
                case "flampio": starter = "Flampio"; starterSprite = _flampioSprite; break;
            }
            if (_identityLabel != null) _identityLabel.text = profile.HasCharacterDetails
                ? $"{character} · Age {profile.CharacterAge}" : "Your next chapter starts here.";
            if (_characterName != null) _characterName.text = profile.HasCharacterDetails ? profile.CharacterName : character;
            if (_starterName != null) _starterName.text = starter;
            SetPortrait(_characterPortrait, characterSprite);
            SetPortrait(_starterPortrait, starterSprite);
        }

        private static void SetPortrait(Image image, Sprite sprite)
        {
            if (image == null) return;
            image.sprite = sprite;
            image.enabled = sprite != null;
        }

        private void Navigate(string path)
        {
            if (_isLoading) return;
            if (string.IsNullOrWhiteSpace(path) || !Application.CanStreamedLevelBeLoaded(path))
            {
                ShowError("This screen is unavailable. Please try again.");
                Debug.LogError($"Journey scene is not enabled in Build Settings: {path}", this);
                return;
            }

            _isLoading = true;
            SetControlsInteractable(false);
            ShowError(string.Empty);
            try
            {
                if (SceneManager.LoadSceneAsync(path, LoadSceneMode.Single) == null)
                    throw new InvalidOperationException("Unity did not start loading the journey scene.");
            }
            catch (Exception exception)
            {
                _isLoading = false;
                SetControlsInteractable(true);
                ShowError("This screen could not open. Please try again.");
                Debug.LogException(exception, this);
            }
        }

        private void SetControlsInteractable(bool interactable)
        {
            if (_editPartyButton != null) _editPartyButton.interactable = interactable;
            if (_returnToTitleButton != null) _returnToTitleButton.interactable = interactable;
        }

        private void ShowError(string message)
        {
            if (_errorLabel != null) _errorLabel.text = message;
        }

        private void BindButtons()
        {
            UnbindButtons();
            _listeningEditButton = _editPartyButton;
            if (_listeningEditButton != null) _listeningEditButton.onClick.AddListener(EditParty);
            _listeningTitleButton = _returnToTitleButton;
            if (_listeningTitleButton != null) _listeningTitleButton.onClick.AddListener(ReturnToTitle);
        }

        private void UnbindButtons()
        {
            if (_listeningEditButton != null) _listeningEditButton.onClick.RemoveListener(EditParty);
            if (_listeningTitleButton != null) _listeningTitleButton.onClick.RemoveListener(ReturnToTitle);
            _listeningEditButton = _listeningTitleButton = null;
        }
    }
}
