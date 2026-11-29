using System;
using System.IO;
using UnityEngine;

namespace Aevareth.Core
{
    /// <summary>Owns default journey documents; explicit Editor tests use only project Temp storage.</summary>
    public static class JourneySavePaths
    {
        public const string ProductTitle = "GodMon Monsters of the Gods";
        internal const string PreviousProductTitle = "GodMon: Monsters of the Gods";
        internal const string LegacyDesktopProduct = "aevareth_monster";
        internal const string LegacyDesktopCompany = "DefaultCompany";

#if UNITY_EDITOR
        private static readonly string Session = ReadSession();

        private static string ReadSession()
        {
            string session = Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION");
            if (!string.IsNullOrEmpty(session) || !Application.isBatchMode) return session;

            // Hosted test runners can forward explicit CLI arguments without forwarding arbitrary environment variables.
            session = ReadBatchSessionArgument(Environment.GetCommandLineArgs());
            if (!string.IsNullOrEmpty(session))
            {
                ResolveDirectory(session); // Apply the same path and symlink checks before publishing the token.
                Environment.SetEnvironmentVariable("AEVARETH_TEST_SESSION", session, EnvironmentVariableTarget.Process);
            }
            return session;
        }

        private static string ReadBatchSessionArgument(string[] arguments)
        {
            string session = null;
            for (int i = 0; i < arguments.Length; i++)
            {
                if (arguments[i] != "-aevarethTestSession") continue;
                if (session != null || i + 1 >= arguments.Length || string.IsNullOrEmpty(arguments[i + 1]) ||
                    arguments[i + 1].StartsWith("-", StringComparison.Ordinal))
                    throw new InvalidOperationException("Supply exactly one explicit -aevarethTestSession token.");
                session = arguments[++i];
            }
            return session;
        }
        public static bool IsTestSession => !string.IsNullOrEmpty(Session);
        public static string DirectoryPath { get; } = ResolveDirectory(Session);

        public static string ResolveDirectory(string session)
        {
            if (string.IsNullOrEmpty(session)) return DefaultDirectory();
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
        public static string DirectoryPath { get; } = DefaultDirectory();
#endif
        public static string ProfilePath { get; } = Path.Combine(DirectoryPath, "journey-profile.json");
        public static string WorldPath { get; } = Path.Combine(DirectoryPath, "world-progress.json");

        private static string DefaultDirectory()
        {
            string directory = Application.persistentDataPath;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX || UNITY_EDITOR_LINUX || UNITY_STANDALONE_LINUX
            return ResolveDesktopDirectory(directory, Application.companyName, Application.productName,
                Application.platform == RuntimePlatform.OSXPlayer);
#else
            return directory;
#endif
        }

        internal static bool UsesLegacyDesktopIdentity(string company, string product) =>
            company == LegacyDesktopCompany && (product == ProductTitle || product == PreviousProductTitle);

        internal static string ResolveDesktopDirectory(string directory, string company, string product, bool macPlayer)
        {
            if (!UsesLegacyDesktopIdentity(company, product)) return directory;
            string parent = Path.GetDirectoryName(directory);
            if (string.IsNullOrEmpty(parent)) return directory;
            if (!macPlayer) return Path.Combine(parent, LegacyDesktopProduct);

            // The macOS player also uses the Editor directory when it already exists.
            string prefix = "unity." + company + ".";
            string support = Path.GetFileName(directory).StartsWith(prefix, StringComparison.Ordinal)
                ? parent : Path.GetDirectoryName(parent);
            if (string.IsNullOrEmpty(support)) return directory;
            string editorDirectory = Path.Combine(support, company, LegacyDesktopProduct);
            return Directory.Exists(editorDirectory) ? editorDirectory : Path.Combine(support, prefix + LegacyDesktopProduct);
        }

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
