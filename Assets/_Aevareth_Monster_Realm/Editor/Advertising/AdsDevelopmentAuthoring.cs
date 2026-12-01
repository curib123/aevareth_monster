using System;
using System.Linq;
using Aevareth.Core.Advertising;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicit configuration and narrow cleanup of the saved advertising integration.</summary>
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
            if (!config.HasUnityCredentials) throw new InvalidOperationException("Configure the platform Game ID and three ad units in the existing asset.");
            config.TestMode = true;
            config.LiveAdsEnabled = false;
            config.EnableNetworkTests = true;
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            ProjectFolderOrganizer.Organize();
            Debug.Log("UNITY_ADS_TEST_CONFIGURED: existing platform IDs retained; all ads use test mode.");
        }
        [MenuItem("Tools/Aevareth/Ads/Configure Production Ads")]
        public static void ConfigureProductionAds()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var config = AssetDatabase.LoadAssetAtPath<AdsConfiguration>(ConfigurationPath);
            if (config == null || !config.HasUnityCredentials)
                throw new InvalidOperationException("Configure the existing platform Game ID and all three ad units first.");
            config.EnableNetworkTests = true;
            config.TestMode = false;
            config.LiveAdsEnabled = true;
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config);
            Author();
            Debug.Log("UNITY_ADS_PRODUCTION_CONFIGURED: release builds use existing live IDs; development still forces test ads.");
        }

        [MenuItem("Tools/Aevareth/Ads/Author Ads Integration")]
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
                var service = prefab.GetComponent<AdvertisingService>();
                bool added = service == null;
                if (added) service = prefab.AddComponent<AdvertisingService>();
                var fields = new SerializedObject(service);
                if (added || fields.FindProperty("_configuration").objectReferenceValue != config)
                {
                    Reference(fields, "_configuration", config);
                    PrefabUtility.SaveAsPrefabAsset(prefab, AppRootPath);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(HomePath, OpenSceneMode.Single);
                var home = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<HomeScreen>(true)).Single();
                var panels = home.GetComponentsInChildren<AdsTestPanel>(true);
                foreach (var panel in panels)
                {
                    if (panel.transform.parent != home.transform || panel.name != "Development Ads" ||
                        panel.GetComponent<DevelopmentAdsOnly>() == null)
                        throw new InvalidOperationException("Preserve the unrecognized diagnostic hierarchy; remove it explicitly in its owner.");
                }
                foreach (var panel in panels) UnityEngine.Object.DestroyImmediate(panel.gameObject);
                if (panels.Length > 0 && !EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Could not save Home without the diagnostic controls.");
            }
            finally
            {
                if (setup.Length > 0 && setup.Any(s => s.isLoaded)) EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            AssetDatabase.SaveAssets();
            ProjectFolderOrganizer.Organize();
            Debug.Log("ADS_INTEGRATION_AUTHORED: persistent service bound; player-facing diagnostic controls removed.");
        }
        private static void Reference(SerializedObject owner, string property, UnityEngine.Object value)
        { owner.FindProperty(property).objectReferenceValue = value; owner.ApplyModifiedPropertiesWithoutUndo(); }
    }
}
