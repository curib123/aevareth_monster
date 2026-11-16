using System;
using System.IO;
using UnityEngine;

namespace Aevareth.Core
{
    /// <summary>Owns default journey documents; explicit Editor tests use only project Temp storage.</summary>
    public static class JourneySavePaths
    {
#if UNITY_EDITOR
        private static readonly string Session = Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION");
        public static bool IsTestSession => !string.IsNullOrEmpty(Session);
        public static string DirectoryPath { get; } = ResolveDirectory(Session);

        public static string ResolveDirectory(string session)
        {
            if (string.IsNullOrEmpty(session)) return Application.persistentDataPath;
            if (session.Length > 80) throw new InvalidOperationException("The Editor test-session token is too long.");
            foreach (char c in session)
                if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') &&
                    !(c >= '0' && c <= '9') && c != '-' && c != '_')
                    throw new InvalidOperationException("Use only letters, digits, hyphens and underscores in the Editor test-session token.");

            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string directory = Path.Combine(project, "Temp", "AevarethTests", session);
            for (string current = directory; current.Length > project.Length; current = Path.GetDirectoryName(current))
                if (Directory.Exists(current) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException("Editor test storage must not traverse a symbolic link or junction.");
            return directory;
        }
#elif UNITY_ANDROID && DEVELOPMENT_BUILD && AEVARETH_ADS_NETWORK_TESTS
        // Dedicated ad-test players never read/write the normal journey documents.
        public static string DirectoryPath { get; } = Path.Combine(Application.persistentDataPath, "AdsDevelopment");
#else
        public static string DirectoryPath { get; } = Application.persistentDataPath;
#endif
        public static string ProfilePath { get; } = Path.Combine(DirectoryPath, "journey-profile.json");
        public static string WorldPath { get; } = Path.Combine(DirectoryPath, "world-progress.json");

        public static string PreferenceKey(string key)
        {
#if UNITY_EDITOR
            if (IsTestSession) return "Aevareth.Tests." + Session + "." + key;
#elif UNITY_ANDROID && DEVELOPMENT_BUILD && AEVARETH_ADS_NETWORK_TESTS
            return "Aevareth.AdsDevelopment." + key;
#endif
            return key;
        }
    }
}
