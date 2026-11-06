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
    /// <summary>Builds a debug-signed, non-development APK for an explicit device playtest.</summary>
    public static class AndroidPlaytestBuild
    {
        private const string SceneRoot = "Assets/_Aevareth_Monster_Realm/Scenes/";

        public static void Build()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("A batch Editor and AEVARETH_TEST_SESSION are required.");
            JourneySavePaths.ResolveDirectory(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException("Start the batch Editor with -buildTarget Android.");

            string output = NewPath("AEVARETH_PLAYTEST_APK", ".apk");
            string receiptPath = NewPath("AEVARETH_PLAYTEST_RECEIPT", ".json");
            string identifier = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            if (string.IsNullOrWhiteSpace(identifier))
                throw new InvalidOperationException("The current Android application identifier is not configured.");

            string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            string[] established = { "Bootstrap/Bootstrap", "Onboarding/Onboarding", "Character Creation/Character Creation",
                "Starter Selection/Starter Selection", "Home/Home", "World Map/World Map", "Battle/Battle" };
            if (!scenes.Take(established.Length).SequenceEqual(established.Select(path => SceneRoot + path + ".unity")) ||
                !scenes.Contains(SceneRoot + "Platformer/Verdant Reach.unity") ||
                scenes.Any(scene => !scene.StartsWith(SceneRoot, StringComparison.Ordinal) || !File.Exists(scene)))
                throw new InvalidOperationException("The enabled game scenes must exist, with Bootstrap first and Verdant Reach included.");

            var backend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android);
            var architectures = PlayerSettings.Android.targetArchitectures;
            var orientation = PlayerSettings.defaultInterfaceOrientation;
            bool portrait = PlayerSettings.allowedAutorotateToPortrait;
            bool upsideDown = PlayerSettings.allowedAutorotateToPortraitUpsideDown;
            bool landscapeLeft = PlayerSettings.allowedAutorotateToLandscapeLeft;
            bool landscapeRight = PlayerSettings.allowedAutorotateToLandscapeRight;
            bool customKeystore = PlayerSettings.Android.useCustomKeystore;
            bool splitBinary = PlayerSettings.Android.splitApplicationBinary;
            bool appBundle = EditorUserBuildSettings.buildAppBundle;
            bool exportProject = EditorUserBuildSettings.exportAsGoogleAndroidProject;
            bool development = EditorUserBuildSettings.development;
            bool debugging = EditorUserBuildSettings.allowDebugging;
            bool profiler = EditorUserBuildSettings.connectProfiler;
            try
            {
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
                PlayerSettings.allowedAutorotateToPortrait = true;
                PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
                PlayerSettings.allowedAutorotateToLandscapeLeft = false;
                PlayerSettings.allowedAutorotateToLandscapeRight = false;
                PlayerSettings.Android.useCustomKeystore = false;
                PlayerSettings.Android.splitApplicationBinary = false;
                EditorUserBuildSettings.buildAppBundle = false;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
                EditorUserBuildSettings.development = false;
                EditorUserBuildSettings.allowDebugging = false;
                EditorUserBuildSettings.connectProfiler = false;
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                Directory.CreateDirectory(Path.GetDirectoryName(receiptPath));
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = output,
                    target = BuildTarget.Android,
                    // Android ZIP reduces download size without changing asset fidelity.
                    options = BuildOptions.DetailedBuildReport
                });
                var packed = report.packedAssets.SelectMany(file => file.contents.Select(asset => new
                {
                    file = file.shortPath,
                    asset,
                    path = string.IsNullOrEmpty(asset.sourceAssetPath)
                        ? AssetDatabase.GUIDToAssetPath(asset.sourceAssetGUID.ToString()) : asset.sourceAssetPath
                })).ToArray();
                var receipt = new Receipt
                {
                    completedUtc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion,
                    result = report.summary.result.ToString(), apk = output, applicationId = identifier,
                    company = PlayerSettings.companyName, product = PlayerSettings.productName,
                    version = PlayerSettings.bundleVersion, versionCode = PlayerSettings.Android.bundleVersionCode,
                    scenes = scenes, bytes = report.summary.totalSize,
                    apkFileBytes = File.Exists(output) ? new FileInfo(output).Length : 0,
                    seconds = report.summary.totalTime.TotalSeconds,
                    errors = report.summary.totalErrors, warnings = report.summary.totalWarnings,
                    packedMonsterAssets = packed
                        .Where(entry => entry.path.StartsWith("Assets/_Aevareth_Monster_Realm/Art/Monsters/", StringComparison.Ordinal) ||
                            entry.path.StartsWith("Assets/_Aevareth_Monster_Realm/Art/Atlases/Monsters/", StringComparison.Ordinal))
                        .GroupBy(entry => entry.path, StringComparer.Ordinal)
                        .Select(group => new PackedMonsterAsset
                        {
                            path = group.Key,
                            bytes = group.Aggregate(0UL, (total, entry) => total + entry.asset.packedSize)
                        }).OrderBy(asset => asset.path, StringComparer.Ordinal).ToArray(),
                    unclassifiedTexture2DAssets = packed.Where(entry => string.IsNullOrEmpty(entry.path) && entry.asset.type == typeof(Texture2D))
                        .Select(entry => new UnclassifiedTexture
                        {
                            packedFile = entry.file, sourceAssetPath = entry.asset.sourceAssetPath, sourceAssetGuid = entry.asset.sourceAssetGUID.ToString(),
                            id = entry.asset.id, offset = entry.asset.offset, bytes = entry.asset.packedSize
                        }).ToArray(),
                    messages = report.steps.SelectMany(step => step.messages)
                        .Where(message => message.type == LogType.Warning || message.type == LogType.Error || message.type == LogType.Exception)
                        .Select(message => message.type + ": " + message.content).Distinct().ToArray()
                };
                receipt.packedMonsterBytes = receipt.packedMonsterAssets.Aggregate(0UL, (total, asset) => total + asset.bytes);
                receipt.unclassifiedTexture2DBytes = receipt.unclassifiedTexture2DAssets.Aggregate(0UL, (total, asset) => total + asset.bytes);
                File.WriteAllText(receiptPath, JsonUtility.ToJson(receipt, true));
                if (report.summary.result != BuildResult.Succeeded || !File.Exists(output))
                    throw new InvalidOperationException("Playtest APK build failed; inspect its receipt and Editor log.");
                Debug.Log("AEVARETH_PLAYTEST_BUILD_SUCCEEDED " + output + " applicationId=" + identifier);
            }
            finally
            {
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, backend);
                PlayerSettings.Android.targetArchitectures = architectures;
                PlayerSettings.defaultInterfaceOrientation = orientation;
                PlayerSettings.allowedAutorotateToPortrait = portrait;
                PlayerSettings.allowedAutorotateToPortraitUpsideDown = upsideDown;
                PlayerSettings.allowedAutorotateToLandscapeLeft = landscapeLeft;
                PlayerSettings.allowedAutorotateToLandscapeRight = landscapeRight;
                PlayerSettings.Android.useCustomKeystore = customKeystore;
                PlayerSettings.Android.splitApplicationBinary = splitBinary;
                EditorUserBuildSettings.buildAppBundle = appBundle;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = exportProject;
                EditorUserBuildSettings.development = development;
                EditorUserBuildSettings.allowDebugging = debugging;
                EditorUserBuildSettings.connectProfiler = profiler;
            }
        }

        private static string NewPath(string variable, string extension)
        {
            string value = Environment.GetEnvironmentVariable(variable);
            if (string.IsNullOrWhiteSpace(value)) throw new InvalidOperationException("Missing build environment variable: " + variable);
            string path = Path.GetFullPath(value);
            string assets = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!path.EndsWith(extension, StringComparison.OrdinalIgnoreCase) || File.Exists(path) || Directory.Exists(path) ||
                path.StartsWith(assets, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Use a new " + extension + " output path outside Assets: " + variable);
            return path;
        }

        [Serializable]
        private sealed class PackedMonsterAsset
        {
            public string path;
            public ulong bytes;
        }

        [Serializable]
        private sealed class UnclassifiedTexture
        {
            public string packedFile, sourceAssetPath, sourceAssetGuid;
            public long id;
            public ulong offset, bytes;
        }

        [Serializable]
        private sealed class Receipt
        {
            public string completedUtc, unity, result, apk, applicationId, company, product, version;
            public int versionCode, errors, warnings;
            public string[] scenes, messages;
            public ulong bytes;
            public long apkFileBytes;
            public ulong packedMonsterBytes;
            public PackedMonsterAsset[] packedMonsterAssets;
            public ulong unclassifiedTexture2DBytes;
            public UnclassifiedTexture[] unclassifiedTexture2DAssets;
            public double seconds;
        }
    }
}
