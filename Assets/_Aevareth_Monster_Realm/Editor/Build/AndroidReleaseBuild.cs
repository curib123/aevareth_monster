using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicit APK build entry point. Run only in an isolated validation copy.</summary>
    public static class AndroidReleaseBuild
    {
        public static void Build()
        {
            if (!Application.isBatchMode || PlayerSettings.companyName != "CodexValidation" ||
                PlayerSettings.productName != "AevarethExplorationValidated")
                throw new InvalidOperationException("Android release builds require the isolated validation identity in batch mode.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException("Start Unity with -buildTarget Android before invoking this method.");

            string output = Path.GetFullPath(Required("AEVARETH_ANDROID_OUTPUT"));
            string receipt = Path.GetFullPath(Required("AEVARETH_ANDROID_RECEIPT"));
            string keystore = Path.GetFullPath(Required("AEVARETH_ANDROID_KEYSTORE"));
            string alias = Required("AEVARETH_ANDROID_KEY_ALIAS");
            string password = Required("AEVARETH_ANDROID_KEY_PASSWORD");
            string version = Required("AEVARETH_ANDROID_VERSION");
            int versionCode = int.Parse(Required("AEVARETH_ANDROID_VERSION_CODE"));
            string assets = Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar;
            if (!output.EndsWith(".apk", StringComparison.OrdinalIgnoreCase) || File.Exists(output) ||
                output.StartsWith(assets, StringComparison.OrdinalIgnoreCase) ||
                !receipt.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || File.Exists(receipt) ||
                receipt.StartsWith(assets, StringComparison.OrdinalIgnoreCase) || !File.Exists(keystore) || versionCode < 1)
                throw new InvalidOperationException("Use new APK/receipt paths outside Assets and an existing signing key.");

            string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            string[] established = { "Bootstrap/Bootstrap", "Onboarding/Onboarding", "Character Creation/Character Creation",
                "Starter Selection/Starter Selection", "Home/Home", "World Map/World Map", "Battle/Battle" };
            if (!scenes.Take(established.Length).SequenceEqual(established.Select(path => "Assets/_Aevareth_Monster_Realm/Scenes/" + path + ".unity")) ||
                !scenes.Contains("Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity") ||
                !scenes.Contains("Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Tideglass Coast.unity") ||
                scenes.Any(scene => !scene.StartsWith("Assets/_Aevareth_Monster_Realm/Scenes/") || !File.Exists(scene)))
                throw new InvalidOperationException("The authored game and platformer scenes must be enabled, Bootstrap first.");

            // The runner restores the complete isolated ProjectSettings file after Unity exits.
            // No scene authoring, gameplay mutation, save loading or package update occurs here.
            PlayerSettings.companyName = "Curib";
            PlayerSettings.productName = "Aevareth Monster Realm";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.curib123.aevarethmonster");
            PlayerSettings.bundleVersion = version;
            PlayerSettings.Android.bundleVersionCode = versionCode;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.Android.splitApplicationBinary = false;
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = keystore;
            PlayerSettings.Android.keyaliasName = alias;
            PlayerSettings.Android.keystorePass = password;
            PlayerSettings.Android.keyaliasPass = password;
            // Unity has accepted the signing credentials. Gradle failure diagnostics
            // include the process environment, so do not let child tools inherit it.
            Environment.SetEnvironmentVariable("AEVARETH_ANDROID_KEY_PASSWORD", null, EnvironmentVariableTarget.Process);
            password = null;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            EditorUserBuildSettings.development = false;
            EditorUserBuildSettings.allowDebugging = false;
            EditorUserBuildSettings.connectProfiler = false;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                Directory.CreateDirectory(Path.GetDirectoryName(receipt));
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = output,
                    target = BuildTarget.Android,
                    options = BuildOptions.CompressWithLz4HC
                });
                var result = new Receipt
                {
                    completedUtc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion,
                    platform = report.summary.platform.ToString(), result = report.summary.result.ToString(),
                    backend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android).ToString(),
                    architectures = PlayerSettings.Android.targetArchitectures.ToString(),
                    applicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),
                    version = version, versionCode = versionCode, minSdk = 26, targetSdk = 36,
                    graphicsApis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android).Select(api => api.ToString()).ToArray(),
                    scenes = scenes, developmentBuild = false, customSigning = true,
                    bytes = report.summary.totalSize, seconds = report.summary.totalTime.TotalSeconds,
                    errors = report.summary.totalErrors, warnings = report.summary.totalWarnings, apk = output,
                    messages = report.steps.SelectMany(step => step.messages)
                        .Where(message => message.type == LogType.Warning || message.type == LogType.Error || message.type == LogType.Exception)
                        .Select(message => message.type + ": " + message.content).Distinct().ToArray()
                };
                File.WriteAllText(receipt, JsonUtility.ToJson(result, true));
                if (report.summary.result != BuildResult.Succeeded || !File.Exists(output))
                    throw new InvalidOperationException("Android build failed; inspect the build receipt and Editor log.");
                Debug.Log("AEVARETH_ANDROID_BUILD_SUCCEEDED " + output);
            }
            finally
            {
                PlayerSettings.Android.keystorePass = "";
                PlayerSettings.Android.keyaliasPass = "";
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
            public string completedUtc, unity, platform, result, backend, architectures, applicationId, version, apk;
            public string[] scenes, graphicsApis, messages;
            public bool developmentBuild, customSigning;
            public ulong bytes;
            public double seconds;
            public int errors, warnings, versionCode, minSdk, targetSdk;
        }
    }
}
