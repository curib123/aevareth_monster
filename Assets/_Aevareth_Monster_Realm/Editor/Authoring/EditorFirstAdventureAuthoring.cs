using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Adds serialized adventure sheets to the two existing host scenes only.</summary>
    public static class EditorFirstAdventureAuthoring
    {
        private const string Root="Assets/_Aevareth_Monster_Realm";
        private const string Prefabs=Root+"/Prefabs/UI";
        public static void AuthorHomeAndWorldMap()
        {
            Guard();var previous=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var theme=CommerceUiTheme.Load();var catalog=CommerceCatalog.Load();
                if(theme==null||catalog==null)throw new InvalidOperationException("Existing commerce theme and catalog are required.");
                Directory.CreateDirectory(Prefabs);AssetDatabase.Refresh();
                foreach(var relative in new[]{"Home/Home","World Map/World Map"})
                {
                    var scene=EditorSceneManager.OpenScene(Root+"/Scenes/"+relative+".unity");
                    var hosts=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<RealmAdventureHost>(true)).ToArray();
                    if(hosts.Length!=1)throw new InvalidOperationException("Expected one existing adventure host in "+relative);
                    var host=hosts[0];host.Author(theme,catalog);
                    var serialized=new SerializedObject(host);
                    SaveSheet(serialized.FindProperty("_journal").objectReferenceValue as Component,"AdventureJournalSheet");
                    SaveSheet(serialized.FindProperty("_rest").objectReferenceValue as Component,"AdventureCampSheet");
                    EditorUtility.SetDirty(host);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
                }
                AssetDatabase.SaveAssets();
                Debug.Log("Editor-first adventure: authored Home and World Map journal/camp sheets and reusable prefabs.");
            }
            finally{EditorFirstHybridAuthoring.RestoreSetup(previous);}
        }
        private static void SaveSheet(Component sheet,string name)
        {
            if(sheet==null)return;
            if(PrefabUtility.GetCorrespondingObjectFromSource(sheet.gameObject)!=null)return;
            // A scene can hold a different prefab instance; save the existing contents without rebuilding its owner.
            var path=Prefabs+"/"+name+".prefab";
            PrefabUtility.SaveAsPrefabAssetAndConnect(sheet.gameObject,path,InteractionMode.AutomatedAction);
        }
        private static void Guard()
        {
            var project=Path.GetFullPath(Path.Combine(Application.dataPath,"..")).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            if(!string.Equals(project,Path.GetFullPath("C:/AevarethCleanupValidation-20261029"),StringComparison.OrdinalIgnoreCase)||PlayerSettings.companyName!="CodexValidation"||PlayerSettings.productName!="AevarethExplorationValidated")
                throw new InvalidOperationException("Adventure authoring requires the isolated cleanup validation project and save identity.");
            for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++)
            {
                var scene=UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if(scene.isLoaded&&scene.isDirty&&scene.rootCount>0)throw new InvalidOperationException("Save modified scenes before adventure authoring.");
            }
        }
    }
}
