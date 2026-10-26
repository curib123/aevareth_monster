"""Exercise the real Editor entry point against in-memory stand-in build APIs."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest


REPOSITORY = Path(__file__).resolve().parents[2]
EDITOR_BUILD = REPOSITORY / "Assets/_Aevareth_Monster_Realm/Editor/AndroidReleaseBuild.cs"
POWERSHELL = shutil.which("powershell.exe")

# These types deliberately implement only the entry point's external boundary.
# BuildPlayer records booleans, never credentials, and never invokes Unity/Gradle.
BUILD_API_FIXTURE = r'''
using System;
using System.IO;
namespace UnityEngine {
    public enum UIOrientation { Portrait }
    public enum LogType { Warning, Error, Exception }
    public static class Application { public static bool isBatchMode = true; public static string dataPath; public static string unityVersion = "fixture"; }
    public static class Debug { public static void Log(string value) { } }
    public static class JsonUtility { public static string ToJson(object value, bool pretty) { return "{}"; } }
}
namespace UnityEditor.Build { public struct NamedBuildTarget { public static readonly NamedBuildTarget Android = new NamedBuildTarget(); } }
namespace UnityEditor.Build.Reporting {
    public enum BuildResult { Succeeded, Failed }
    public sealed class BuildReport { public BuildSummary summary; public BuildStep[] steps; }
    public sealed class BuildSummary {
        public UnityEditor.BuildTarget platform; public BuildResult result; public ulong totalSize;
        public TimeSpan totalTime; public int totalErrors, totalWarnings;
    }
    public sealed class BuildStep { public BuildMessage[] messages; }
    public struct BuildMessage { public UnityEngine.LogType type; public string content; }
}
namespace UnityEditor {
    public enum BuildTarget { Android }
    public enum AndroidSdkVersions { AndroidApiLevel26 = 26 }
    public enum AndroidArchitecture { ARM64 }
    public enum ScriptingImplementation { IL2CPP }
    public enum BuildOptions { CompressWithLz4HC }
    public static class PlayerSettings {
        public static string companyName = "CodexValidation", productName = "AevarethExplorationValidated", bundleVersion;
        public static UnityEngine.UIOrientation defaultInterfaceOrientation;
        public static bool allowedAutorotateToLandscapeLeft, allowedAutorotateToLandscapeRight;
        private static string _applicationId;
        public static void SetApplicationIdentifier(Build.NamedBuildTarget target, string value) { _applicationId = value; }
        public static string GetApplicationIdentifier(Build.NamedBuildTarget target) { return _applicationId; }
        public static void SetScriptingBackend(Build.NamedBuildTarget target, ScriptingImplementation value) { }
        public static ScriptingImplementation GetScriptingBackend(Build.NamedBuildTarget target) { return ScriptingImplementation.IL2CPP; }
        public static string[] GetGraphicsAPIs(BuildTarget target) { return new[] { "fixture" }; }
        public static class Android {
            public static int bundleVersionCode;
            public static AndroidSdkVersions minSdkVersion, targetSdkVersion;
            public static AndroidArchitecture targetArchitectures;
            public static bool splitApplicationBinary, useCustomKeystore;
            public static string keystoreName, keyaliasName, keystorePass, keyaliasPass;
        }
    }
    public static class EditorUserBuildSettings {
        public static BuildTarget activeBuildTarget = BuildTarget.Android;
        public static bool buildAppBundle, exportAsGoogleAndroidProject, development, allowDebugging, connectProfiler;
    }
    public sealed class EditorBuildSettingsScene { public bool enabled; public string path; }
    public static class EditorBuildSettings { public static EditorBuildSettingsScene[] scenes; }
    public struct BuildPlayerOptions { public string[] scenes; public string locationPathName; public BuildTarget target; public BuildOptions options; }
    public static class BuildPipeline {
        public static bool Called, PasswordEnvironmentAbsent, UnityPasswordsAssigned, Fail;
        public static Build.Reporting.BuildReport BuildPlayer(BuildPlayerOptions options) {
            Called = true;
            PasswordEnvironmentAbsent = String.IsNullOrEmpty(Environment.GetEnvironmentVariable("AEVARETH_ANDROID_KEY_PASSWORD"));
            UnityPasswordsAssigned = PlayerSettings.Android.keystorePass == "disposable-editor-fixture-password" &&
                PlayerSettings.Android.keyaliasPass == "disposable-editor-fixture-password";
            if (Fail) throw new InvalidOperationException("Disposable fixture packaging failure.");
            File.WriteAllText(options.locationPathName, "disposable fixture APK");
            return new Build.Reporting.BuildReport {
                summary = new Build.Reporting.BuildSummary { platform = BuildTarget.Android, result = Build.Reporting.BuildResult.Succeeded },
                steps = new Build.Reporting.BuildStep[0]
            };
        }
    }
}
'''


@unittest.skipUnless(os.name == "nt" and POWERSHELL, "Windows PowerShell is required")
class AndroidEditorSigningTests(unittest.TestCase):
    def run_entry_point(self, fail):
        with tempfile.TemporaryDirectory(prefix="aevareth-editor-signing-") as directory:
            root = Path(directory)
            fixture = root / "BuildApiFixture.cs"
            fixture.write_text(BUILD_API_FIXTURE, encoding="utf-8")
            scenes = []
            for name in ("Bootstrap", "Onboarding", "Character Creation", "Starter Selection", "Home", "World Map", "Battle"):
                path = Path("Assets/_Aevareth_Monster_Realm/Scenes") / name / (name + ".unity")
                (root / path).parent.mkdir(parents=True, exist_ok=True)
                (root / path).write_text("disposable scene fixture", encoding="utf-8")
                scenes.append(path.as_posix())
            (root / "scenes.json").write_text(json.dumps(scenes), encoding="utf-8")
            (root / "fixture.jks").write_bytes(b"not a signing key")
            harness = root / "harness.ps1"
            harness.write_text(r'''
param($EditorSource, $FixtureSource, $Fail)
$ErrorActionPreference = 'Stop'
Add-Type -Path @($EditorSource, $FixtureSource) -ReferencedAssemblies 'System.Core'
$root = (Get-Location).Path
[UnityEngine.Application]::dataPath = Join-Path $root 'Assets'
[UnityEditor.EditorBuildSettings]::scenes = @((Get-Content -LiteralPath 'scenes.json' -Raw | ConvertFrom-Json) | ForEach-Object {
    $scene = New-Object UnityEditor.EditorBuildSettingsScene
    $scene.enabled = $true
    $scene.path = $_
    $scene
})
$values = @{
    AEVARETH_ANDROID_OUTPUT = (Join-Path $root 'output/fixture.apk')
    AEVARETH_ANDROID_RECEIPT = (Join-Path $root 'evidence/build.json')
    AEVARETH_ANDROID_KEYSTORE = (Join-Path $root 'fixture.jks')
    AEVARETH_ANDROID_KEY_ALIAS = 'aevareth-release'
    AEVARETH_ANDROID_KEY_PASSWORD = 'disposable-editor-fixture-password'
    AEVARETH_ANDROID_VERSION = '1.0.3'
    AEVARETH_ANDROID_VERSION_CODE = '4'
}
foreach ($name in $values.Keys) { [Environment]::SetEnvironmentVariable($name, $values[$name], 'Process') }
[UnityEditor.BuildPipeline]::Fail = ($Fail -eq 'true')
$failed = $false
try { [Aevareth.Editor.AndroidReleaseBuild]::Build() }
catch { $failed = $true }
[ordered]@{
    buildPipelineCalled = [UnityEditor.BuildPipeline]::Called
    passwordEnvironmentAbsentAtBuild = [UnityEditor.BuildPipeline]::PasswordEnvironmentAbsent
    unityPasswordsAssignedAtBuild = [UnityEditor.BuildPipeline]::UnityPasswordsAssigned
    unityPasswordsClearedAfterBuild = ([string]::IsNullOrEmpty([UnityEditor.PlayerSettings+Android]::keystorePass) -and [string]::IsNullOrEmpty([UnityEditor.PlayerSettings+Android]::keyaliasPass))
    passwordEnvironmentAbsentAfterBuild = [string]::IsNullOrEmpty([Environment]::GetEnvironmentVariable('AEVARETH_ANDROID_KEY_PASSWORD'))
    failed = $failed
} | ConvertTo-Json -Compress
''', encoding="utf-8")
            environment = {name: value for name, value in os.environ.items() if not name.startswith("AEVARETH_ANDROID_")}
            result = subprocess.run(
                [POWERSHELL, "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", str(harness),
                 str(EDITOR_BUILD), str(fixture), str(fail).lower()],
                cwd=root, env=environment, capture_output=True, text=True, timeout=60,
            )
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
            self.assertEqual(result.stderr, "")
            self.assertNotIn("disposable-editor-fixture-password", result.stdout)
            return json.loads(result.stdout)

    def assert_secure_handoff(self, result, failed):
        self.assertTrue(result["buildPipelineCalled"], result)
        self.assertEqual(result["failed"], failed, result)
        self.assertTrue(result["passwordEnvironmentAbsentAtBuild"], result)
        self.assertTrue(result["unityPasswordsAssignedAtBuild"], result)
        self.assertTrue(result["unityPasswordsClearedAfterBuild"], result)
        self.assertTrue(result["passwordEnvironmentAbsentAfterBuild"], result)

    def test_password_environment_is_removed_before_build_pipeline_on_success(self):
        self.assert_secure_handoff(self.run_entry_point(False), failed=False)

    def test_password_environment_is_removed_before_packaging_failure_diagnostics(self):
        self.assert_secure_handoff(self.run_entry_point(True), failed=True)


if __name__ == "__main__":
    unittest.main()
