using System;
using System.IO;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Aevareth.Editor
{
    /// <summary>Adds bound commerce templates without rebuilding existing screens.</summary>
    public static class EditorFirstCommerceAuthoring
    {
        [MenuItem("Tools/Aevareth/Author Editor First Commerce (Validation Only)")]
        public static void AuthorExisting()
        {
            CommerceShellBuilder.Guard();
            if(!string.Equals(Path.GetFullPath(Application.dataPath),Path.GetFullPath("C:/AevarethCleanupValidation-20261029/Assets"),StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Use C:/AevarethCleanupValidation-20261029 for commerce authoring.");
            var setup=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var prefab=PrefabUtility.LoadPrefabContents(CommerceShellBuilder.PrefabPath);
                try{AuthorRoot(prefab);PrefabUtility.SaveAsPrefabAsset(prefab,CommerceShellBuilder.PrefabPath);}
                finally{PrefabUtility.UnloadPrefabContents(prefab);}
                foreach(var name in new[]{"Home/Home","World Map/World Map","Starter Selection/Starter Selection"})
                {
                    var scene=EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/"+name+".unity");
                    foreach(var root in scene.GetRootGameObjects())AuthorRoot(root);
                    EditorSceneManager.SaveScene(scene);
                }
                AssetDatabase.SaveAssets();
            }
            finally
            {
                if(setup.Any(item=>item.isLoaded&&item.isActive))EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            }
        }
        public static void AuthorRoot(GameObject root)
        {
            foreach(var view in root.GetComponentsInChildren<InventoryShopView>(true)){view.Author(CommerceUiTheme.Load());EditorUtility.SetDirty(view);}
            foreach(var view in root.GetComponentsInChildren<CompanionTrainingView>(true)){view.AuthorCommercePresentation();EditorUtility.SetDirty(view);}
            foreach(var view in root.GetComponentsInChildren<CompanionCarousel>(true)){view.AuthorNavigationHints();EditorUtility.SetDirty(view);}
            foreach(var view in root.GetComponentsInChildren<PrismIconGraphic>(true)){view.AuthorGlyph();EditorUtility.SetDirty(view);}
        }
    }
}
