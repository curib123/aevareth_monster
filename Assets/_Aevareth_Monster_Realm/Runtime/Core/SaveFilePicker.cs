using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Aevareth.Core
{
    public enum PickerStatus { Completed, Canceled, Failed }

    public readonly struct PickerResult
    {
        public PickerStatus Status { get; }
        public string Path { get; }
        public string Message { get; }
        public PickerResult(PickerStatus status, string path = null, string message = null)
        { Status = status; Path = path; Message = message ?? string.Empty; }
    }

    /// <summary>Platform file dialog seam. Production uses SAF on Android and a native panel in the Editor.</summary>
    public interface ISaveFileDialog
    {
        void PickImport(Action<PickerResult> completed);
        /// <summary>Copies the finished package at sourcePath to a destination the player chooses.</summary>
        void PickExport(string sourcePath, string suggestedName, Action<PickerResult> completed);
    }

    /// <summary>
    /// Scene-independent owner of the single open file operation. Android uses the Storage Access
    /// Framework (no storage permissions); paths returned are private copies, never document URIs.
    /// </summary>
    public sealed class SaveFilePicker : MonoBehaviour, ISaveFileDialog
    {
        private static SaveFilePicker _instance;
        private static ISaveFileDialog _override;
        private const int MaximumOwnedImports = 8;
        private const string ImportPrefix = "aevareth-import-";
        private Action<PickerResult> _pending;
        private string _requestId;
        private readonly HashSet<string> _owned = new HashSet<string>();

        /// <summary>Tests (and platform ports) replace the dialog here; null restores the default.</summary>
        public static ISaveFileDialog Dialog
        {
            get => _override ?? Instance;
            set => _override = value;
        }

        public static bool IsBusy => _instance != null && _instance._pending != null;

        public static SaveFilePicker Instance
        {
            get
            {
                if (_instance != null) return _instance;
#if UNITY_ANDROID && !UNITY_EDITOR
                CleanupAbandonedImports();
#endif
                var obj = new GameObject("AevarethSavePicker"); // Name is the UnitySendMessage target.
                DontDestroyOnLoad(obj);
                _instance = obj.AddComponent<SaveFilePicker>();
                return _instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _instance = null; _override = null; }

        /// <summary>Removes a temporary copy that this picker created.</summary>
        public static void Discard(string path)
        {
            if (string.IsNullOrEmpty(path) || _instance == null || !_instance._owned.Remove(path)) return;
            try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        public void PickImport(Action<PickerResult> completed)
        {
            if (!Begin(completed, true)) return;
#if UNITY_EDITOR
            string file = UnityEditor.EditorUtility.OpenFilePanel("Load Aevareth Save", "", PortableJourneySaves.Extension);
            Finish(string.IsNullOrEmpty(file)
                ? new PickerResult(PickerStatus.Canceled) : new PickerResult(PickerStatus.Completed, file));
#elif UNITY_ANDROID
            LaunchAndroid("import", string.Empty, string.Empty);
#else
            Finish(new PickerResult(PickerStatus.Failed, null, "File selection is not supported on this platform."));
#endif
        }

        public void PickExport(string sourcePath, string suggestedName, Action<PickerResult> completed)
        {
            if (!Begin(completed)) return;
#if UNITY_EDITOR
            string file = UnityEditor.EditorUtility.SaveFilePanel("Export Aevareth Save", "", suggestedName, PortableJourneySaves.Extension);
            if (string.IsNullOrEmpty(file)) { Finish(new PickerResult(PickerStatus.Canceled)); return; }
            try { File.Copy(sourcePath, file, true); Finish(new PickerResult(PickerStatus.Completed, file)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            { Finish(new PickerResult(PickerStatus.Failed, null, "The file could not be written there.")); }
#elif UNITY_ANDROID
            LaunchAndroid("export", sourcePath, suggestedName);
#else
            Finish(new PickerResult(PickerStatus.Failed, null, "File selection is not supported on this platform."));
#endif
        }

        private bool Begin(Action<PickerResult> completed, bool importing = false)
        {
            if (_pending != null)
            { completed?.Invoke(new PickerResult(PickerStatus.Failed, null, "Another file window is already open.")); return false; }
            if (importing && _owned.Count >= MaximumOwnedImports)
            { completed?.Invoke(new PickerResult(PickerStatus.Failed, null, "Finish or cancel the current save previews before opening another file.")); return false; }
            _requestId = Guid.NewGuid().ToString("N");
            _pending = completed ?? (_ => { });
            return true;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void LaunchAndroid(string mode, string source, string name)
        {
            try
            {
                using (var activity = new AndroidJavaClass("com.aevareth.savepicker.SavePickerActivity"))
                    activity.CallStatic("launch", mode, source, name, _requestId, Path.GetFullPath(Application.temporaryCachePath));
            }
            catch (Exception) { Finish(new PickerResult(PickerStatus.Failed, null, "The file window could not open on this device.")); }
        }
#endif

        // Invoked by the Android bridge as "requestId|status|value". An old activity
        // cannot complete a newer picker operation after cancellation or recreation.
        public void OnPickerResult(string result)
        {
            int first = result == null ? -1 : result.IndexOf('|');
            int bar = first < 0 ? -1 : result.IndexOf('|', first + 1);
            if (first < 1 || bar < 0) return;
            string request = result.Substring(0, first), status = result.Substring(first + 1, bar - first - 1), value = result.Substring(bar + 1);
            if (_pending == null || request != _requestId)
            {
                if (status == "import" && TryImportPath(value, out string obsolete) && !_owned.Contains(obsolete)) DeleteImport(obsolete);
                return;
            }
            switch (status)
            {
                case "import":
                    if (!TryImportPath(value, out string owned))
                    { Finish(new PickerResult(PickerStatus.Failed, null, "The file window returned an unexpected file.")); break; }
                    _owned.Add(owned);
                    Finish(new PickerResult(PickerStatus.Completed, owned));
                    break;
                case "export": Finish(new PickerResult(PickerStatus.Completed)); break;
                case "cancel": Finish(new PickerResult(PickerStatus.Canceled)); break;
                default: Finish(new PickerResult(PickerStatus.Failed, null, string.IsNullOrEmpty(value) ? "The file operation failed." : value)); break;
            }
        }

        private void Finish(PickerResult result)
        {
            var callback = _pending;
            _pending = null; _requestId = null;
            callback?.Invoke(result);
        }

        private static bool TryImportPath(string path, out string owned)
        {
            owned = null;
            try
            {
                if (string.IsNullOrEmpty(path)) return false;
                string full = Path.GetFullPath(path), cache = Path.GetFullPath(Application.temporaryCachePath);
                string name = Path.GetFileName(full);
                if (Path.GetDirectoryName(full) != cache.TrimEnd(Path.DirectorySeparatorChar) ||
                    !name.StartsWith(ImportPrefix, StringComparison.Ordinal) || !name.EndsWith(".aevsave", StringComparison.Ordinal)) return false;
                owned = full; return true;
            }
            catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException || exception is IOException) { return false; }
        }

        private static void DeleteImport(string path)
        { try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

        private static void CleanupAbandonedImports()
        {
            try
            {
                string cache = Application.temporaryCachePath;
                if (!Directory.Exists(cache)) return;
                foreach (string file in Directory.GetFiles(cache, ImportPrefix + "*.aevsave"))
                    if (TryImportPath(file, out string owned)) DeleteImport(owned);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void OnDestroy()
        {
            foreach (string path in _owned) DeleteImport(path);
            _owned.Clear();
            if (_instance == this) _instance = null;
            Finish(new PickerResult(PickerStatus.Canceled));
        }
    }
}
