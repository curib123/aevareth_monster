using System;
using System.IO;
using UnityEngine;

namespace Aevareth.Core
{
    /// <summary>Native Android SAF picker and Unity Editor file dialog; no broad storage permission.</summary>
    public sealed class SaveFilePicker : MonoBehaviour
    {
        private static SaveFilePicker _instance;
        private Action<string> _importComplete;
        private Action<string> _exportComplete;

        public static SaveFilePicker Instance
        {
            get
            {
                if (_instance != null) return _instance;
                var obj = new GameObject("AevarethSavePicker");
                DontDestroyOnLoad(obj);
                _instance = obj.AddComponent<SaveFilePicker>();
                return _instance;
            }
        }

        public void Import(Action<string> completed)
        {
            if (_importComplete != null || _exportComplete != null)
            { completed?.Invoke("Another file operation is already open."); return; }
            _importComplete = completed;
#if UNITY_EDITOR
            string file = UnityEditor.EditorUtility.OpenFilePanel("Load Aevareth Save", "", PortableJourneySaves.Extension);
            FinishImport(string.IsNullOrEmpty(file) ? null : file);
#elif UNITY_ANDROID
            LaunchAndroid("import", null);
#else
            FinishImport(null, "File selection is not supported on this platform.");
#endif
        }

        public void Export(Action<string> completed)
        {
            if (_importComplete != null || _exportComplete != null)
            { completed?.Invoke("Another file operation is already open."); return; }
            _exportComplete = completed;
#if UNITY_EDITOR
            string file = UnityEditor.EditorUtility.SaveFilePanel("Export Aevareth Save", "", PortableJourneySaves.SuggestedName, PortableJourneySaves.Extension);
            FinishExport(file);
#elif UNITY_ANDROID
            string path = Path.Combine(Application.temporaryCachePath, PortableJourneySaves.SuggestedName);
            if (!PortableJourneySaves.TryExport(path, out string error))
            { FinishExport(null, error); return; }
            LaunchAndroid("export", path);
#else
            FinishExport(null, "File selection is not supported on this platform.");
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void LaunchAndroid(string mode, string exportPath)
        {
            try
            {
                using (var activity = new AndroidJavaClass("com.aevareth.savepicker.SavePickerActivity"))
                    activity.CallStatic("launch", mode, exportPath ?? "", PortableJourneySaves.SuggestedName);
            }
            catch (Exception e) { OnPickerResult("error|" + e.Message); }
        }
#endif

        // Invoked by the Android bridge via UnitySendMessage. Paths refer only to private app files.
        public void OnPickerResult(string result)
        {
            int bar = result == null ? -1 : result.IndexOf('|');
            if (bar < 0) { FinishImport(null, "Unexpected picker result."); FinishExport(null, "Unexpected picker result."); return; }
            string status = result.Substring(0, bar), value = result.Substring(bar + 1);
            if (status == "import") FinishImport(value);
            else if (status == "export") FinishExport(value);
            else if (status == "cancel")
            { FinishImport(null); FinishExport(null); }
            else
            { FinishImport(null, value); FinishExport(null, value); }
        }

        private void FinishImport(string path, string error = null)
        {
            var callback = _importComplete;
            _importComplete = null;
            if (callback == null) return;
            if (error == null && !string.IsNullOrEmpty(path))
            {
                if (!PortableJourneySaves.TryImport(path, out error)) { }
            }
            callback(error);
        }

        private void FinishExport(string path, string error = null)
        {
            var callback = _exportComplete;
            _exportComplete = null;
            if (callback == null) return;
            if (error == null && !string.IsNullOrEmpty(path))
            {
#if UNITY_EDITOR
                if (!PortableJourneySaves.TryExport(path, out error)) { }
#endif
            }
            callback(error);
        }
    }
}
