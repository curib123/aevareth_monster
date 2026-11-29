using Aevareth.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>
    /// Settings "Save Data" block: autosave indicator plus Export/Import. There is deliberately no manual
    /// Save button; gameplay autosaves through WorldSession and JourneyProfileStore.
    /// </summary>
    public sealed class SaveDataSection : MonoBehaviour
    {
        [SerializeField] private Button _export;
        [SerializeField] private Button _import;
        [SerializeField] private Text _status;
        [SerializeField] private Text _feedback;
        [SerializeField] private SaveDialog _dialog;
        private string _pendingImport;
        private bool _bound, _hasBaseColor;
        private Color _baseColor;

        public Button ExportButton => _export;
        public Button ImportButton => _import;
        public Text StatusLabel => _status;
        public Text FeedbackLabel => _feedback;
        public SaveDialog Dialog => _dialog;
        public bool IsAuthored => _export != null && _import != null && _status != null && _feedback != null &&
            _dialog != null && _dialog.IsAuthored;
        public SaveLocation Location { get => _location ?? SaveLocation.Default; set => _location = value; }
        private SaveLocation _location;
        public bool NavigationSuppressedForTests { get; set; }

        private void OnEnable() => Bind();
        private void OnDisable() { _dialog?.Hide(); ReleasePending(); }

        private void Bind()
        {
            if (_bound || !IsAuthored) return;
            _export.onClick.AddListener(Export);
            _import.onClick.AddListener(Import);
            _bound = true;
        }

        /// <summary>Called whenever the Settings page opens.</summary>
        public void Refresh()
        {
            Bind();
            if (!IsAuthored) return;
            var status = PortableJourneySaves.GetAutosaveStatus(Location);
            _status.text = status.Message;
            if (!_hasBaseColor) { _baseColor = _status.color; _hasBaseColor = true; }
            _status.color = status.Healthy ? _baseColor : new Color(.62f, .18f, .12f);
            _export.interactable = status.HasSave && string.IsNullOrEmpty(PortableJourneySaves.RecoveryError(Location));
            _feedback.text = string.Empty;
        }

        /// <summary>Back / Escape inside Settings: dismisses an open dialog first.</summary>
        public bool Back() => _dialog != null && _dialog.Cancel();

        private void Export()
        {
            if (SaveFilePicker.IsBusy) return;
            string recoveryError = PortableJourneySaves.RecoveryError(Location);
            if (!string.IsNullOrEmpty(recoveryError))
            {
                Refresh();
                _feedback.text = "Export failed: " + recoveryError;
                return;
            }
            SaveFileFlow.Export(result =>
            {
                if (this == null) return;
                _feedback.text = result.Success ? "Save exported." :
                    result.Problem == SaveProblem.Canceled ? "Export canceled." : "Export failed: " + result.Message;
            }, Location);
        }

        private void Import()
        {
            if (SaveFilePicker.IsBusy) return;
            SaveFileFlow.Pick((result, path) =>
            {
                if (this == null) return;
                if (result.Problem == SaveProblem.Canceled) { _feedback.text = string.Empty; return; }
                if (!result.Success) { ShowError(result.Message); return; }
                _pendingImport = path;
                _dialog.Show("Replace Your Progress?",
                    result.Preview.Summary + "\n\nYour current progress will be backed up first. This save will fully replace it.",
                    "Load Save", ConfirmImport, null, null, "Cancel", ReleasePending);
            }, Location);
        }

        private void ConfirmImport()
        {
            string path = _pendingImport;
            _pendingImport = null;
            var result = SaveFileFlow.Apply(path, Location);
            if (!result.Success)
            {
                Refresh();
                ShowError(result.Message + (result.RollbackFailed ? string.Empty : "\nYour previous progress is unchanged."));
                return;
            }
            Refresh();
            _feedback.text = "Save loaded.";
            if (NavigationSuppressedForTests) return;
            var root = AppRoot.Instance;
            string destination = root != null ? JourneyStartup.SceneFor(root.SavedProfile) : JourneyStartup.HomeScene;
            if (GildedLoadingScreen.LoadSceneAsync(destination, LoadSceneMode.Single) == null)
                _feedback.text = "Save loaded. Return to the title screen to continue.";
        }

        private void ReleasePending()
        {
            SaveFileFlow.Release(_pendingImport);
            _pendingImport = null;
        }

        private void ShowError(string message)
        {
            _feedback.text = message;
            _dialog.Show("Save Could Not Be Loaded", message, "OK", null, null, null, null);
        }

#if UNITY_EDITOR
        public void Author(Button export, Button import, Text status, Text feedback, SaveDialog dialog)
        { _export = export; _import = import; _status = status; _feedback = feedback; _dialog = dialog; }
#endif
    }
}
