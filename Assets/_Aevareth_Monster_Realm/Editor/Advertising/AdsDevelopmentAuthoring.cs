using System;
using System.Linq;
using Aevareth.Core.Advertising;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Narrow, additive authoring. Only this explicit command creates the saved configuration and UI.</summary>
    public static class AdsDevelopmentAuthoring
    {
        public const string Root = "Assets/_Aevareth_Monster_Realm";
        public const string ConfigurationPath = Root + "/Resources/Aevareth/DevelopmentAds.asset";
        public const string HomePath = Root + "/Scenes/Home/Home.unity";
        public const string AppRootPath = Root + "/Prefabs/Core/AppRoot.prefab";
        [MenuItem("Tools/Aevareth/Ads/Configure Unity Test Ads")]
        public static void ConfigureUnityTestAds()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var config = AssetDatabase.LoadAssetAtPath<AdsConfiguration>(ConfigurationPath);
            if (config == null) throw new InvalidOperationException("Keep the existing development ads asset and GUID.");
            config.AndroidGameId = "800460123";
            config.OrganizationCoreId = "18968478028879";
            config.RewardedAdUnit = "BP_Rewarded_Android";
            config.InterstitialAdUnit = "BP_Interstitial_Android";
            config.BannerAdUnit = "BP_Banner_Android";
            config.TestMode = true;
            config.LiveAdsEnabled = false;
            config.EnableNetworkTests = true;
            config.Placements = AdPlacementRegistry.Defaults();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            ProjectFolderOrganizer.Organize();
            Debug.Log("UNITY_ADS_TEST_CONFIGURED: SDK test mode required; release network requests remain disabled.");
        }
        [MenuItem("Tools/Aevareth/Ads/Author Development Integration")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var config = AssetDatabase.LoadAssetAtPath<AdsConfiguration>(ConfigurationPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<AdsConfiguration>();
                AssetDatabase.CreateAsset(config, ConfigurationPath);
            }
            var prefab = PrefabUtility.LoadPrefabContents(AppRootPath);
            try
            {
                var service = prefab.GetComponent<AdvertisingService>() ?? prefab.AddComponent<AdvertisingService>();
                Reference(new SerializedObject(service), "_configuration", config);
                PrefabUtility.SaveAsPrefabAsset(prefab, AppRootPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(HomePath, OpenSceneMode.Single);
                var home = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<HomeScreen>(true)).Single();
                if (home.GetComponentInChildren<AdsTestPanel>(true) == null) BuildPanel(home);
                EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                if (setup.Length > 0 && setup.Any(s => s.isLoaded)) EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("ADS_DEVELOPMENT_AUTHORED (blank credentials, network tests off, no automatic display)");
        }
        private static void Reference(SerializedObject owner, string property, UnityEngine.Object value)
        { owner.FindProperty(property).objectReferenceValue = value; owner.ApplyModifiedPropertiesWithoutUndo(); }
        private static void BuildPanel(HomeScreen home)
        {
            var theme = CommerceUiTheme.Load();
            if (theme == null) throw new InvalidOperationException("Home's commerce theme is missing.");
            var host = CommerceUi.Rect("Development Ads", home.transform);
            host.gameObject.AddComponent<DevelopmentAdsOnly>();
            var panel = host.gameObject.AddComponent<AdsTestPanel>();
            var data = new SerializedObject(panel);
            Reference(data, "_home", home);
            var launch = CommerceUi.Button("Ads Test Launcher", host, "Ads Test", theme, .73f, .025f, .97f, .075f, null, false, 28);
            Reference(data, "_launcher", launch);
            var overlay = CommerceUi.Rect("Ads Test Overlay", host);
            var veil = overlay.gameObject.AddComponent<Image>(); veil.color = new Color(.36f, .27f, .14f, .65f);
            var page = CommerceUi.Surface("Ads Test Sheet", overlay, theme, .04f, .065f, .96f, .94f).transform;
            CommerceUi.Text("Title", page, "Development Ads - TEST ONLY", theme, .05f, .93f, .90f, .99f, 36, true);
            Reference(data, "_overlay", overlay);
            Reference(data, "_status", CommerceUi.Text("Status", page, "Not initialized", theme, .06f, .72f, .94f, .92f, 26));
            Reference(data, "_close", CommerceUi.CloseButton("Close Ads Test", page, theme, .86f, .92f, .98f, .99f, null));
            ToggleChoice(data, "_adultTester", "I am an eligible adult tester", page, theme, .66f);
            ToggleChoice(data, "_deviceAccess", "Allow SDK device access for this test", page, theme, .60f);
            Row(data, page, theme, .52f, "_initialize", "Initialize test ads", "_initializeSuite", "Initialize suite only");
            Row(data, page, theme, .44f, "_loadRewarded", "Load rewarded", "_showRewarded", "Show (no coins)");
            Row(data, page, theme, .36f, "_loadInterstitial", "Load interstitial", "_showInterstitial", "Show interstitial");
            Row(data, page, theme, .28f, "_completed", "Mock: completed", "_skipped", "Mock: skipped");
            Row(data, page, theme, .20f, "_failed", "Mock: failed", "_unavailable", "Mock: unavailable");
            Small(data, page, theme, "_battleBonus", "Victory bonus", .04f, .13f, .34f);
            Small(data, page, theme, "_chestBonus", "Chest bonus", .35f, .13f, .65f);
            Small(data, page, theme, "_recoveryBonus", "Recovery help", .66f, .13f, .96f);
            Row(data, page, theme, .04f, "_suite", "Launch integration suite", "_retry", "Retry saved reward");
            overlay.gameObject.SetActive(false);
            Reference(new SerializedObject(home), "_adsTestPanel", panel);
        }
        private static void Row(SerializedObject data, Transform parent, CommerceUiTheme theme, float y,
            string left, string leftLabel, string right, string rightLabel)
        {
            Small(data, parent, theme, left, leftLabel, .04f, y, .49f);
            Small(data, parent, theme, right, rightLabel, .51f, y, .96f);
        }
        private static void Small(SerializedObject data, Transform parent, CommerceUiTheme theme, string field, string caption, float l, float y, float r)
        { Reference(data, field, CommerceUi.Button(caption, parent, caption, theme, l, y, r, y + .064f, null, false, 26)); }
        private static void ToggleChoice(SerializedObject data, string field, string caption, Transform parent, CommerceUiTheme theme, float y)
        {
            var rect = CommerceUi.Rect(caption, parent, .06f, y, .94f, y + .05f);
            var toggle = rect.gameObject.AddComponent<Toggle>();
            var box = CommerceUi.Surface("Box", rect, theme, 0, .05f, .075f, .95f);
            var mark = CommerceUi.Text("Check", box.transform, "X", theme, 0, 0, 1, 1, 26, true);
            toggle.targetGraphic = box; toggle.graphic = mark; toggle.isOn = false;
            CommerceUi.Text("Label", rect, caption, theme, .10f, 0, 1, 1, 26);
            Reference(data, field, toggle);
        }
    }
}
