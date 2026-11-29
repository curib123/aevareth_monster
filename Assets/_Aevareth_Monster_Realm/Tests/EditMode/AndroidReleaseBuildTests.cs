using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using Aevareth.Core;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class AndroidReleaseBuildTests
    {
        [TestCase("com.aevareth.monster.adventure.test", false)]
        [TestCase("com.aevareth.monster.skilltest", false)]
        [TestCase("com.aevareth.monster.fullcheat.test", true)]
        public void PlaytestBuildUsesItsOwnPackageAndRestoresTheProject(string packageId, bool interrupt)
        {
            ValidationSession.RequireSafeStorage();
            string productionId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            string product = PlayerSettings.productName;
            var scope = typeof(AndroidPlaytestBuild).GetMethod("WithPlaytestIdentity", BindingFlags.NonPublic | BindingFlags.Static);
            Action check = () =>
            {
                Assert.That(PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android), Is.EqualTo(packageId));
                Assert.That(PlayerSettings.productName, Is.EqualTo("Isolated playtest"));
                if (interrupt) throw new OperationCanceledException();
            };
            object[] args = { packageId, "Isolated playtest", check };
            if (interrupt)
                Assert.That(Assert.Throws<TargetInvocationException>(() => scope.Invoke(null, args)).InnerException, Is.TypeOf<OperationCanceledException>());
            else scope.Invoke(null, args);
            Assert.That(PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android), Is.EqualTo(productionId));
            Assert.That(PlayerSettings.productName, Is.EqualTo(product));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FailedPlaytestRestoresDiskSettingsAndPerformanceResources(bool existingResources)
        {
            ValidationSession.RequireSafeStorage();
            const string projectSettings = "ProjectSettings/ProjectSettings.asset";
            const string folder = "Assets/Resources";
            string[] paths = { folder + "/PerformanceTestRunInfo.json", folder + "/PerformanceTestRunInfo.json.meta",
                folder + "/PerformanceTestRunSettings.json", folder + "/PerformanceTestRunSettings.json.meta" };
            byte[] ReadFile(string path) => File.Exists(path) ? File.ReadAllBytes(path) : null;
            byte[][] originals = paths.Select(ReadFile).ToArray();
            byte[] originalSettings = File.ReadAllBytes(projectSettings);
            byte[] folderMeta = ReadFile(folder + ".meta");
            bool hadFolder = Directory.Exists(folder), frameTimings = PlayerSettings.enableFrameTimingStats;
            var settingsBefore = new SettingsSnapshot();
            try
            {
                Directory.CreateDirectory(folder);
                if (existingResources)
                {
                    for (int i = 0; i < paths.Length; i++)
                        if (originals[i] == null)
                            File.WriteAllText(paths[i], paths[i].EndsWith(".meta", StringComparison.Ordinal) ?
                                "fileFormatVersion: 2\nguid: " + Guid.NewGuid().ToString("N") + "\nTextScriptImporter:\n  externalObjects: {}\n" :
                                "{\"preserve\":true}\n");
                }
                byte[][] expected = paths.Select(ReadFile).ToArray();
                var scope = typeof(AndroidPlaytestBuild).GetMethod("WithPlaytestSettings", BindingFlags.Static | BindingFlags.NonPublic);
                bool activeTimings = false, activeLabel = false, temporaryIdentityOnDisk = false;
                Action fail = () =>
                {
                    activeTimings = PlayerSettings.enableFrameTimingStats;
                    activeLabel = PlayerSettings.productName == "Rollback probe";
                    // The native pipeline persisted the temporary identity before returning its failed report.
                    var live = AssetDatabase.LoadAllAssetsAtPath(projectSettings).OfType<PlayerSettings>().Single();
                    EditorUtility.SetDirty(live);
                    AssetDatabase.SaveAssets();
                    temporaryIdentityOnDisk = File.ReadAllText(projectSettings).Contains("Rollback probe");
                    TestContext.WriteLine($"Applied timing={activeTimings}, label={activeLabel}, disk label={temporaryIdentityOnDisk}.");
                    foreach (string path in paths)
                    {
                        if (existingResources) File.Delete(path);
                        else File.WriteAllBytes(path, Encoding.UTF8.GetBytes("{}"));
                    }
                    throw new BuildFailedException("Injected failure after the actual settings and resource writes.");
                };
                var error = Assert.Throws<TargetInvocationException>(() => scope.Invoke(null,
                    new object[] { "com.aevareth.monster.adventure.test", "Rollback probe", false, true, fail }));
                Assert.That(error.InnerException, Is.TypeOf<BuildFailedException>());
                Assert.That(activeTimings && activeLabel, Is.True, "The build activated both its profile and identity.");
                Assert.That(temporaryIdentityOnDisk, Is.True, "The test must persist the temporary product before failing the build.");
                Assert.That(File.ReadAllBytes(projectSettings), Is.EqualTo(originalSettings));
                Assert.That(PlayerSettings.enableFrameTimingStats, Is.EqualTo(frameTimings));
                settingsBefore.AssertUnchanged();
                for (int i = 0; i < paths.Length; i++)
                    Assert.That(ReadFile(paths[i]), Is.EqualTo(expected[i]), paths[i]);
            }
            finally
            {
                for (int i = 0; i < paths.Length; i++)
                {
                    if (originals[i] != null) File.WriteAllBytes(paths[i], originals[i]);
                    else if (File.Exists(paths[i])) File.Delete(paths[i]);
                }
                if (!hadFolder && Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                    Directory.Delete(folder);
                if (folderMeta != null) File.WriteAllBytes(folder + ".meta", folderMeta);
                else if (!Directory.Exists(folder) && File.Exists(folder + ".meta")) File.Delete(folder + ".meta");
                if (!File.ReadAllBytes(projectSettings).SequenceEqual(originalSettings))
                    File.WriteAllBytes(projectSettings, originalSettings);
            }
        }

        [Test]
        public void ReceiptPreservesUnityUtcTicksWhenTheBuildCrossesMidnight()
        {
            object value = default(BuildSummary);
            var fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var start = new DateTime(2026, 11, 18, 23, 59, 59, DateTimeKind.Utc);
            typeof(BuildSummary).GetField("buildStartTimeTicks", fields).SetValue(value, start.Ticks);
            typeof(BuildSummary).GetField("totalTimeTicks", fields).SetValue(value, (ulong)TimeSpan.FromSeconds(2).Ticks);
            var summary = (BuildSummary)value;
            Assert.That(summary.buildEndedAt.Kind, Is.EqualTo(DateTimeKind.Unspecified));
            var stamp = typeof(AndroidPlaytestBuild).GetMethod("CompletionUtc", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(stamp.Invoke(null, new object[] { summary }), Is.EqualTo("2026-11-19T00:00:01.0000000Z"));
        }

        private const string MonsterArt = "Assets/_Aevareth_Monster_Realm/Art/Monsters/leafkit/stage_1/front.png";
        private const string MonsterAtlas = "Assets/_Aevareth_Monster_Realm/Art/Atlases/Monsters/batch-001.spriteatlas";
        private const string GeneratedAtlasPage = "Built-in Texture2D: sactx-6-4096x4096-ASTC 4x4-batch-001-29fc5202";

        [TestCase(MonsterArt, true, MonsterArt, false, false)]
        [TestCase(MonsterAtlas, false, MonsterAtlas, false, false)]
        [TestCase(GeneratedAtlasPage, true, MonsterAtlas, false, false)]
        [TestCase("Built-in Texture2D: sactx-0-4096x4096-ASTC 4x4-batch-999-29fc5202", true, null, true, false)]
        [TestCase("Built-in Texture2D: sactx-0-4096x4096-ASTC 4x4-batch-001-extra-29fc5202", true, null, true, false)]
        [TestCase("", true, null, true, false)]
        [TestCase(GeneratedAtlasPage, true, null, false, true)]
        public void PackedMonsterAttributionRequiresCompleteNamesAndRetainsUnknownTextures(
            string path, bool texture2D, string expectedPath, bool expectedUnknown, bool ambiguousAtlas)
        {
            var classifier = typeof(AndroidPlaytestBuild).GetMethod("ClassifyPackedPath", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(classifier, Is.Not.Null);
            string[] atlases = ambiguousAtlas
                ? new[] { MonsterAtlas, "Assets/Other/batch-001.spriteatlas" }
                : new[] { MonsterAtlas, "Assets/Other/interface.spriteatlas" };
            if (ambiguousAtlas)
            {
                var error = Assert.Throws<TargetInvocationException>(() => classifier.Invoke(null, new object[] { path, texture2D, atlases }));
                Assert.That(error.InnerException, Is.TypeOf<InvalidOperationException>());
                Assert.That(error.InnerException.Message, Does.Contain("unique"));
                return;
            }
            object result = classifier.Invoke(null, new object[] { path, texture2D, atlases });
            Type type = result.GetType();
            Assert.That(type.GetField("monsterPath").GetValue(result), Is.EqualTo(expectedPath));
            Assert.That(type.GetField("unclassifiedTexture").GetValue(result), Is.EqualTo(expectedUnknown));
        }

        [Test]
        public void MissingOutputFailsBeforeChangingProjectSettings()
        {
            ValidationSession.RequireSafeStorage();
            var before = new SettingsSnapshot();
            using (new EnvironmentScope(new Dictionary<string, string>
            {
                ["AEVARETH_ANDROID_OUTPUT"] = null
            }))
            {
                var error = Assert.Throws<InvalidOperationException>(() => AndroidReleaseBuild.Build());
                Assert.That(error.Message, Does.Contain("AEVARETH_ANDROID_OUTPUT"));
                before.AssertUnchanged();
            }
        }

        [TestCase(".apk")]
        [TestCase(".aab")]
        public void OutputInsideAssetsIsRejectedWithoutChangingProjectSettings(string extension)
        {
            ValidationSession.RequireSafeStorage();
            var before = new SettingsSnapshot();
            string token = Guid.NewGuid().ToString("N");
            string directory = JourneySavePaths.DirectoryPath;
            Directory.CreateDirectory(directory);
            string fakeKey = Path.Combine(directory, "fake-android-key-" + token);
            File.WriteAllText(fakeKey, "not a signing key");
            try
            {
                using (new EnvironmentScope(new Dictionary<string, string>
                {
                    ["AEVARETH_ANDROID_OUTPUT"] = Path.Combine(Application.dataPath, "invalid-" + token + extension),
                    ["AEVARETH_ANDROID_RECEIPT"] = Path.Combine(directory, "receipt-" + token + ".json"),
                    ["AEVARETH_ANDROID_KEYSTORE"] = fakeKey,
                    ["AEVARETH_ANDROID_KEY_ALIAS"] = "invalid-test-alias",
                    ["AEVARETH_ANDROID_KEY_PASSWORD"] = "invalid-test-password",
                    ["AEVARETH_ANDROID_VERSION"] = "1.0",
                    ["AEVARETH_ANDROID_VERSION_CODE"] = "1"
                }))
                {
                    var error = Assert.Throws<InvalidOperationException>(() => AndroidReleaseBuild.Build());
                    Assert.That(error.Message, Does.Contain("outside Assets"));
                    before.AssertUnchanged();
                }
            }
            finally { if (File.Exists(fakeKey)) File.Delete(fakeKey); }
        }

        [Test]
        public void TemporarySettingsAreRestoredWhenTheBuildActionThrows()
        {
            ValidationSession.RequireSafeStorage();
            var transaction = typeof(AndroidReleaseBuild).GetMethod("WithRestoredSettings",
                BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(Action) }, null);
            Assert.That(transaction, Is.Not.Null, "The release build must restore its temporary settings after failures.");
            var before = new SettingsSnapshot();
            UIOrientation orientation = PlayerSettings.defaultInterfaceOrientation;
            bool development = EditorUserBuildSettings.development;
            bool bundle = EditorUserBuildSettings.buildAppBundle;
            try
            {
                Action failAfterChanges = () =>
                {
                    PlayerSettings.defaultInterfaceOrientation = orientation == UIOrientation.Portrait
                        ? UIOrientation.LandscapeLeft : UIOrientation.Portrait;
                    EditorUserBuildSettings.development = !development;
                    EditorUserBuildSettings.buildAppBundle = !bundle;
                    throw new InvalidOperationException("Expected test failure");
                };
                var error = Assert.Throws<TargetInvocationException>(() =>
                    transaction.Invoke(null, new object[] { failAfterChanges }));
                Assert.That(error.InnerException, Is.TypeOf<InvalidOperationException>());
                Assert.That(error.InnerException.Message, Is.EqualTo("Expected test failure"));
                Assert.That(EditorUserBuildSettings.buildAppBundle, Is.EqualTo(bundle));
                before.AssertUnchanged();
            }
            finally
            {
                PlayerSettings.defaultInterfaceOrientation = orientation;
                EditorUserBuildSettings.development = development;
                EditorUserBuildSettings.buildAppBundle = bundle;
            }
        }

        private sealed class EnvironmentScope : IDisposable
        {
            private readonly Dictionary<string, string> _previous = new Dictionary<string, string>();
            public EnvironmentScope(Dictionary<string, string> values)
            {
                foreach (var pair in values)
                {
                    _previous[pair.Key] = Environment.GetEnvironmentVariable(pair.Key);
                    Environment.SetEnvironmentVariable(pair.Key, pair.Value);
                }
            }
            public void Dispose()
            {
                foreach (var pair in _previous) Environment.SetEnvironmentVariable(pair.Key, pair.Value);
            }
        }

        private sealed class SettingsSnapshot
        {
            private readonly string _company = PlayerSettings.companyName;
            private readonly string _product = PlayerSettings.productName;
            private readonly string _applicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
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
            private readonly bool _bundle = EditorUserBuildSettings.buildAppBundle;
            private readonly bool _export = EditorUserBuildSettings.exportAsGoogleAndroidProject;
            private readonly bool _development = EditorUserBuildSettings.development;
            private readonly bool _debugging = EditorUserBuildSettings.allowDebugging;
            private readonly bool _profiler = EditorUserBuildSettings.connectProfiler;

            public void AssertUnchanged()
            {
                Assert.That(PlayerSettings.companyName, Is.EqualTo(_company));
                Assert.That(PlayerSettings.productName, Is.EqualTo(_product));
                Assert.That(PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android), Is.EqualTo(_applicationId));
                Assert.That(PlayerSettings.bundleVersion, Is.EqualTo(_version));
                Assert.That(PlayerSettings.Android.bundleVersionCode, Is.EqualTo(_versionCode));
                Assert.That(PlayerSettings.Android.minSdkVersion, Is.EqualTo(_minSdk));
                Assert.That(PlayerSettings.Android.targetSdkVersion, Is.EqualTo(_targetSdk));
                Assert.That(PlayerSettings.Android.targetArchitectures, Is.EqualTo(_architectures));
                Assert.That(PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android), Is.EqualTo(_backend));
                Assert.That(PlayerSettings.defaultInterfaceOrientation, Is.EqualTo(_orientation));
                Assert.That(PlayerSettings.allowedAutorotateToPortrait, Is.EqualTo(_portrait));
                Assert.That(PlayerSettings.allowedAutorotateToPortraitUpsideDown, Is.EqualTo(_portraitUpsideDown));
                Assert.That(PlayerSettings.allowedAutorotateToLandscapeLeft, Is.EqualTo(_landscapeLeft));
                Assert.That(PlayerSettings.allowedAutorotateToLandscapeRight, Is.EqualTo(_landscapeRight));
                Assert.That(PlayerSettings.Android.splitApplicationBinary, Is.EqualTo(_split));
                Assert.That(PlayerSettings.Android.useCustomKeystore, Is.EqualTo(_customKeystore));
                Assert.IsTrue(string.Equals(PlayerSettings.Android.keystoreName, _keystore), "The keystore setting changed.");
                Assert.IsTrue(string.Equals(PlayerSettings.Android.keyaliasName, _alias), "The key alias setting changed.");
                Assert.That(EditorUserBuildSettings.buildAppBundle, Is.EqualTo(_bundle));
                Assert.That(EditorUserBuildSettings.exportAsGoogleAndroidProject, Is.EqualTo(_export));
                Assert.That(EditorUserBuildSettings.development, Is.EqualTo(_development));
                Assert.That(EditorUserBuildSettings.allowDebugging, Is.EqualTo(_debugging));
                Assert.That(EditorUserBuildSettings.connectProfiler, Is.EqualTo(_profiler));
            }
        }
    }
}
