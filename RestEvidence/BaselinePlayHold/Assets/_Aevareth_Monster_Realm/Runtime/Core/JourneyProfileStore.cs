using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Aevareth.Core
{
    /// <summary>Stores journey choices at an explicitly owned file path.</summary>
    public sealed class JourneyProfileStore
    {
        [Serializable]
        private sealed class ProfileData
        {
            public int version;
            public string characterId;
            public string starterId;
            public string characterName;
            public int characterAge;
        }

        public string FilePath { get; }

        public JourneyProfileStore(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("A profile file path is required.", nameof(filePath));

            FilePath = Path.GetFullPath(filePath);
        }

        public JourneyProfile Load()
        {
            if (!File.Exists(FilePath))
                return new JourneyProfile();

            // Read failures reach the owner; malformed data stays untouched for recovery.
            string json = File.ReadAllText(FilePath, Encoding.UTF8);
            try
            {
                ProfileData data = JsonUtility.FromJson<ProfileData>(json);
                if (data == null || (data.version != 1 && data.version != JourneyProfile.CurrentSchemaVersion))
                    return new JourneyProfile();

                // Legacy choices remain intact until the owner explicitly saves the missing details.
                return data.version == 1
                    ? new JourneyProfile(data.characterId, data.starterId)
                    : new JourneyProfile(data.characterId, data.starterId, data.characterName, data.characterAge);
            }
            catch (ArgumentException)
            {
                return new JourneyProfile();
            }
        }

        public void Save(JourneyProfile profile)
        {
            if (profile == null)
                throw new ArgumentNullException(nameof(profile));

            string directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var data = new ProfileData
            {
                version = profile.SchemaVersion,
                characterId = profile.CharacterId,
                starterId = profile.StarterId,
                characterName = profile.CharacterName,
                characterAge = profile.CharacterAge
            };
            string temporaryPath = FilePath + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write,
                           FileShare.None))
                {
                    using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, true))
                    {
                        writer.Write(JsonUtility.ToJson(data, true));
                        writer.Flush();
                    }
                    stream.Flush(true);
                }

                if (File.Exists(FilePath))
                {
                    // Preserve the complete old document, including unknown or corrupted data.
                    string backupPath = FilePath + ".backup-" +
                        DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff") + "-" + Guid.NewGuid().ToString("N");
                    File.Copy(FilePath, backupPath);
                    try
                    {
                        File.Replace(temporaryPath, FilePath, null);
                    }
                    catch (PlatformNotSupportedException)
                    {
                        // Some player filesystems cannot replace atomically; the backup is retained.
                        File.Copy(temporaryPath, FilePath, true);
                    }
                }
                else
                {
                    File.Move(temporaryPath, FilePath);
                }
            }
            finally
            {
                try
                {
                    if (File.Exists(temporaryPath))
                        File.Delete(temporaryPath);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
