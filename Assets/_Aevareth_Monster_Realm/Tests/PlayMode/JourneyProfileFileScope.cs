using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Core;

namespace Aevareth.Tests.PlayMode
{
    /// <summary>Keeps existing local saves in durable copies while scene tests use the real save path.</summary>
    internal sealed class JourneyProfileFileScope : IDisposable
    {
        private readonly string _profilePath;
        private readonly string _backupDirectory;
        private readonly string[] _protectedPaths;
        private readonly Dictionary<string, string> _copies = new Dictionary<string, string>();
        private readonly HashSet<string> _existingStoreBackups;

        public JourneyProfileFileScope(string profilePath)
        {
            ValidationSession.RequireSafeStorage();
            _profilePath = Path.GetFullPath(profilePath);
#if UNITY_EDITOR
            if (JourneySavePaths.IsTestSession &&
                !string.Equals(_profilePath, JourneySavePaths.ProfilePath, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(_profilePath, JourneySavePaths.WorldPath, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Direct Editor validation may scope only its Temp journey documents.");
#endif
            // Routine backup slots are overwritten in place; remembering only their names cannot restore them.
            _protectedPaths = new[]
            {
                _profilePath, _profilePath + ".bak", _profilePath + ".recovery-backup", _profilePath + ".battle-backup",
                _profilePath + ".backup-autosave-1", _profilePath + ".backup-autosave-2", _profilePath + ".backup-autosave-3"
            };
            _existingStoreBackups = new HashSet<string>(StoreBackups(), StringComparer.OrdinalIgnoreCase);
            _backupDirectory = Path.Combine(Path.GetTempPath(), "aevareth-profile-test-backup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_backupDirectory);
            File.WriteAllText(Path.Combine(_backupDirectory, "restore-path.txt"), _profilePath);

            // Copy every existing file before clearing any of them. A failed copy leaves originals intact.
            foreach (string path in _protectedPaths.Where(File.Exists))
            {
                string copy = Path.Combine(_backupDirectory, Path.GetFileName(path));
                File.Copy(path, copy);
                _copies.Add(path, copy);
            }

            try
            {
                foreach (string path in _protectedPaths.Where(File.Exists))
                    File.Delete(path);
            }
            catch
            {
                RestoreFiles();
                throw;
            }
        }

        public void Dispose()
        {
            RestoreFiles();
            foreach (string path in Directory.GetFiles(_backupDirectory))
                File.Delete(path);
            Directory.Delete(_backupDirectory);
        }

        private void RestoreFiles()
        {
            foreach (string path in _protectedPaths)
            {
                if (_copies.TryGetValue(path, out string copy))
                    File.Copy(copy, path, true);
                else if (File.Exists(path))
                    File.Delete(path);
            }

            foreach (string backup in StoreBackups().Where(path => !_existingStoreBackups.Contains(path)))
                File.Delete(backup);
        }

        private string[] StoreBackups()
        {
            string directory = Path.GetDirectoryName(_profilePath);
            return Directory.Exists(directory)
                ? Directory.GetFiles(directory, Path.GetFileName(_profilePath) + ".backup-*")
                : Array.Empty<string>();
        }
    }
}
