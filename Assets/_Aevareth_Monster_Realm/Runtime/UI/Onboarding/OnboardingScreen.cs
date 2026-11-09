using Aevareth.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Editor-authored two-button title with safe new/load confirmation states.</summary>
    public sealed class OnboardingScreen : MonoBehaviour
    {
        [SerializeField] private Button _beginButton;
        [SerializeField] private Text _beginLabel;
        [SerializeField] private Button _loadButton;
        [SerializeField] private Text _loadLabel;
        [SerializeField] private Text _errorLabel;
        [SerializeField] private string _characterScenePath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Character Creation/Character Creation.unity";

        private enum Menu { Main, ConfirmNew, LoadChoices, ConfirmImport }
        private Menu _menu;
        private bool _isLoading;
        private string _pendingImport;

        public bool IsLoading => _isLoading;

        private void OnEnable()
        {
            BindButtons();
            ShowMenu(Menu.Main);
        }

        private void Start()
        {
            BindButtons();
            ShowMenu(Menu.Main);
            if (_beginButton == null || _loadButton == null)
                Debug.LogError("Onboarding must serialize both New Game and Load Game buttons.", this);
            if (EventSystem.current != null && _beginButton != null)
                EventSystem.current.SetSelectedGameObject(_beginButton.gameObject);
        }

        private void OnDisable()
        {
            if (_beginButton != null) _beginButton.onClick.RemoveListener(BeginJourney);
            if (_loadButton != null) _loadButton.onClick.RemoveListener(LoadJourney);
        }

        private void BindButtons()
        {
            if (_beginButton != null)
            {
                _beginButton.onClick.RemoveListener(BeginJourney);
                _beginButton.onClick.AddListener(BeginJourney);
            }
            if (_loadButton != null)
            {
                _loadButton.onClick.RemoveListener(LoadJourney);
                _loadButton.onClick.AddListener(LoadJourney);
            }
        }

        private void Update()
        {
            if (!_isLoading && Input.GetKeyDown(KeyCode.Escape) && _menu != Menu.Main)
                ShowMenu(Menu.Main);
        }

        private void ShowMenu(Menu menu, string message = "")
        {
            _menu = menu;
            if (_beginLabel == null && _beginButton != null) _beginLabel = _beginButton.GetComponentInChildren<Text>(true);
            if (_loadLabel == null && _loadButton != null) _loadLabel = _loadButton.GetComponentInChildren<Text>(true);
            if (_beginLabel != null) _beginLabel.text = menu == Menu.Main ? "New Game" :
                menu == Menu.ConfirmNew ? "Confirm New Game" :
                menu == Menu.LoadChoices ? "Continue Autosave" : "Restore Save";
            if (_loadLabel != null) _loadLabel.text = menu == Menu.Main ? "Load Game" :
                menu == Menu.ConfirmNew || menu == Menu.ConfirmImport ? "Cancel" : "Load Save File";
            if (_beginButton != null) _beginButton.interactable = !_isLoading &&
                (menu != Menu.LoadChoices || PortableJourneySaves.HasLocalSave);
            if (_loadButton != null) _loadButton.interactable = !_isLoading;
            if (_errorLabel != null) _errorLabel.text = message;
        }

        public void BeginJourney()
        {
            if (_isLoading) return;
            switch (_menu)
            {
                case Menu.Main:
                    if (PortableJourneySaves.HasLocalSave)
                        ShowMenu(Menu.ConfirmNew, "Start a new adventure? Your existing progress will be backed up.");
                    else StartNew();
                    break;
                case Menu.ConfirmNew:
                    StartNew();
                    break;
                case Menu.LoadChoices:
                    ContinueAutosave();
                    break;
                case Menu.ConfirmImport:
                    RestoreSelectedFile();
                    break;
            }
        }

        public void LoadJourney()
        {
            if (_isLoading) return;
            switch (_menu)
            {
                case Menu.Main:
                    ShowMenu(Menu.LoadChoices, "Select your latest autosave or an exported save file.");
                    break;
                case Menu.LoadChoices:
                    PickSaveFile();
                    break;
                default:
                    _pendingImport = null;
                    ShowMenu(Menu.Main);
                    break;
            }
        }

        private void StartNew()
        {
            if (!PortableJourneySaves.TryStartNew(out var error))
            { ShowMenu(Menu.Main, "Unable to start a new journey: " + error); return; }
            Navigate(JourneyStartup.CharacterScene);
        }

        private void ContinueAutosave()
        {
            var root = GetOrCreateAppRoot();
            if (!PortableJourneySaves.HasLocalSave)
            { ShowMenu(Menu.LoadChoices, "There is no local autosave. Choose Load Save File."); return; }
            if (!string.IsNullOrEmpty(root.ProfileLoadError) || !string.IsNullOrEmpty(root.World.LastError))
            { ShowMenu(Menu.LoadChoices, "Saved progress could not be read. Preserve your files before retrying."); return; }
            Navigate(JourneyStartup.SceneFor(root.SavedProfile));
        }

        private void PickSaveFile()
        {
            if (_isLoading) return;
            _isLoading = true;
            if (_beginButton != null) _beginButton.interactable = false;
            if (_loadButton != null) _loadButton.interactable = false;
            SaveFilePicker.Instance.Import((file, error) =>
            {
                if (this == null) return;
                _isLoading = false;
                if (!string.IsNullOrEmpty(error))
                { ShowMenu(Menu.LoadChoices, error); return; }
                if (string.IsNullOrWhiteSpace(file))
                { ShowMenu(Menu.LoadChoices); return; }
                if (!PortableJourneySaves.TryReadPreview(file, out string timestamp, out error))
                { ShowMenu(Menu.LoadChoices, error); return; }
                _pendingImport = file;
                ShowMenu(Menu.ConfirmImport, "Replace the current journey with this exported save (" + timestamp + ")? A backup will be kept.");
            });
        }

        private void RestoreSelectedFile()
        {
            if (string.IsNullOrEmpty(_pendingImport))
            { ShowMenu(Menu.Main, "No save file was selected."); return; }
            if (!PortableJourneySaves.TryImport(_pendingImport, out var error))
            { ShowMenu(Menu.ConfirmImport, "Import failed: " + error); return; }
            _pendingImport = null;
            var root = GetOrCreateAppRoot();
            Navigate(JourneyStartup.SceneFor(root.SavedProfile));
        }

        private void Navigate(string destination)
        {
            if (string.IsNullOrWhiteSpace(destination) || !Application.CanStreamedLevelBeLoaded(destination))
            { ShowMenu(Menu.Main, "This journey scene is not enabled in Build Settings."); return; }
            _isLoading = true;
            if (_beginButton != null) _beginButton.interactable = false;
            if (_loadButton != null) _loadButton.interactable = false;
            try
            {
                if (GildedLoadingScreen.LoadSceneAsync(destination, LoadSceneMode.Single) == null)
                    throw new System.InvalidOperationException("Unity did not start loading the journey scene.");
            }
            catch (System.Exception exception)
            {
                _isLoading = false;
                ShowMenu(Menu.Main, "Your journey could not open. Please try again.");
                Debug.LogException(exception, this);
            }
        }

        private static AppRoot GetOrCreateAppRoot() =>
            AppRoot.Instance != null ? AppRoot.Instance : new GameObject("AppRoot").AddComponent<AppRoot>();
    }
}
