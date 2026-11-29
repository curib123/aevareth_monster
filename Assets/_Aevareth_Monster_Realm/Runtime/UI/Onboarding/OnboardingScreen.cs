using Aevareth.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>
    /// Title screen with an authored New Game / Load Game pair. Confirmations and the Load Game choices
    /// use the scene's authored SaveDialog; progress is never replaced without an explicit confirmation.
    /// </summary>
    public sealed class OnboardingScreen : MonoBehaviour
    {
        [SerializeField] private Button _beginButton;
        [SerializeField] private Text _beginLabel;
        [SerializeField] private Button _loadButton;
        [SerializeField] private Text _loadLabel;
        [SerializeField] private Text _errorLabel;
        [SerializeField] private SaveDialog _dialog;
        [SerializeField] private string _characterScenePath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Character Creation/Character Creation.unity";

        private bool _isLoading;
        private string _pendingImport;
        private SaveLocation _location;

        public bool IsLoading => _isLoading;
        public SaveDialog Dialog => _dialog;
        public Button NewGameButton => _beginButton;
        public Button LoadGameButton => _loadButton;
        public string StatusText => _errorLabel != null ? _errorLabel.text : string.Empty;

        /// <summary>Tests may point the screen at isolated storage; production uses the player's.</summary>
        public SaveLocation Location { get => _location ?? SaveLocation.Default; set => _location = value; }

        private void OnEnable() => BindButtons();

        private void Start()
        {
            BindButtons();
            if (_beginButton == null || _loadButton == null)
                Debug.LogError("Onboarding must serialize both New Game and Load Game buttons.", this);
            if (_dialog == null || !_dialog.IsAuthored)
                Debug.LogError("Onboarding must serialize its authored save dialog.", this);
            if (_beginLabel != null) _beginLabel.text = "New Game";
            if (_loadLabel != null) _loadLabel.text = "Load Game";
            if (EventSystem.current != null && _beginButton != null)
                EventSystem.current.SetSelectedGameObject(_beginButton.gameObject);
        }

        private void OnDisable()
        {
            if (_beginButton != null) _beginButton.onClick.RemoveListener(NewGame);
            if (_loadButton != null) _loadButton.onClick.RemoveListener(LoadGame);
        }

        private void BindButtons()
        {
            if (_beginButton != null) { _beginButton.onClick.RemoveListener(NewGame); _beginButton.onClick.AddListener(NewGame); }
            if (_loadButton != null) { _loadButton.onClick.RemoveListener(LoadGame); _loadButton.onClick.AddListener(LoadGame); }
        }

        private void Update()
        {
            // Escape / Android Back dismisses the open dialog; the project uses the Input System only.
            var keyboard = Keyboard.current;
            if (!_isLoading && keyboard != null && keyboard.escapeKey.wasPressedThisFrame && _dialog != null)
                _dialog.Cancel();
        }

        // ---- New Game -----------------------------------------------------------------------------------
        public void NewGame()
        {
            if (_isLoading || SaveBusy) return;
            SetStatus(string.Empty);
            if (!PortableJourneySaves.HasSave(Location)) { StartNew(); return; }
            if (!HasDialog()) return;
            _dialog.Show("Begin a New Adventure?",
                "Your current journey will be set aside as a backup, and a fresh adventure will begin. " +
                "Nothing is deleted.",
                "Start New Game", StartNew, null, null, "Keep Current Journey");
        }

        private void StartNew()
        {
            var result = PortableJourneySaves.StartNew(Location);
            if (!result.Success)
            {
                ShowError("Could not start a new game", result.Message +
                    (result.RollbackFailed ? string.Empty : "\nYour previous progress is unchanged."));
                return;
            }
            Navigate(JourneyStartup.CharacterScene);
        }

        // ---- Load Game ----------------------------------------------------------------------------------
        public void LoadGame()
        {
            if (_isLoading || SaveBusy) return;
            SetStatus(string.Empty);
            ShowLoadChoices();
        }

        private void ShowLoadChoices(string note = null)
        {
            if (!HasDialog()) return;
            bool has = PortableJourneySaves.HasSave(Location);
            string body = has ? DescribeAutosave() : "No autosave was found on this device.\nYou can still load an exported save file.";
            if (!string.IsNullOrEmpty(note)) body = note + "\n\n" + body;
            _dialog.Show("Load Game", body, "Continue Autosave", ContinueAutosave,
                "Load Save File", PickSaveFile, "Cancel", null, has);
        }

        private string DescribeAutosave()
        {
            var root = AppRoot.Instance;
            var status = PortableJourneySaves.GetAutosaveStatus(Location);
            if (root != null && root.SavedProfile != null && root.SavedProfile.HasCharacterDetails &&
                string.IsNullOrEmpty(root.ProfileLoadError))
            {
                string world = PortableJourneySaves.WorldDisplayName(root.World.Progress.CurrentMapId);
                return root.SavedProfile.CharacterName + "\n" + world + "\n" + status.Message;
            }
            return status.Message;
        }

        private void ContinueAutosave()
        {
            var root = GetOrCreateAppRoot();
            if (!PortableJourneySaves.HasSave(Location))
            { ShowLoadChoices("There is no autosave to continue."); return; }
            if (!string.IsNullOrEmpty(root.ProfileLoadError) || !string.IsNullOrEmpty(root.World.LastError))
            { ShowLoadChoices("Your autosave could not be read. Its files are preserved untouched."); return; }
            Navigate(JourneyStartup.SceneFor(root.SavedProfile));
        }

        private void PickSaveFile()
        {
            if (_isLoading) return;
            SaveFileFlow.Pick((result, path) =>
            {
                if (this == null) return;
                if (result.Problem == SaveProblem.Canceled) { ShowLoadChoices(); return; }
                if (!result.Success) { ShowImportError(result.Message); return; }
                _pendingImport = path;
                _dialog.Show("Load This Save?", result.Preview.Summary + "\n\nYour current progress will be backed up, then replaced.",
                    "Load Save", ConfirmImport, null, null, "Cancel", CancelImport);
            }, Location);
        }

        private void ConfirmImport()
        {
            string path = _pendingImport;
            _pendingImport = null;
            var result = SaveFileFlow.Apply(path, Location);
            if (!result.Success)
            {
                ShowImportError(result.Message + (result.RollbackFailed ? string.Empty : "\nYour previous progress is unchanged."));
                return;
            }
            Navigate(JourneyStartup.SceneFor(GetOrCreateAppRoot().SavedProfile));
        }

        private void CancelImport()
        {
            SaveFileFlow.Release(_pendingImport);
            _pendingImport = null;
            ShowLoadChoices();
        }

        private void ShowImportError(string message)
        {
            if (!HasDialog()) return;
            SetStatus(message);
            _dialog.Show("Save Could Not Be Loaded", message, "Choose Another File", PickSaveFile, null, null, "Back", () => ShowLoadChoices());
        }

        // ---- Helpers --------------------------------------------------------------------------------------
        private bool SaveBusy => SaveFilePicker.IsBusy;

        private bool HasDialog()
        {
            if (_dialog != null && _dialog.IsAuthored) return true;
            SetStatus("Save options are unavailable: the title dialog is not authored.");
            return false;
        }

        private void ShowError(string title, string message)
        {
            SetStatus(message);
            if (HasDialog()) _dialog.Show(title, message, "OK", null, null, null, null);
        }

        private void SetStatus(string message) { if (_errorLabel != null) _errorLabel.text = message ?? string.Empty; }

        private void Navigate(string destination)
        {
            if (string.IsNullOrWhiteSpace(destination) || !Application.CanStreamedLevelBeLoaded(destination))
            { SetStatus("This journey scene is not enabled in Build Settings."); return; }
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
                if (_beginButton != null) _beginButton.interactable = true;
                if (_loadButton != null) _loadButton.interactable = true;
                SetStatus("Your journey could not open. Please try again.");
                Debug.LogException(exception, this);
            }
        }

        private static AppRoot GetOrCreateAppRoot() =>
            AppRoot.Instance != null ? AppRoot.Instance : new GameObject("AppRoot").AddComponent<AppRoot>();
    }
}
