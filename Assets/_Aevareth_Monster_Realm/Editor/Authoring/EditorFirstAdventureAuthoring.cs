using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.BattleHudArtworkAuthoring;

namespace Aevareth.Editor
{
    /// <summary>Adds serialized adventure sheets to the two existing host scenes only.</summary>
    public static class EditorFirstAdventureAuthoring
    {
        private const string Root="Assets/_Aevareth_Monster_Realm";
        private const string Prefabs=Root+"/Prefabs/UI";

        [MenuItem("Tools/Aevareth/Adventure/Redesign Journey Journal")]
        public static void RedesignJournal()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            const string prefabPath = Prefabs + "/AdventureJournalSheet.prefab";
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var view = root.GetComponent<AdventureJournalView>();
                var data = new SerializedObject(view);
                var panel = (RealmPanel)data.FindProperty("_panel").objectReferenceValue;
                var panelData = new SerializedObject(panel);
                var frame = (RectTransform)panelData.FindProperty("_frame").objectReferenceValue;
                var theme = CommerceUiTheme.Load();
                var paper = frame.Find("Realm Parchment").GetComponent<Image>();
                if (frame.Find("Journal Header") != null) return;
                var overlay = (RectTransform)panelData.FindProperty("_overlay").objectReferenceValue;
                overlay.GetComponent<Image>().color = new Color(.01f, .025f, .035f, .74f);
                CommerceUi.Region(paper.rectTransform, .025f, .025f, .975f, .975f);
                paper.sprite = theme.Paper;
                paper.type = Image.Type.Simple;
                paper.transform.Find("Gilded Frame")?.gameObject.SetActive(false);
                ResultOutline(paper.transform, CommerceUi.Gold);

                var title = (Text)panelData.FindProperty("_title").objectReferenceValue;
                var header = CommerceUi.Rect("Journal Header", frame, .06f, 1f, .94f, 1f);
                header.pivot = new Vector2(.5f, 1f);
                header.anchoredPosition = new Vector2(0f, -24f);
                header.sizeDelta = new Vector2(0f, 128f);
                title.transform.SetParent(header, false);
                CommerceUi.Region(title.rectTransform, .14f, .05f, .86f, .97f);
                ResultText(title, theme.Heading, 54, TextAnchor.MiddleCenter);
                title.color = CommerceUi.Title;
                var close = (Button)panelData.FindProperty("_close").objectReferenceValue;
                close.transform.SetParent(header, false);
                var closeRect = (RectTransform)close.transform;
                closeRect.anchorMin = closeRect.anchorMax = new Vector2(1f, .53f);
                closeRect.anchoredPosition = new Vector2(-55f, 0f);
                closeRect.sizeDelta = new Vector2(112f, 112f);
                frame.Find("Journal Title Rule")?.SetParent(header, false);
                ResultRule("Journal Title Rule", header, 0f, 0f, 1f, CommerceUi.Gold, 2f);
                var recap = panel.Body.Find("Current Quest Objective");
                if (recap != null) UnityEngine.Object.DestroyImmediate(recap.gameObject);
                CommerceUi.Region(panel.Body, .06f, 0f, .94f, 1f);
                panel.Body.offsetMin = new Vector2(0f, 40f);
                panel.Body.offsetMax = new Vector2(0f, -172f);
                var tabs = data.FindProperty("_tabs");
                for (int i = 0; i < tabs.arraySize; i++)
                {
                    var tab = (Button)tabs.GetArrayElementAtIndex(i).objectReferenceValue;
                    var rect = (RectTransform)tab.transform;
                    rect.anchoredPosition = Vector2.zero;
                    rect.sizeDelta = new Vector2(0f, 124f);
                    tab.image.sprite = null;
                    tab.transform.Find("Gilded Frame")?.gameObject.SetActive(false);
                    ResultText(tab.GetComponentInChildren<Text>(true), theme.Body, 36, TextAnchor.MiddleCenter);
                }
                var entries = (ScrollRect)data.FindProperty("_entries").objectReferenceValue;
                var entriesRect = (RectTransform)entries.transform;
                entriesRect.offsetMax = new Vector2(0f, -140f);
                var row = (Image)data.FindProperty("_rowTemplate").objectReferenceValue;
                row.sprite = null;
                row.color = new Color(.78f, .68f, .48f, .17f);
                row.raycastTarget = false;
                row.transform.Find("Gilded Frame")?.gameObject.SetActive(false);
                if (PrefabUtility.SaveAsPrefabAsset(root, prefabPath) == null)
                    throw new InvalidOperationException("Could not save the Journey Journal.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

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
