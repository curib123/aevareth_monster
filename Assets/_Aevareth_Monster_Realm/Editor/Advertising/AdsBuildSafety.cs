using System;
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
            if (config != null && (!config.TestMode || config.LiveAdsEnabled))
                throw new BuildFailedException("Production monetization is not authorized. Unity Ads must remain test-only.");
            if (networkSymbol && config != null && config.EnableNetworkTests && !AdsSafety.ValidateNetworkConfiguration(config))
                throw new BuildFailedException("Device ad tests require real development IDs and dashboard Force test mode ON for all devices. Leave network tests disabled until configured.");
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
            if (report == null || ((report.summary.options & BuildOptions.Development) != 0 && PlayerSettings.applicationIdentifier.EndsWith(".adstest", StringComparison.Ordinal))) return;
            StripDevelopmentUi(scene);
        }
        public static void StripDevelopmentUi(Scene scene)
        {
            foreach (var marker in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<DevelopmentAdsOnly>(true)).ToArray())
                if (marker != null) UnityEngine.Object.DestroyImmediate(marker.gameObject);
        }
    }
}
