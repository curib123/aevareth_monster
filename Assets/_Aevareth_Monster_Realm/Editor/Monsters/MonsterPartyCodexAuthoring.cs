using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Adds party controls to the two existing authored Codex screens without rebuilding them.</summary>
    public static class MonsterPartyCodexAuthoring
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/Scenes/";

        [MenuItem("Tools/Aevareth/Project/Author Codex Party Controls")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var theme=CommerceUiTheme.Load();
            if(theme==null)throw new InvalidOperationException("The existing companion UI theme is missing.");
            string[] paths={Root+"Home/Home.unity",Root+"World Map/World Map.unity"};
            var scenes=new Scene[paths.Length];var opened=new bool[paths.Length];var views=new MonsterCodexView[paths.Length];
            try
            {
                for(int i=0;i<paths.Length;i++)
                {
                    scenes[i]=SceneManager.GetSceneByPath(paths[i]);opened[i]=!scenes[i].IsValid()||!scenes[i].isLoaded;
                    if(opened[i])scenes[i]=EditorSceneManager.OpenScene(paths[i],OpenSceneMode.Additive);
                    views[i]=scenes[i].GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var data=new SerializedObject(views[i]);
                    var library=data.FindProperty("_library").objectReferenceValue as GameObject;
                    var detail=data.FindProperty("_detail").objectReferenceValue as GameObject;
                    var cards=data.FindProperty("_cards");
                    if(library==null||detail==null||cards==null||cards.arraySize==0)
                        throw new InvalidOperationException("The existing Codex hierarchy is incomplete: "+paths[i]);
                    if(library.transform.Find("Codex Party Tabs")!=null||detail.transform.Find("Codex Party Toggle")!=null||
                       data.FindProperty("_partyLibraryTabs").objectReferenceValue!=null)
                        throw new InvalidOperationException("The Codex party controls already exist; edit them in the Inspector: "+paths[i]);
                    for(int c=0;c<cards.arraySize;c++)
                    {
                        var card=cards.GetArrayElementAtIndex(c).objectReferenceValue as MonsterCodexCard;
                        if(card==null||card.transform.Find("Party State")!=null||new SerializedObject(card).FindProperty("_partyState").objectReferenceValue!=null)
                            throw new InvalidOperationException("A Codex card is missing or already has party state: "+paths[i]);
                    }
                }
                for(int i=0;i<paths.Length;i++)
                {
                    var data=new SerializedObject(views[i]);
                    var library=(GameObject)data.FindProperty("_library").objectReferenceValue;
                    var detail=(GameObject)data.FindProperty("_detail").objectReferenceValue;
                    var tabs=CommerceUi.Rect("Codex Party Tabs",library.transform);
                    var all=CommerceUi.Button("All Monster Codex",tabs,"All Monster Codex",theme,0,0,.49f,1,null,false,28);
                    var owned=CommerceUi.Button("Captured Equipped Monsters",tabs,"Captured / Equipped",theme,.51f,0,1,1,null,false,28);
                    var toggle=CommerceUi.Button("Codex Party Toggle",detail.transform,"Equip",theme,0,0,1,1,null,true,27);
                    var notice=CommerceUi.Text("Codex Party Notice",detail.transform,string.Empty,theme,0,0,1,1,23,true);
                    notice.raycastTarget=false;notice.gameObject.SetActive(false);
                    toggle.gameObject.SetActive(false);
                    var cards=data.FindProperty("_cards");
                    for(int c=0;c<cards.arraySize;c++)
                    {
                        var card=(MonsterCodexCard)cards.GetArrayElementAtIndex(c).objectReferenceValue;
                        var state=CommerceUi.Text("Party State",card.transform,string.Empty,theme,.49f,.79f,.96f,.96f,23,true);
                        state.color=new Color(.96f,.89f,.68f);state.alignment=TextAnchor.MiddleRight;
                        var outline=state.gameObject.AddComponent<Outline>();outline.effectColor=new Color(.063f,.173f,.188f,.9f);outline.effectDistance=new Vector2(1.5f,-1.5f);
                        state.gameObject.SetActive(false);
                        var cardData=new SerializedObject(card);cardData.FindProperty("_partyState").objectReferenceValue=state;cardData.ApplyModifiedPropertiesWithoutUndo();
                    }
                    data.FindProperty("_partyLibraryTabs").objectReferenceValue=tabs;
                    data.FindProperty("_allMonstersTab").objectReferenceValue=all;
                    data.FindProperty("_ownedMonstersTab").objectReferenceValue=owned;
                    data.FindProperty("_partyToggle").objectReferenceValue=toggle;
                    data.FindProperty("_partyToggleLabel").objectReferenceValue=toggle.GetComponentInChildren<Text>(true);
                    data.FindProperty("_partyNotice").objectReferenceValue=notice;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(scenes[i]);
                    if(!EditorSceneManager.SaveScene(scenes[i]))throw new InvalidOperationException("Could not save "+paths[i]);
                }
            }
            finally{for(int i=scenes.Length-1;i>=0;i--)if(opened[i]&&scenes[i].IsValid()&&scenes[i].isLoaded)EditorSceneManager.CloseScene(scenes[i],true);}
        }
    }
}
