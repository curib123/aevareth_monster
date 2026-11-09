using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.Core
{
    /// <summary>Portable, versioned export/import of the two canonical journey documents.
    /// Does not alter the automatic save format or the in-memory session.</summary>
    public static class PortableJourneySaves
    {
        public const string Extension = "aevsave";
        private const int Format = 1;
        private const int MaximumBytes = 8 * 1024 * 1024;

        [Serializable]
        private sealed class Package
        {
            public int format;
            public string createdUtc;
            public bool testSession;
            public string profile;
            public string world;
            public string digest;
        }

        [Serializable] private sealed class ProfilePreview { public string characterName; }
        [Serializable] private sealed class WorldPreview { public string currentMapId; }

        public static bool HasLocalSave => File.Exists(JourneySavePaths.ProfilePath) || File.Exists(JourneySavePaths.WorldPath);
        public static string SuggestedName => "Aevareth_Save_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + "." + Extension;

        public static bool TryExport(string destination, out string error)
        {
            error = string.Empty;
            try
            {
                if (!HasLocalSave) throw new InvalidDataException("No saved journey is available.");
                if (string.Equals(Path.GetFullPath(destination), Path.GetFullPath(JourneySavePaths.ProfilePath), StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(Path.GetFullPath(destination), Path.GetFullPath(JourneySavePaths.WorldPath), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Cannot export over an active game save.");
                // Read a consistent autosaved snapshot. The caller should not export during a transition.
                var profile = File.ReadAllBytes(JourneySavePaths.ProfilePath);
                var world = File.Exists(JourneySavePaths.WorldPath)
                    ? File.ReadAllBytes(JourneySavePaths.WorldPath) : Array.Empty<byte>();
                ValidateDocuments(profile, world);
                var package = new Package
                {
                    format = Format,
                    createdUtc = DateTime.UtcNow.ToString("o"),
                    testSession = IsTestSession,
                    profile = Convert.ToBase64String(profile),
                    world = Convert.ToBase64String(world),
                    digest = Digest(profile, world)
                };
                byte[] payload = Encoding.UTF8.GetBytes(JsonUtility.ToJson(package, true));
                if (payload.Length > MaximumBytes) throw new InvalidDataException("The save package exceeds the size limit.");
                WriteSafely(destination, payload);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                       ex is ArgumentException || ex is FormatException ||
                                       ex is CryptographicException)
            { error = ex.Message; return false; }
        }

        public static bool TryImport(string source, out string error)
        {
            error = string.Empty;
            try
            {
                if (new FileInfo(source).Length > MaximumBytes)
                    throw new InvalidDataException("The save file is too large.");
                var package = JsonUtility.FromJson<Package>(File.ReadAllText(source, Encoding.UTF8));
                if (package == null || package.format != Format)
                    throw new InvalidDataException("Unsupported Aevareth save file.");
                if (package.testSession != IsTestSession)
                    throw new InvalidDataException("Test and production saves cannot be interchanged.");
                var profile = Convert.FromBase64String(package.profile ?? "");
                var world = Convert.FromBase64String(package.world ?? "");
                if (!string.Equals(Digest(profile, world), package.digest, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The saved game's integrity check failed.");
                ValidateDocuments(profile, world);

                // Create a complete recovery snapshot before touching any live save.
                string backup = Path.Combine(JourneySavePaths.DirectoryPath, "SaveBackups",
                    "before-import-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff") + "-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(backup);
                BackupExisting(backup);
                try
                {
                    WriteSafely(JourneySavePaths.ProfilePath, profile);
                    if (world.Length > 0) WriteSafely(JourneySavePaths.WorldPath, world);
                    else if (File.Exists(JourneySavePaths.WorldPath)) File.Delete(JourneySavePaths.WorldPath);
                    AppRoot.Instance?.ReloadJourneyFromDisk();
                    if (AppRoot.Instance != null &&
                        (!string.IsNullOrEmpty(AppRoot.Instance.ProfileLoadError) ||
                         !string.IsNullOrEmpty(AppRoot.Instance.World.LastError)))
                        throw new InvalidDataException("The imported save could not be reloaded.");
                }
                catch
                {
                    RestoreExisting(backup);
                    AppRoot.Instance?.ReloadJourneyFromDisk();
                    throw;
                }
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                       ex is ArgumentException || ex is FormatException ||
                                       ex is CryptographicException)
            { error = ex.Message; return false; }
        }

        public static bool TryStartNew(out string error)
        {
            error = string.Empty;
            string backup = null;
            try
            {
                if (File.Exists(JourneySavePaths.ProfilePath) || File.Exists(JourneySavePaths.WorldPath))
                {
                    backup = Path.Combine(JourneySavePaths.DirectoryPath, "SaveBackups",
                        "before-new-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff") + "-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(backup);
                    BackupExisting(backup);
                }
                try
                {
                    if (File.Exists(JourneySavePaths.ProfilePath)) File.Delete(JourneySavePaths.ProfilePath);
                    if (File.Exists(JourneySavePaths.WorldPath)) File.Delete(JourneySavePaths.WorldPath);
                    AppRoot.Instance?.ReloadJourneyFromDisk();
                }
                catch
                {
                    if (backup != null) RestoreExisting(backup);
                    AppRoot.Instance?.ReloadJourneyFromDisk();
                    throw;
                }
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            { error = ex.Message; return false; }
        }

        public static bool TryReadPreview(string source, out string createdUtc, out string error)
        {
            createdUtc = string.Empty; error = string.Empty;
            try
            {
                if (new FileInfo(source).Length > MaximumBytes) throw new InvalidDataException("Save file is too large.");
                var p = JsonUtility.FromJson<Package>(File.ReadAllText(source, Encoding.UTF8));
                if (p == null || p.format != Format) throw new InvalidDataException("Unsupported save file.");
                if (p.testSession != IsTestSession) throw new InvalidDataException("A test-session save cannot be loaded in a production session.");
                var profile = Convert.FromBase64String(p.profile ?? "");
                var world = Convert.FromBase64String(p.world ?? "");
                if (Digest(profile, world) != p.digest) throw new InvalidDataException("Save file checksum mismatch.");
                ValidateDocuments(profile, world);
                var identity = JsonUtility.FromJson<ProfilePreview>(Encoding.UTF8.GetString(profile));
                var location = world.Length == 0 ? null : JsonUtility.FromJson<WorldPreview>(Encoding.UTF8.GetString(world));
                string adventurer = string.IsNullOrWhiteSpace(identity?.characterName) ? "New adventurer" : identity.characterName;
                string region = string.IsNullOrWhiteSpace(location?.currentMapId) ? "Journey beginning" : location.currentMapId;
                createdUtc = adventurer + " / " + region + " / " + p.createdUtc;
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                       ex is ArgumentException || ex is FormatException ||
                                       ex is CryptographicException)
            { error = ex.Message; return false; }
        }

        private static bool IsTestSession
        {
            get
            {
#if UNITY_EDITOR
                return JourneySavePaths.IsTestSession;
#else
                return false;
#endif
            }
        }

        private static void ValidateDocuments(byte[] profile, byte[] world)
        {
            if (profile.Length == 0 || profile.Length > MaximumBytes || world.Length > MaximumBytes)
                throw new InvalidDataException("The save data is empty or too large.");
            string folder = Path.Combine(JourneySavePaths.DirectoryPath, "SaveValidation", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string profileFile = Path.Combine(folder, "profile.json");
                File.WriteAllBytes(profileFile, profile);
                var store = new JourneyProfileStore(profileFile);
                store.Load();
                if (!string.IsNullOrEmpty(store.LastLoadError))
                    throw new InvalidDataException(store.LastLoadError);
                if (world.Length > 0)
                {
                    string worldFile = Path.Combine(folder, "world.json");
                    File.WriteAllBytes(worldFile, world);
                    var session = new WorldSession(worldFile);
                    if (!string.IsNullOrEmpty(session.LastError) || session.LoadedSaveVersion == 0)
                        throw new InvalidDataException("Saved world progress is invalid: " + session.LastError);
                }
            }
            finally
            {
                try { Directory.Delete(folder, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static string Digest(byte[] profile, byte[] world)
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

        private static void BackupExisting(string directory)
        {
            if (File.Exists(JourneySavePaths.ProfilePath))
                File.Copy(JourneySavePaths.ProfilePath, Path.Combine(directory, "journey-profile.json"));
            if (File.Exists(JourneySavePaths.WorldPath))
                File.Copy(JourneySavePaths.WorldPath, Path.Combine(directory, "world-progress.json"));
        }

        private static void RestoreExisting(string directory)
        {
            RestoreOne(Path.Combine(directory, "journey-profile.json"), JourneySavePaths.ProfilePath);
            RestoreOne(Path.Combine(directory, "world-progress.json"), JourneySavePaths.WorldPath);
        }

        private static void RestoreOne(string backup, string live)
        {
            if (File.Exists(backup)) File.Copy(backup, live, true);
            else if (File.Exists(live)) File.Delete(live);
        }

        private static void WriteSafely(string path, byte[] bytes)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A file path is required.");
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
                    try { File.Replace(temporary, path, null); }
                    catch (PlatformNotSupportedException) { File.Copy(temporary, path, true); }
                }
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
