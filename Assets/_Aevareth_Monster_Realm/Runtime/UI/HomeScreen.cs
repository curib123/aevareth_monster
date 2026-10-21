using System;
using Aevareth.Adventure;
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
        [SerializeField] private Button _companionsButton;
        [SerializeField] private Button _exploreButton;
        [SerializeField] private Button _returnToTitleButton;
        [SerializeField] private Text _errorLabel;
        [SerializeField] private CompanionCollectionView _collectionView;
        [SerializeField] private MonsterDefinition[] _monsterCatalog = Array.Empty<MonsterDefinition>();
        [SerializeField] private string _characterScenePath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Character Creation/Character Creation.unity";
        [SerializeField] private string _titleScenePath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Onboarding/Onboarding.unity";

        private Button _listeningEditButton;
        private Button _listeningExploreButton;
        private Button _listeningTitleButton;
        private Button _listeningCompanionsButton;
        private bool _isLoading;

        public CompanionCollectionView CollectionView => _collectionView;
        public bool IsCollectionOpen => (_collectionView != null && _collectionView.IsOpen) ||
            (TryGetComponent<SanctuaryScreen>(out var farm) && farm.IsAssignmentOpen);

        private void OnEnable()
        {
            BindButtons();
            RefreshParty();
        }

        private void Start()
        {
            BindButtons();
            RefreshParty();
            if (!IsCollectionOpen && EventSystem.current != null && _editPartyButton != null)
                EventSystem.current.SetSelectedGameObject(_editPartyButton.gameObject);
        }

        private void OnDisable()
        {
            CloseCompanions();
            UnbindButtons();
        }

        public void OpenCompanions()
        {
            if (_isLoading || IsCollectionOpen) return;
            if (_collectionView == null)
            {
                ShowError("Your companions are unavailable. Please try again.");
                return;
            }
            AppRoot root = GetRoot();
            SetControlsInteractable(false);
            ShowError(string.Empty);
            _collectionView.Open(root.World, root.Profile.StarterId, _monsterCatalog,
                RefreshParty, OnCollectionClosed);
        }

        public void CloseCompanions()
        {
            if (_collectionView != null) _collectionView.Close();
        }

        private void OnCollectionClosed()
        {
            SetControlsInteractable(!_isLoading);
            if (isActiveAndEnabled && EventSystem.current != null && _companionsButton != null)
                EventSystem.current.SetSelectedGameObject(_companionsButton.gameObject);
        }

        public void EditParty()
        {
            Navigate(_characterScenePath);
        }

        public void Explore()
        {
            Navigate("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity");
        }

        public void ReturnToTitle()
        {
            Navigate(_titleScenePath);
        }

        public void RefreshParty()
        {
            AppRoot root = GetRoot();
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
            MonsterDefinition active = root.World.GetActiveMonster(profile.StarterId, _monsterCatalog);
            if (active != null)
            {
                starter = string.IsNullOrWhiteSpace(active.DisplayName) ? active.Id : active.DisplayName;
                // The original chosen companion retains its sanctuary portrait.
                if (active.Id != profile.StarterId || starterSprite == null)
                    starterSprite = active.Front;
            }
            if (_identityLabel != null) _identityLabel.text = profile.HasCharacterDetails
                ? $"{character} · Age {profile.CharacterAge}" : "Your next chapter starts here.";
            if (_characterName != null) _characterName.text = profile.HasCharacterDetails ? profile.CharacterName : character;
            if (_starterName != null) _starterName.text = starter;
            SetPortrait(_characterPortrait, characterSprite);
            SetPortrait(_starterPortrait, starterSprite);
            if (TryGetComponent<SanctuaryScreen>(out var farm)) farm.RefreshFarm();
        }

        private static AppRoot GetRoot()
        {
            return AppRoot.Instance != null
                ? AppRoot.Instance : new GameObject("AppRoot").AddComponent<AppRoot>();
        }

        private static void SetPortrait(Image image, Sprite sprite)
        {
            if (image == null) return;
            image.sprite = sprite;
            image.enabled = sprite != null;
        }

        private void Navigate(string path)
        {
            if (_isLoading || IsCollectionOpen) return;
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
            if (_exploreButton != null) _exploreButton.interactable = interactable;
            if (_returnToTitleButton != null) _returnToTitleButton.interactable = interactable;
            if (_companionsButton != null) _companionsButton.interactable = interactable;
        }

        private void ShowError(string message)
        {
            if (_errorLabel != null) _errorLabel.text = message;
        }

        private void BindButtons()
        {
            UnbindButtons();
            _listeningEditButton = _editPartyButton;
            _listeningExploreButton = _exploreButton;
            _listeningCompanionsButton = _companionsButton;
            if (_listeningCompanionsButton != null) _listeningCompanionsButton.onClick.AddListener(OpenCompanions);
            if (_listeningExploreButton != null) _listeningExploreButton.onClick.AddListener(Explore);
            if (_listeningEditButton != null) _listeningEditButton.onClick.AddListener(EditParty);
            _listeningTitleButton = _returnToTitleButton;
            if (_listeningTitleButton != null) _listeningTitleButton.onClick.AddListener(ReturnToTitle);
        }

        private void UnbindButtons()
        {
            if (_listeningEditButton != null) _listeningEditButton.onClick.RemoveListener(EditParty);
            if (_listeningExploreButton != null) _listeningExploreButton.onClick.RemoveListener(Explore);
            if (_listeningTitleButton != null) _listeningTitleButton.onClick.RemoveListener(ReturnToTitle);
            if (_listeningCompanionsButton != null) _listeningCompanionsButton.onClick.RemoveListener(OpenCompanions);
            _listeningEditButton = _listeningTitleButton = null;
            _listeningExploreButton = null;
            _listeningCompanionsButton = null;
        }
    }
}
