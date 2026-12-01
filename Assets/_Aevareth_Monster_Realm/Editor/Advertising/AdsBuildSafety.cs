using System;
using System.IO;
using System.Linq;
using Aevareth.Core.Advertising;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    public sealed class AdsBuildSafety : IPreprocessBuildWithReport, IProcessSceneWithReport
    {
        public int callbackOrder => -1000;
        public static void Validate(bool development, bool networkSymbol, string applicationId)
        {
            if (networkSymbol && (!development || !applicationId.EndsWith(".adstest", StringComparison.Ordinal)))
                throw new BuildFailedException("AEVARETH_ADS_NETWORK_TESTS requires a Development Build with a separate .adstest application ID.");
            var config = Resources.Load<AdsConfiguration>(AdsConfiguration.ResourcePath);
            bool testEnvironment = development || applicationId.EndsWith(".adstest", StringComparison.Ordinal);
            if (AdsSafety.Enabled(config, testEnvironment) && !AdsSafety.ValidateNetworkConfiguration(config, testEnvironment))
                throw new BuildFailedException("Enabled ads need valid platform IDs. Release live ads require LiveAdsEnabled with TestMode off; development always forces test ads.");
        }
        public void OnPreprocessBuild(BuildReport report)
        {
            string defines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(report.summary.platform)));
            bool explicitTestBuild = Environment.GetEnvironmentVariable("AEVARETH_ADS_BUILD") == "1";
            Validate((report.summary.options & BuildOptions.Development) != 0,
                explicitTestBuild || defines.Split(';').Contains("AEVARETH_ADS_NETWORK_TESTS"), PlayerSettings.applicationIdentifier);
        }
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null) return;
            StripDevelopmentUi(scene);
        }
        public static void StripDevelopmentUi(Scene scene)
        {
            foreach (var marker in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<DevelopmentAdsOnly>(true)).ToArray())
                if (marker != null) UnityEngine.Object.DestroyImmediate(marker.gameObject);
        }

        public static void CompileAndroidAdPlayers()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !Aevareth.Core.JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Compile in a closed batch Editor with AEVARETH_TEST_SESSION.");
            foreach (bool development in new[] { false, true })
            {
                var settings = new UnityEditor.Build.Player.ScriptCompilationSettings
                {
                    group = BuildTargetGroup.Android, target = BuildTarget.Android,
                    options = development ? UnityEditor.Build.Player.ScriptCompilationOptions.DevelopmentBuild :
                        (UnityEditor.Build.Player.ScriptCompilationOptions)0
                };
                string output = Path.GetFullPath("Logs/AdsValidation/PlayerAssemblies/" + (development ? "Development" : "Release"));
                Directory.CreateDirectory(output);
                var result = UnityEditor.Build.Player.PlayerBuildInterface.CompilePlayerScripts(settings, output);
                if (result.assemblies == null || result.assemblies.Count == 0)
                    throw new InvalidOperationException("Android player compilation produced no assemblies.");
                Debug.Log("ANDROID_ADS_PLAYER_COMPILED: " + (development ? "Development" : "Release") + "; " + result.assemblies.Count);
            }
        }
    }
}
