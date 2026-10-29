using System;
using System.IO;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    public static class EditorFirstSkinAuthoring
    {
        private const string Marker = "__EditorFirstSkinAuthored";
        private const string UiPath = "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/";
        public static void Author()
        {
            RequireValidationProject();
            AuthorDecoration();
            AuthorSettingsFixture();
            // The former runtime skin saw scene ancestors such as GildedLayout.
            // Never style standalone reusable prefabs outside that authored context.
            foreach(var entry in EditorBuildSettings.scenes)
            {
                if(!entry.enabled)continue;
                var scene=EditorSceneManager.OpenScene(entry.path,OpenSceneMode.Single);
                bool changed=false;
                foreach(var root in scene.GetRootGameObjects())changed|=AuthorLoadedRoot(root);
                if(changed)EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }
        public static bool AuthorLoadedRoot(GameObject root)
        {
            RequireValidationProject();
            if(root.transform.Find(Marker)!=null || root.GetComponentsInChildren<Graphic>(true).Length==0)return false;
            var theme=AevarethUiRuntime.ResolveTheme();
            if(theme==null)throw new InvalidOperationException("Authored UI theme is required.");
            foreach(var home in root.GetComponentsInChildren<HomeScreen>(true))
            {
                // Commerce owns its settings. Preserve existing legacy hosts; add only where the old extension was admitted.
                if(home.GetComponent<CommerceHost>()!=null)continue;
                var settings=home.GetComponent<AevarethSettingsPanel>();
                if(settings==null)settings=home.gameObject.AddComponent<AevarethSettingsPanel>();
                settings.Author(home,theme);
            }
            EditorFirstSkillAuthoring.AuthorSkillHierarchy(root);
            AevarethUiSkin.Apply(root.transform,theme);
            foreach(var training in root.GetComponentsInChildren<CompanionTrainingView>(true))training.AuthorTrainingStyle();
            var marker=new GameObject(Marker);marker.transform.SetParent(root.transform,false);marker.SetActive(false);
            return true;
        }
        private static void AuthorDecoration()
        {
            string path=UiPath+"DecorativeImage.prefab";
            if(AssetDatabase.LoadAssetAtPath<GameObject>(path)!=null)return;
            var root=new GameObject("Decorative Image",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            try
            {
                root.layer=5;var image=root.GetComponent<Image>();image.raycastTarget=false;image.preserveAspect=true;
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
        private static void AuthorSettingsFixture()
        {
            const string fixtureDirectory="Assets/_Aevareth_Monster_Realm/Tests/Fixtures";
            if(!AssetDatabase.IsValidFolder(fixtureDirectory))AssetDatabase.CreateFolder("Assets/_Aevareth_Monster_Realm/Tests","Fixtures");
            string path=fixtureDirectory+"/LegacySettingsHost.prefab";
            if(AssetDatabase.LoadAssetAtPath<GameObject>(path)!=null)return;
            var root=new GameObject("Legacy Settings Host",typeof(RectTransform),typeof(Canvas));root.SetActive(false);
            try
            {
                root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
                var home=root.AddComponent<HomeScreen>();home.enabled=false;
                var footer=new GameObject("Farm Navigation",typeof(RectTransform)).GetComponent<RectTransform>();
                footer.SetParent(root.transform,false);footer.sizeDelta=new Vector2(1080,330);
                root.AddComponent<AevarethSettingsPanel>().Author(home,AevarethUiRuntime.ResolveTheme());
                // Save an active host without executing Home's gameplay lifecycle during authoring.
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
        private static void RequireValidationProject()
        {
            string project=Path.GetFullPath(Path.Combine(Application.dataPath,"..")).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            if(Application.isPlaying||EditorApplication.isPlayingOrWillChangePlaymode||
                !string.Equals(project,Path.GetFullPath("C:/AevarethCleanupValidation-20261029"),StringComparison.OrdinalIgnoreCase)||
                PlayerSettings.companyName!="CodexValidation"||PlayerSettings.productName!="AevarethExplorationValidated")
                throw new InvalidOperationException("Author only in the prescribed disposable validation project and save identity.");
        }
    }
}
