using System;
using System.IO;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Adds only the components previously created on first use.</summary>
    public static class EditorFirstMiscAuthoring
    {
        private const string Root="Assets/_Aevareth_Monster_Realm";
        public static void AuthorExistingPresentationComponents()
        {
            Guard();var previous=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach(var guid in AssetDatabase.FindAssets("t:Prefab",new[]{Root}))
                {
                    var path=AssetDatabase.GUIDToAssetPath(guid);var prefab=PrefabUtility.LoadPrefabContents(path);
                    try{if(AuthorRoot(prefab))PrefabUtility.SaveAsPrefabAsset(prefab,path);}
                    finally{PrefabUtility.UnloadPrefabContents(prefab);}
                }
                foreach(var guid in AssetDatabase.FindAssets("t:Scene",new[]{Root+"/Scenes"}))
                {
                    var scene=EditorSceneManager.OpenScene(AssetDatabase.GUIDToAssetPath(guid));bool changed=false;
                    foreach(var owner in scene.GetRootGameObjects())changed=AuthorRoot(owner)||changed;
                    if(changed){EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);}
                }
                AssetDatabase.SaveAssets();Debug.Log("Editor-first miscellaneous presentation components authored additively.");
            }
            finally{EditorFirstHybridAuthoring.RestoreSetup(previous);}
        }
        public static bool AuthorRoot(GameObject owner)
        {
            bool changed=false;
            foreach(var avatar in owner.GetComponentsInChildren<ExplorationAvatarView>(true))
            {
                if(avatar.Portrait==null)continue;
                var property=new SerializedObject(avatar).FindProperty("_mesh");
                if(property.objectReferenceValue!=null)continue;
                avatar.AuthorMesh();EditorUtility.SetDirty(avatar);changed=true;
            }
            foreach(var home in owner.GetComponentsInChildren<HomeScreen>(true))changed=EnsureGate(home.gameObject)||changed;
            foreach(var world in owner.GetComponentsInChildren<WorldMapScreen>(true))
            {
                changed=EnsureGate(world.gameObject)||changed;
                var field=new SerializedObject(world).FindProperty("_fieldView").objectReferenceValue as Component;
                if(field!=null)changed=EnsureGate(field.gameObject)||changed;
            }
            foreach(var training in owner.GetComponentsInChildren<CompanionTrainingView>(true))
            {
                var close=new SerializedObject(training).FindProperty("_close").objectReferenceValue as Button;
                if(close==null||close.GetComponentInChildren<GameCloseButtonGraphic>(true)!=null)continue;
                GameCloseButtonGraphic.Author(close);EditorUtility.SetDirty(close);changed=true;
            }
            return changed;
        }
        private static bool EnsureGate(GameObject owner)
        {
            if(owner.GetComponent<CanvasGroup>()!=null)return false;
            owner.AddComponent<CanvasGroup>();return true;
        }
        private static void Guard()
        {
            var project=Path.GetFullPath(Path.Combine(Application.dataPath,"..")).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            if(!string.Equals(project,Path.GetFullPath("C:/AevarethCleanupValidation-20261029"),StringComparison.OrdinalIgnoreCase)||PlayerSettings.companyName!="CodexValidation"||PlayerSettings.productName!="AevarethExplorationValidated")
                throw new InvalidOperationException("Misc authoring requires the isolated cleanup validation project and save identity.");
            for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++)
            {
                var scene=UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if(scene.isLoaded&&scene.isDirty&&scene.rootCount>0)throw new InvalidOperationException("Save modified scenes before misc authoring.");
            }
        }
    }
}
