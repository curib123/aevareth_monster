using System;
using System.IO;
using System.Linq;
using Aevareth.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicit signed APK or Android App Bundle build entry point for the current project.</summary>
    public static class AndroidReleaseBuild
    {
        public static void Build()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Android release builds require a scoped Editor test session in batch mode.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();

            string output = Path.GetFullPath(Required("AEVARETH_ANDROID_OUTPUT"));
            string receipt = Path.GetFullPath(Required("AEVARETH_ANDROID_RECEIPT"));
            string assets = Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar;
            bool appBundle = output.EndsWith(".aab", StringComparison.OrdinalIgnoreCase);
            if ((!appBundle && !output.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) || File.Exists(output) ||
                output.StartsWith(assets, StringComparison.OrdinalIgnoreCase) ||
                !receipt.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || File.Exists(receipt) ||
                receipt.StartsWith(assets, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Use new APK or AAB and receipt paths outside Assets.");

            string keystore = Path.GetFullPath(Required("AEVARETH_ANDROID_KEYSTORE"));
            string alias = Required("AEVARETH_ANDROID_KEY_ALIAS");
            string password = Required("AEVARETH_ANDROID_KEY_PASSWORD");
            string version = Required("AEVARETH_ANDROID_VERSION");
            if (!int.TryParse(Required("AEVARETH_ANDROID_VERSION_CODE"), out int versionCode) || versionCode < 1 || !File.Exists(keystore))
                throw new InvalidOperationException("An existing signing key and positive version code are required.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException("Start Unity with -buildTarget Android before invoking this method.");
            if (string.IsNullOrWhiteSpace(PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android)))
                throw new InvalidOperationException("Configure the existing Android application identifier before building.");

            string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            string[] established = { "Bootstrap/Bootstrap", "Onboarding/Onboarding", "Character Creation/Character Creation",
                "Starter Selection/Starter Selection", "Home/Home", "World Map/World Map", "Battle/Battle" };
            if (!scenes.Take(established.Length).SequenceEqual(established.Select(path => "Assets/_Aevareth_Monster_Realm/Scenes/" + path + ".unity")) ||
                !scenes.Contains("Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity") ||
                !scenes.Contains("Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Tideglass Coast.unity") ||
                scenes.Any(scene => !scene.StartsWith("Assets/_Aevareth_Monster_Realm/Scenes/") || !File.Exists(scene)))
                throw new InvalidOperationException("The authored game and platformer scenes must be enabled, Bootstrap first.");

            WithRestoredSettings(() =>
            {
                PlayerSettings.bundleVersion = version;
                PlayerSettings.Android.bundleVersionCode = versionCode;
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
                PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
                PlayerSettings.allowedAutorotateToPortrait = true;
                PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
                PlayerSettings.allowedAutorotateToLandscapeLeft = false;
                PlayerSettings.allowedAutorotateToLandscapeRight = false;
                PlayerSettings.Android.splitApplicationBinary = false;
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = keystore;
                PlayerSettings.Android.keyaliasName = alias;
                PlayerSettings.Android.keystorePass = password;
                PlayerSettings.Android.keyaliasPass = password;
                // Gradle failure diagnostics can include inherited process environment.
                Environment.SetEnvironmentVariable("AEVARETH_ANDROID_KEY_PASSWORD", null, EnvironmentVariableTarget.Process);
                EditorUserBuildSettings.buildAppBundle = appBundle;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
                EditorUserBuildSettings.development = false;
                EditorUserBuildSettings.allowDebugging = false;
                EditorUserBuildSettings.connectProfiler = false;
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                Directory.CreateDirectory(Path.GetDirectoryName(receipt));
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = output,
                    target = BuildTarget.Android,
                    // Android ZIP reduces download size without changing asset fidelity.
                    options = BuildOptions.None
                });
                var result = new Receipt
                {
                    completedUtc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion,
                    platform = report.summary.platform.ToString(), result = report.summary.result.ToString(),
                    backend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android).ToString(),
                    architectures = PlayerSettings.Android.targetArchitectures.ToString(),
                    applicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),
                    version = version, versionCode = versionCode, minSdk = 26, targetSdk = 36, appBundle = appBundle,
                    graphicsApis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android).Select(api => api.ToString()).ToArray(),
                    scenes = scenes, developmentBuild = false, customSigning = true,
                    bytes = report.summary.totalSize, seconds = report.summary.totalTime.TotalSeconds,
                    errors = report.summary.totalErrors, warnings = report.summary.totalWarnings, apk = appBundle ? null : output, artifact = output,
                    messages = report.steps.SelectMany(step => step.messages)
                        .Where(message => message.type == LogType.Warning || message.type == LogType.Error || message.type == LogType.Exception)
                        .Select(message => message.type + ": " + (message.content ?? string.Empty).Replace(password, "[REDACTED]")).Distinct().ToArray()
                };
                File.WriteAllText(receipt, JsonUtility.ToJson(result, true));
                if (report.summary.result != BuildResult.Succeeded || !File.Exists(output))
                    throw new InvalidOperationException("Android build failed; inspect the build receipt and Editor log.");
                Debug.Log("AEVARETH_ANDROID_BUILD_SUCCEEDED " + output);
            });
        }

        private static void WithRestoredSettings(Action action)
        {
            var previous = new BuildSettingsSnapshot();
            try { action(); }
            finally { previous.Restore(); }
        }

        private sealed class BuildSettingsSnapshot
        {
            private readonly string _version = PlayerSettings.bundleVersion;
            private readonly int _versionCode = PlayerSettings.Android.bundleVersionCode;
            private readonly AndroidSdkVersions _minSdk = PlayerSettings.Android.minSdkVersion;
            private readonly AndroidSdkVersions _targetSdk = PlayerSettings.Android.targetSdkVersion;
            private readonly AndroidArchitecture _architectures = PlayerSettings.Android.targetArchitectures;
            private readonly ScriptingImplementation _backend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android);
            private readonly UIOrientation _orientation = PlayerSettings.defaultInterfaceOrientation;
            private readonly bool _portrait = PlayerSettings.allowedAutorotateToPortrait;
            private readonly bool _portraitUpsideDown = PlayerSettings.allowedAutorotateToPortraitUpsideDown;
            private readonly bool _landscapeLeft = PlayerSettings.allowedAutorotateToLandscapeLeft;
            private readonly bool _landscapeRight = PlayerSettings.allowedAutorotateToLandscapeRight;
            private readonly bool _split = PlayerSettings.Android.splitApplicationBinary;
            private readonly bool _customKeystore = PlayerSettings.Android.useCustomKeystore;
            private readonly string _keystore = PlayerSettings.Android.keystoreName;
            private readonly string _alias = PlayerSettings.Android.keyaliasName;
            private readonly string _keystorePassword = PlayerSettings.Android.keystorePass;
            private readonly string _aliasPassword = PlayerSettings.Android.keyaliasPass;
            private readonly bool _bundle = EditorUserBuildSettings.buildAppBundle;
            private readonly bool _export = EditorUserBuildSettings.exportAsGoogleAndroidProject;
            private readonly bool _development = EditorUserBuildSettings.development;
            private readonly bool _debugging = EditorUserBuildSettings.allowDebugging;
            private readonly bool _profiler = EditorUserBuildSettings.connectProfiler;

            public void Restore()
            {
                if (PlayerSettings.bundleVersion != _version) PlayerSettings.bundleVersion = _version;
                if (PlayerSettings.Android.bundleVersionCode != _versionCode) PlayerSettings.Android.bundleVersionCode = _versionCode;
                if (PlayerSettings.Android.minSdkVersion != _minSdk) PlayerSettings.Android.minSdkVersion = _minSdk;
                if (PlayerSettings.Android.targetSdkVersion != _targetSdk) PlayerSettings.Android.targetSdkVersion = _targetSdk;
                if (PlayerSettings.Android.targetArchitectures != _architectures) PlayerSettings.Android.targetArchitectures = _architectures;
                if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) != _backend)
                    PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, _backend);
                if (PlayerSettings.defaultInterfaceOrientation != _orientation) PlayerSettings.defaultInterfaceOrientation = _orientation;
                if (PlayerSettings.allowedAutorotateToPortrait != _portrait) PlayerSettings.allowedAutorotateToPortrait = _portrait;
                if (PlayerSettings.allowedAutorotateToPortraitUpsideDown != _portraitUpsideDown) PlayerSettings.allowedAutorotateToPortraitUpsideDown = _portraitUpsideDown;
                if (PlayerSettings.allowedAutorotateToLandscapeLeft != _landscapeLeft) PlayerSettings.allowedAutorotateToLandscapeLeft = _landscapeLeft;
                if (PlayerSettings.allowedAutorotateToLandscapeRight != _landscapeRight) PlayerSettings.allowedAutorotateToLandscapeRight = _landscapeRight;
                if (PlayerSettings.Android.splitApplicationBinary != _split) PlayerSettings.Android.splitApplicationBinary = _split;
                if (PlayerSettings.Android.keystoreName != _keystore) PlayerSettings.Android.keystoreName = _keystore;
                if (PlayerSettings.Android.keyaliasName != _alias) PlayerSettings.Android.keyaliasName = _alias;
                if (PlayerSettings.Android.keystorePass != _keystorePassword) PlayerSettings.Android.keystorePass = _keystorePassword;
                if (PlayerSettings.Android.keyaliasPass != _aliasPassword) PlayerSettings.Android.keyaliasPass = _aliasPassword;
                if (PlayerSettings.Android.useCustomKeystore != _customKeystore) PlayerSettings.Android.useCustomKeystore = _customKeystore;
                if (EditorUserBuildSettings.buildAppBundle != _bundle) EditorUserBuildSettings.buildAppBundle = _bundle;
                if (EditorUserBuildSettings.exportAsGoogleAndroidProject != _export) EditorUserBuildSettings.exportAsGoogleAndroidProject = _export;
                if (EditorUserBuildSettings.development != _development) EditorUserBuildSettings.development = _development;
                if (EditorUserBuildSettings.allowDebugging != _debugging) EditorUserBuildSettings.allowDebugging = _debugging;
                if (EditorUserBuildSettings.connectProfiler != _profiler) EditorUserBuildSettings.connectProfiler = _profiler;
            }
        }

        private static string Required(string name)
        {
            string value = Environment.GetEnvironmentVariable(name);
            if (string.IsNullOrEmpty(value)) throw new InvalidOperationException("Missing build environment variable: " + name);
            return value;
        }

        [Serializable]
        private sealed class Receipt
        {
            public string completedUtc, unity, platform, result, backend, architectures, applicationId, version, apk, artifact;
            public string[] scenes, graphicsApis, messages;
            public bool developmentBuild, customSigning, appBundle;
            public ulong bytes;
            public double seconds;
            public int errors, warnings, versionCode, minSdk, targetSdk;
        }
    }
}
