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
    public static class AdsAndroidDevelopmentBuild
    {
        public static void Build()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException("Use a closed batch Editor with -buildTarget Android and AEVARETH_TEST_SESSION.");
            string output = Environment.GetEnvironmentVariable("AEVARETH_ADS_APK");
            if (string.IsNullOrEmpty(output) || !Path.IsPathRooted(output) || File.Exists(output))
                throw new InvalidOperationException("AEVARETH_ADS_APK must name a new absolute APK path.");
            string originalId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            bool originalDevelopment = EditorUserBuildSettings.development;
            try
            {
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, originalId + ".adstest");
                EditorUserBuildSettings.development = true;
                Environment.SetEnvironmentVariable("AEVARETH_ADS_BUILD", "1");
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    target = BuildTarget.Android, locationPathName = output,
                    options = BuildOptions.Development,
                    extraScriptingDefines = new[] { "AEVARETH_ADS_NETWORK_TESTS" }
                });
                if (report.summary.result != BuildResult.Succeeded) throw new BuildFailedException("Ads development APK failed: " + report.summary.result);
                Debug.Log("ADS_DEVELOPMENT_APK " + output + " (network requests remain disabled without configuration and tester choices)");
            }
            finally
            {
                Environment.SetEnvironmentVariable("AEVARETH_ADS_BUILD", null);
                EditorUserBuildSettings.development = originalDevelopment;
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, originalId);
            }
        }
    }
}
