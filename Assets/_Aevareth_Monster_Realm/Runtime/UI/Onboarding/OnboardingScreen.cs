using Aevareth.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Owns the single onward action on the title screen.</summary>
    public sealed class OnboardingScreen : MonoBehaviour
    {
        [SerializeField] private Button _beginButton;
        [SerializeField] private Text _beginLabel;
        [SerializeField] private Text _errorLabel;
        [SerializeField] private string _characterScenePath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Character Creation/Character Creation.unity";
        private Button _listeningButton;
        private bool _isLoading;

        public bool IsLoading => _isLoading;

        private void OnEnable()
        {
            BindButton();
            RefreshButtonLabel();
        }

        private void Start()
        {
            BindButton();
            RefreshButtonLabel();
            if (_beginButton == null)
            {
                Debug.LogError("Onboarding requires a Begin Journey button.", this);
                return;
            }

            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_beginButton.gameObject);
        }

        private void OnDisable()
        {
            if (_listeningButton != null)
                _listeningButton.onClick.RemoveListener(BeginJourney);
            _listeningButton = null;
        }

        public void BeginJourney()
        {
            if (_isLoading)
                return;

            AppRoot root=GetOrCreateAppRoot();
            if(!string.IsNullOrEmpty(root.ProfileLoadError)){if(_errorLabel!=null)_errorLabel.text=root.ProfileLoadError;return;}
            JourneyStartup.PrepareResume(root);
            string destination = JourneyStartup.SceneFor(root.SavedProfile);
            if (string.IsNullOrWhiteSpace(destination) ||
                !Application.CanStreamedLevelBeLoaded(destination))
            {
                if (_errorLabel != null)
                    _errorLabel.text = "Your journey could not open. Please try again.";
                // Retain legacy serialized configuration for diagnosing character-scene setup failures.
                string legacyConfiguration = destination == JourneyStartup.CharacterScene &&
                    !string.IsNullOrWhiteSpace(_characterScenePath) &&
                    _characterScenePath != JourneyStartup.CharacterScene
                    ? $" Legacy character scene configuration: {_characterScenePath}. Routing uses the saved journey checkpoint."
                    : string.Empty;
                Debug.LogError($"Journey scene is not enabled in Build Settings: {destination}{legacyConfiguration}", this);
                return;
            }

            // Lock before requesting the load: a second click/submit in this frame is ignored.
            _isLoading = true;
            if (_errorLabel != null)
                _errorLabel.text = string.Empty;
            if (_beginButton != null)
                _beginButton.interactable = false;

            try
            {
                if (GildedLoadingScreen.LoadSceneAsync(destination, LoadSceneMode.Single) == null)
                    throw new System.InvalidOperationException("Unity did not start loading the journey scene.");
            }
            catch (System.Exception exception)
            {
                _isLoading = false;
                if (_beginButton != null)
                    _beginButton.interactable = true;
                if (_errorLabel != null)
                    _errorLabel.text = "Your journey could not open. Please try again.";
                Debug.LogException(exception, this);
            }
        }

        private void RefreshButtonLabel()
        {
            if (_beginLabel == null && _beginButton != null)
                _beginLabel = _beginButton.GetComponentInChildren<Text>(true);
            if (_beginLabel != null)
                _beginLabel.text = "Continue";
        }

        private static AppRoot GetOrCreateAppRoot()
        {
            return AppRoot.Instance != null ? AppRoot.Instance : new GameObject("AppRoot").AddComponent<AppRoot>();
        }

        private void BindButton()
        {
            if (_listeningButton == _beginButton)
                return;
            if (_listeningButton != null)
                _listeningButton.onClick.RemoveListener(BeginJourney);
            _listeningButton = _beginButton;
            if (_listeningButton != null)
                _listeningButton.onClick.AddListener(BeginJourney);
        }
    }
}
