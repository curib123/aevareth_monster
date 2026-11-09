using System;
using System.IO;
using UnityEngine;

namespace Aevareth.Core
{
    /// <summary>Glues the file dialog to PortableJourneySaves so Title and Settings share one flow.</summary>
    public static class SaveFileFlow
    {
        /// <summary>Writes a package to private cache, lets the player pick a destination, then deletes the cache copy.</summary>
        public static void Export(Action<SaveOperationResult> done, SaveLocation where = null)
        {
            where = where ?? SaveLocation.Default;
            string temp = Path.Combine(Application.temporaryCachePath, "export-" + Guid.NewGuid().ToString("N") + "." + PortableJourneySaves.Extension);
            var written = PortableJourneySaves.Export(where, temp);
            if (!written.Success) { Cleanup(temp); done?.Invoke(written); return; }
            SaveFilePicker.Dialog.PickExport(temp, PortableJourneySaves.SuggestName(where.IsTestSession), picked =>
            {
                Cleanup(temp);
                switch (picked.Status)
                {
                    case PickerStatus.Completed: done?.Invoke(written); break;
                    case PickerStatus.Canceled: done?.Invoke(new SaveOperationResult(SaveProblem.Canceled, "Export canceled.")); break;
                    default: done?.Invoke(new SaveOperationResult(SaveProblem.StorageFailure, picked.Message)); break;
                }
            });
        }

        /// <summary>Lets the player choose a file and validates it. The returned path stays valid until Release.</summary>
        public static void Pick(Action<SaveOperationResult, string> done, SaveLocation where = null)
        {
            where = where ?? SaveLocation.Default;
            SaveFilePicker.Dialog.PickImport(picked =>
            {
                if (picked.Status == PickerStatus.Canceled)
                { done?.Invoke(new SaveOperationResult(SaveProblem.Canceled, "No file was chosen."), null); return; }
                if (picked.Status == PickerStatus.Failed || string.IsNullOrEmpty(picked.Path))
                { done?.Invoke(new SaveOperationResult(SaveProblem.StorageFailure, picked.Message), null); return; }
                var preview = PortableJourneySaves.ReadPreview(where, picked.Path);
                if (!preview.Success) { Release(picked.Path); done?.Invoke(preview, null); return; }
                done?.Invoke(preview, picked.Path);
            });
        }

        /// <summary>Applies a previously previewed file and always releases its temporary copy.</summary>
        public static SaveOperationResult Apply(string path, SaveLocation where = null)
        {
            try { return PortableJourneySaves.Import(where ?? SaveLocation.Default, path); }
            finally { Release(path); }
        }

        public static void Release(string path) => SaveFilePicker.Discard(path);

        private static void Cleanup(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
