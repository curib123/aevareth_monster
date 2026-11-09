using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.Core
{
    /// <summary>
    /// Portable (.aevsave), versioned export/import of the two canonical journey documents, plus the
    /// New Game and backup-restore transactions. It reuses JourneyProfileStore and WorldSession for
    /// validation and never changes the automatic-save formats.
    /// </summary>
    public static class PortableJourneySaves
    {
        public const string Extension = "aevsave";
        public const int Format = 1;
        public const int MaximumBytes = 8 * 1024 * 1024;
        private const string ProfileName = "journey-profile.json";
        private const string WorldName = "world-progress.json";
        private const string BackupMarker = "backup.complete";
        private const string EmptyDigest = "empty";

        [Serializable]
        private sealed class Package
        {
            public int format;
            public string createdUtc;
            public bool testSession;
            public string appVersion;
            public int profileVersion;
            public int worldVersion;
            public string characterName;
            public string worldId;
            public string profile;
            public string world;
            public string digest;
        }

        [Serializable] private sealed class ProfileProbe { public int version; public string characterName; }
        [Serializable] private sealed class WorldProbe { public int version; public string currentMapId; }
        [Serializable] private sealed class Journal { public string backup; public string expectedDigest; public string kind; }

        private sealed class SaveFileException : Exception
        {
            public SaveProblem Problem { get; }
            public SaveFileException(SaveProblem problem, string message) : base(message) { Problem = problem; }
        }

        // ---- Default-location conveniences used by UI -------------------------------------------------
        public static bool HasLocalSave => HasSave(SaveLocation.Default);
        public static string SuggestedName => SuggestName(SaveLocation.Default.IsTestSession);

        public static string SuggestName(bool testSession) =>
            (testSession ? "Aevareth_TestSave_" : "Aevareth_Save_") +
            DateTime.Now.ToString("yyyy-MM-dd_HHmm", CultureInfo.InvariantCulture) + "." + Extension;

        public static bool HasSave(SaveLocation where) =>
            File.Exists(where.ProfilePath) || File.Exists(where.WorldPath);

        public static string WorldDisplayName(string worldId)
        {
            if (string.IsNullOrWhiteSpace(worldId)) return "Journey beginning";
            var words = worldId.Replace('_', '-').Split(new[] { '-', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < words.Length; i++)
                words[i] = char.ToUpperInvariant(words[i][0]) + words[i].Substring(1);
            return string.Join(" ", words);
        }

        // ---- Autosave status -----------------------------------------------------------------------
        public static AutosaveStatus GetAutosaveStatus(SaveLocation where)
        {
            string error = string.Empty;
            var root = AppRoot.Instance;
            if (root != null && SamePath(where.ProfilePath, JourneySavePaths.ProfilePath))
                error = !string.IsNullOrEmpty(root.ProfileLoadError) ? root.ProfileLoadError : root.World.LastError;
            if (!string.IsNullOrEmpty(error))
                return new AutosaveStatus(HasSave(where), false, null, "Autosave paused: saved data needs attention");
            DateTime? last = null;
            foreach (string path in new[] { where.ProfilePath, where.WorldPath })
                if (File.Exists(path))
                {
                    DateTime t = File.GetLastWriteTimeUtc(path);
                    if (!last.HasValue || t > last.Value) last = t;
                }
            return last.HasValue
                ? new AutosaveStatus(true, true, last, "Autosave on - saved " + last.Value.ToLocalTime().ToString("MMM d, HH:mm", CultureInfo.InvariantCulture))
                : new AutosaveStatus(false, true, null, "Autosave on - no progress saved yet");
        }

        // ---- Export ----------------------------------------------------------------------------------
        public static SaveOperationResult Export(string destination) => Export(SaveLocation.Default, destination);

        public static SaveOperationResult Export(SaveLocation where, string destination)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(destination)) throw new SaveFileException(SaveProblem.StorageFailure, "Choose where to save the file.");
                if (!File.Exists(where.ProfilePath)) throw new SaveFileException(SaveProblem.NoSave, "There is no saved journey to export yet.");
                string full = Path.GetFullPath(destination);
                if (SamePath(full, where.ProfilePath) || SamePath(full, where.WorldPath))
                    throw new SaveFileException(SaveProblem.StorageFailure, "A save cannot be exported over the active game save.");

                // Autosave writes are atomic, so each document is a complete committed snapshot.
                byte[] profile = File.ReadAllBytes(where.ProfilePath);
                byte[] world = File.Exists(where.WorldPath) ? File.ReadAllBytes(where.WorldPath) : Array.Empty<byte>();
                SavePreview preview = ValidateDocuments(where, profile, world, null);
                var package = new Package
                {
                    format = Format,
                    createdUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                    testSession = where.IsTestSession,
                    appVersion = Application.version,
                    profileVersion = JourneyProfile.CurrentSchemaVersion,
                    worldVersion = ProbeWorldVersion(world),
                    characterName = preview.CharacterName,
                    worldId = preview.WorldId,
                    profile = Convert.ToBase64String(profile),
                    world = Convert.ToBase64String(world),
                    digest = Digest(profile, world)
                };
                byte[] payload = Encoding.UTF8.GetBytes(JsonUtility.ToJson(package, true));
                if (payload.Length > MaximumBytes) throw new SaveFileException(SaveProblem.TooLarge, "The save is too large to export.");
                WriteAtomic(full, payload);
                return new SaveOperationResult(preview);
            }
            catch (Exception ex) { return Fail(ex, "The save could not be exported."); }
        }

        // ---- Preview / import -----------------------------------------------------------------------
        public static SaveOperationResult ReadPreview(string source) => ReadPreview(SaveLocation.Default, source);

        public static SaveOperationResult ReadPreview(SaveLocation where, string source)
        {
            try { return new SaveOperationResult(ReadPackage(where, source, out _, out _)); }
            catch (Exception ex) { return Fail(ex, "The save file could not be read."); }
        }

        public static SaveOperationResult Import(string source) => Import(SaveLocation.Default, source);

        public static SaveOperationResult Import(SaveLocation where, string source)
        {
            byte[] profile, world; SavePreview preview;
            try { preview = ReadPackage(where, source, out profile, out world); }
            catch (Exception ex) { return Fail(ex, "The save file could not be read."); }
            var result = Apply(where, "before-import", Digest(profile, world), profile, world);
            return result.Success ? new SaveOperationResult(preview) : result;
        }

        // ---- New game ---------------------------------------------------------------------------------
        public static SaveOperationResult StartNew() => StartNew(SaveLocation.Default);

        public static SaveOperationResult StartNew(SaveLocation where) =>
            Apply(where, "before-new", EmptyDigest, null, null);

        // ---- Backups ----------------------------------------------------------------------------------
        public static string[] ListBackups(SaveLocation where)
        {
            if (!Directory.Exists(where.BackupRoot)) return Array.Empty<string>();
            var names = new System.Collections.Generic.List<string>();
            foreach (string dir in Directory.GetDirectories(where.BackupRoot))
                if (File.Exists(Path.Combine(dir, BackupMarker))) names.Add(Path.GetFileName(dir));
            names.Sort(StringComparer.Ordinal);
            names.Reverse();
            return names.ToArray();
        }

        /// <summary>Restores a retained backup folder through the same all-or-nothing transaction.</summary>
        public static SaveOperationResult RestoreBackup(SaveLocation where, string backupName)
        {
            try
            {
                if (string.IsNullOrEmpty(backupName) || backupName != Path.GetFileName(backupName))
                    throw new SaveFileException(SaveProblem.Missing, "That backup does not exist.");
                string dir = Path.Combine(where.BackupRoot, backupName);
                if (!File.Exists(Path.Combine(dir, BackupMarker))) throw new SaveFileException(SaveProblem.Missing, "That backup does not exist.");
                string p = Path.Combine(dir, ProfileName), w = Path.Combine(dir, WorldName);
                byte[] profile = File.Exists(p) ? File.ReadAllBytes(p) : null;
                byte[] world = File.Exists(w) ? File.ReadAllBytes(w) : Array.Empty<byte>();
                if (profile == null) throw new SaveFileException(SaveProblem.Missing, "That backup holds no journey profile.");
                ValidateDocuments(where, profile, world, null);
                return Apply(where, "before-restore", Digest(profile, world), profile, world);
            }
            catch (Exception ex) { return Fail(ex, "The backup could not be restored."); }
        }

        // ---- Interrupted transaction recovery ---------------------------------------------------------
        /// <summary>
        /// Call before the live documents are read. If a previous import/new-game stopped part-way, the
        /// retained backup is restored unless the live documents already equal the intended result.
        /// </summary>
        public static bool RecoverInterruptedTransaction(SaveLocation where)
        {
            try
            {
                if (!File.Exists(where.JournalPath)) return false;
                var journal = JsonUtility.FromJson<Journal>(File.ReadAllText(where.JournalPath, Encoding.UTF8));
                if (journal == null || string.IsNullOrEmpty(journal.backup))
                { File.Delete(where.JournalPath); return false; }
                if (LiveDigest(where) == journal.expectedDigest)
                { File.Delete(where.JournalPath); return false; }
                string dir = Path.Combine(where.BackupRoot, Path.GetFileName(journal.backup));
                if (!File.Exists(Path.Combine(dir, BackupMarker))) return false; // Keep the journal; never guess.
                RestoreFromBackup(where, dir);
                File.Delete(where.JournalPath);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                Debug.LogWarning("An interrupted save operation could not be recovered yet: " + ex.Message);
                return false;
            }
        }

        // ---- Transaction core ---------------------------------------------------------------------------
        private static SaveOperationResult Apply(SaveLocation where, string label, string expectedDigest, byte[] profile, byte[] world)
        {
            string backup = null;
            bool journaled = false;
            try
            {
                if (HasSave(where))
                {
                    backup = Path.Combine(where.BackupRoot, label + "-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                    Directory.CreateDirectory(backup);
                    CopyIfExists(where.ProfilePath, Path.Combine(backup, ProfileName));
                    CopyIfExists(where.WorldPath, Path.Combine(backup, WorldName));
                    File.WriteAllText(Path.Combine(backup, BackupMarker), DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
                    WriteAtomic(where.JournalPath, Encoding.UTF8.GetBytes(JsonUtility.ToJson(new Journal
                    { backup = Path.GetFileName(backup), expectedDigest = expectedDigest, kind = label })));
                    journaled = true;
                }

                if (profile == null) { DeleteIfExists(where.ProfilePath); DeleteIfExists(where.WorldPath); }
                else
                {
                    WriteAtomic(where.ProfilePath, profile);
                    if (world != null && world.Length > 0) WriteAtomic(where.WorldPath, world);
                    else DeleteIfExists(where.WorldPath);
                }

                string reloadError = where.Reload != null ? where.Reload() : string.Empty;
                if (!string.IsNullOrEmpty(reloadError))
                    throw new SaveFileException(SaveProblem.InvalidProgress, "The saved game could not be reloaded.");
                if (journaled) DeleteIfExists(where.JournalPath);
                return new SaveOperationResult();
            }
            catch (Exception ex)
            {
                bool rollbackFailed = false;
                if (backup != null)
                {
                    try
                    {
                        RestoreFromBackup(where, backup);
                        where.Reload?.Invoke();
                        DeleteIfExists(where.JournalPath);
                    }
                    catch (Exception) { rollbackFailed = true; } // The journal stays so the next launch retries.
                }
                else if (profile != null)
                {
                    // There was nothing to restore, so remove anything partially written.
                    try { DeleteIfExists(where.ProfilePath); DeleteIfExists(where.WorldPath); where.Reload?.Invoke(); }
                    catch (Exception) { rollbackFailed = true; }
                }
                string message = ex is SaveFileException sf ? sf.Message : "Your progress was kept; the operation could not finish.";
                return new SaveOperationResult(SaveProblem.RolledBack, message, rollbackFailed);
            }
        }

        private static void RestoreFromBackup(SaveLocation where, string backup)
        {
            RestoreOne(Path.Combine(backup, ProfileName), where.ProfilePath);
            RestoreOne(Path.Combine(backup, WorldName), where.WorldPath);
        }

        private static void RestoreOne(string backup, string live)
        {
            if (File.Exists(backup)) WriteAtomic(live, File.ReadAllBytes(backup));
            else DeleteIfExists(live);
        }

        private static string LiveDigest(SaveLocation where)
        {
            if (!File.Exists(where.ProfilePath) && !File.Exists(where.WorldPath)) return EmptyDigest;
            if (!File.Exists(where.ProfilePath)) return "partial";
            byte[] world = File.Exists(where.WorldPath) ? File.ReadAllBytes(where.WorldPath) : Array.Empty<byte>();
            return Digest(File.ReadAllBytes(where.ProfilePath), world);
        }

        // ---- Package reading and validation -------------------------------------------------------------
        private static SavePreview ReadPackage(SaveLocation where, string source, out byte[] profile, out byte[] world)
        {
            if (string.IsNullOrWhiteSpace(source) || !File.Exists(source))
                throw new SaveFileException(SaveProblem.Missing, "The save file could not be found.");
            long length = new FileInfo(source).Length;
            if (length > MaximumBytes) throw new SaveFileException(SaveProblem.TooLarge, "That file is too large to be an Aevareth save.");
            if (length == 0) throw new SaveFileException(SaveProblem.NotASave, "That file is empty.");

            string text = File.ReadAllText(source, Encoding.UTF8).TrimStart('﻿', ' ', '\t', '\r', '\n');
            if (!text.StartsWith("{", StringComparison.Ordinal))
                throw new SaveFileException(SaveProblem.NotASave, "That is not an Aevareth save file.");
            Package package;
            try { package = JsonUtility.FromJson<Package>(text); }
            catch (ArgumentException) { throw new SaveFileException(SaveProblem.Corrupted, "The save file is damaged and cannot be read."); }
            if (package == null || package.format <= 0 || string.IsNullOrEmpty(package.profile) || string.IsNullOrEmpty(package.digest))
                throw new SaveFileException(SaveProblem.NotASave, "That is not an Aevareth save file.");
            if (package.format > Format)
                throw new SaveFileException(SaveProblem.Incompatible, "This save was made by a newer version of Aevareth. Update the game to load it.");
            if (package.testSession != where.IsTestSession)
                throw new SaveFileException(SaveProblem.WrongEnvironment, package.testSession
                    ? "This is a test save and cannot be loaded into a real adventure."
                    : "This is a real adventure save and cannot be loaded into a test session.");
            try
            {
                profile = Convert.FromBase64String(package.profile);
                world = Convert.FromBase64String(package.world ?? string.Empty);
            }
            catch (FormatException) { throw new SaveFileException(SaveProblem.Corrupted, "The save file is damaged and cannot be read."); }
            if (!string.Equals(Digest(profile, world), package.digest, StringComparison.OrdinalIgnoreCase))
                throw new SaveFileException(SaveProblem.Corrupted, "The save file failed its integrity check. It may be damaged or edited.");
            DateTime? created = DateTime.TryParse(package.createdUtc, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out DateTime parsed) ? parsed.ToUniversalTime() : (DateTime?)null;
            return ValidateDocuments(where, profile, world, created, package.format);
        }

        private static SavePreview ValidateDocuments(SaveLocation where, byte[] profile, byte[] world, DateTime? created, int format = Format)
        {
            if (profile == null || profile.Length == 0 || profile.Length > MaximumBytes || world.Length > MaximumBytes)
                throw new SaveFileException(SaveProblem.InvalidProgress, "The save contains no usable progress.");
            string folder = Path.Combine(where.Directory, "SaveValidation", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string profileFile = Path.Combine(folder, ProfileName);
                File.WriteAllBytes(profileFile, profile);
                var store = new JourneyProfileStore(profileFile);
                JourneyProfile loaded;
                try { loaded = store.Load(); }
                catch (Exception ex) when (ex is IOException || ex is ArgumentException)
                { throw new SaveFileException(SaveProblem.InvalidProgress, "The saved adventurer could not be read."); }
                if (!string.IsNullOrEmpty(store.LastLoadError))
                    throw new SaveFileException(SaveProblem.Incompatible, "The saved adventurer uses a format this version cannot read.");
                if (!loaded.HasCharacter)
                    throw new SaveFileException(SaveProblem.InvalidProgress, "The save has no adventurer.");
                string worldId = string.Empty;
                if (world.Length > 0)
                {
                    string worldFile = Path.Combine(folder, WorldName);
                    File.WriteAllBytes(worldFile, world);
                    var session = new WorldSession(worldFile);
                    if (!string.IsNullOrEmpty(session.LastError) || session.LoadedSaveVersion == 0)
                        throw new SaveFileException(SaveProblem.Incompatible, "The saved world progress is damaged or from a newer version.");
                    worldId = session.Progress.CurrentMapId;
                }
                return new SavePreview(loaded.CharacterName, worldId, created, format, world.Length > 0);
            }
            finally
            {
                try { Directory.Delete(folder, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static int ProbeWorldVersion(byte[] world)
        {
            if (world.Length == 0) return 0;
            try { return JsonUtility.FromJson<WorldProbe>(Encoding.UTF8.GetString(world)).version; }
            catch (ArgumentException) { return 0; }
        }

        public static string Digest(byte[] profile, byte[] world)
        {
            using (var sha = SHA256.Create())
            {
                byte[] combined = new byte[profile.Length + world.Length + 8];
                Buffer.BlockCopy(BitConverter.GetBytes((long)profile.Length), 0, combined, 0, 8);
                Buffer.BlockCopy(profile, 0, combined, 8, profile.Length);
                Buffer.BlockCopy(world, 0, combined, profile.Length + 8, world.Length);
                return BitConverter.ToString(sha.ComputeHash(combined)).Replace("-", "").ToLowerInvariant();
            }
        }

        // ---- File helpers -----------------------------------------------------------------------------
        private static SaveOperationResult Fail(Exception ex, string fallback)
        {
            if (ex is SaveFileException sf) return new SaveOperationResult(sf.Problem, sf.Message);
            if (ex is IOException || ex is UnauthorizedAccessException)
                return new SaveOperationResult(SaveProblem.StorageFailure, "The device storage could not be used. Check free space and try again.");
            Debug.LogWarning(fallback + " " + ex.GetType().Name + ": " + ex.Message);
            return new SaveOperationResult(SaveProblem.StorageFailure, fallback);
        }

        private static bool SamePath(string a, string b) =>
            string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

        private static void CopyIfExists(string from, string to) { if (File.Exists(from)) File.Copy(from, to, false); }
        private static void DeleteIfExists(string path) { if (File.Exists(path)) File.Delete(path); }

        private static void WriteAtomic(string path, byte[] bytes)
        {
            string directory = Path.GetDirectoryName(Path.GetFullPath(path));
            Directory.CreateDirectory(directory);
            string temporary = path + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (File.Exists(path))
                {
                    try { JourneyFileReplacement.ReplaceExisting(temporary, path); }
                    catch (PlatformNotSupportedException) { File.Copy(temporary, path, true); }
                }
                else File.Move(temporary, path);
            }
            finally { try { if (File.Exists(temporary)) File.Delete(temporary); } catch (IOException) { } }
        }
    }
}
