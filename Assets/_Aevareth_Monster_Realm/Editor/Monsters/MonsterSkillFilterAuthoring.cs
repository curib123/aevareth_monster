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
    /// <summary>Authors the shared monster-view skill library controls without rebuilding either screen.</summary>
    public static class MonsterSkillFilterAuthoring
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/Scenes/";
        [MenuItem("Tools/Aevareth/Project/Author Monster Skill Filters")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var theme=CommerceUiTheme.Load();
            if(theme==null)throw new InvalidOperationException("The monster UI theme is missing.");
            string[] paths={Root+"Home/Home.unity",Root+"World Map/World Map.unity"};
            var scenes=new Scene[paths.Length];var opened=new bool[paths.Length];var views=new MonsterCodexView[paths.Length];
            try
            {
                for(int i=0;i<paths.Length;i++)
                {
                    scenes[i]=SceneManager.GetSceneByPath(paths[i]);opened[i]=!scenes[i].IsValid()||!scenes[i].isLoaded;
                    if(opened[i])scenes[i]=EditorSceneManager.OpenScene(paths[i],OpenSceneMode.Additive);
                    views[i]=scenes[i].GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var data=new SerializedObject(views[i]);var scroll=data.FindProperty("_detailScroll").objectReferenceValue as ScrollRect;
                    if(scroll==null||scroll.content==null)throw new InvalidOperationException("The authored monster detail scroll is missing: "+paths[i]);
                    var existing=scroll.content.Find("Monster Skill Filters");
                    if(existing!=null && (existing.Find("Monster Skill Search")?.GetComponent<InputField>()==null||
                        existing.Find("Monster Skill Clear")?.GetComponent<Button>()==null||existing.Find("Monster Skill Element")?.GetComponent<Button>()==null||
                        existing.Find("Monster Skill Known")?.GetComponent<Button>()==null||existing.Find("Monster Skill Reset")?.GetComponent<Button>()==null))
                        throw new InvalidOperationException("The existing skill filter controls are incomplete: "+paths[i]);
                }
                for(int i=0;i<paths.Length;i++)
                {
                    var data=new SerializedObject(views[i]);var scroll=(ScrollRect)data.FindProperty("_detailScroll").objectReferenceValue;
                    var bar=scroll.content.Find("Monster Skill Filters") as RectTransform;
                    if(bar==null)
                    {
                        bar=CommerceUi.Rect("Monster Skill Filters",scroll.content);
                        var searchFace=CommerceUi.Surface("Monster Skill Search",bar,theme,0,.55f,.78f,1);
                        var value=CommerceUi.Text("Value",searchFace.transform,"",theme,.04f,.08f,.96f,.92f,30);value.alignment=TextAnchor.MiddleLeft;
                        var placeholder=CommerceUi.Text("Placeholder",searchFace.transform,"Find a skill...",theme,.04f,.08f,.96f,.92f,30);placeholder.alignment=TextAnchor.MiddleLeft;placeholder.fontStyle=FontStyle.Italic;placeholder.color=new Color(.38f,.42f,.39f);
                        var search=searchFace.gameObject.AddComponent<InputField>();search.targetGraphic=searchFace;search.textComponent=value;search.placeholder=placeholder;search.characterLimit=64;
                        CommerceUi.Button("Monster Skill Clear",bar,"Clear",theme,.80f,.55f,1,1,null,false,26);
                        CommerceUi.Button("Monster Skill Element",bar,"ELEMENT: ALL  ›",theme,0,0,.40f,.44f,null,false,24);
                        CommerceUi.Button("Monster Skill Known",bar,"SHOW: ALL MOVES  ›",theme,.42f,0,.80f,.44f,null,false,24);
                        CommerceUi.Button("Monster Skill Reset",bar,"Reset",theme,.82f,0,1,.44f,null,false,24);
                    }
                    var empty=scroll.content.Find("Monster Skill Filter Empty")?.GetComponent<Text>()??
                        CommerceUi.Text("Monster Skill Filter Empty",scroll.content,"No skills match these filters.",theme,0,0,1,1,27);
                    empty.alignment=TextAnchor.MiddleLeft;empty.raycastTarget=false;empty.gameObject.SetActive(false);
                    var libraryLabel=scroll.content.Find("CodexSkillLibraryLabel");
                    if(libraryLabel==null)throw new InvalidOperationException("The authored skill library label is missing: "+paths[i]);
                    var panels=data.FindProperty("_skillPanels");
                    var firstPanel=panels.arraySize>0?panels.GetArrayElementAtIndex(0).objectReferenceValue as SkillCardPanel:null;
                    if(firstPanel==null||firstPanel.transform.parent!=scroll.content)
                        throw new InvalidOperationException("The authored skill library cards are missing: "+paths[i]);
                    bar.SetSiblingIndex(firstPanel.transform.GetSiblingIndex());
                    libraryLabel.SetSiblingIndex(bar.GetSiblingIndex()+1);
                    empty.transform.SetSiblingIndex(libraryLabel.GetSiblingIndex()+1);
                    var element=bar.Find("Monster Skill Element").GetComponent<Button>();var known=bar.Find("Monster Skill Known").GetComponent<Button>();
                    data.FindProperty("_skillFilterRoot").objectReferenceValue=bar;
                    data.FindProperty("_skillFilterSearch").objectReferenceValue=bar.Find("Monster Skill Search").GetComponent<InputField>();
                    data.FindProperty("_skillFilterClear").objectReferenceValue=bar.Find("Monster Skill Clear").GetComponent<Button>();
                    data.FindProperty("_skillFilterElement").objectReferenceValue=element;
                    data.FindProperty("_skillFilterKnown").objectReferenceValue=known;
                    data.FindProperty("_skillFilterReset").objectReferenceValue=bar.Find("Monster Skill Reset").GetComponent<Button>();
                    data.FindProperty("_skillFilterElementLabel").objectReferenceValue=element.GetComponentInChildren<Text>(true);
                    data.FindProperty("_skillFilterKnownLabel").objectReferenceValue=known.GetComponentInChildren<Text>(true);
                    data.FindProperty("_skillFilterEmpty").objectReferenceValue=empty;
                    data.ApplyModifiedPropertiesWithoutUndo();bar.gameObject.SetActive(false);
                    EditorSceneManager.MarkSceneDirty(scenes[i]);
                    if(!EditorSceneManager.SaveScene(scenes[i]))throw new InvalidOperationException("Could not save "+paths[i]);
                }
            }
            finally{for(int i=scenes.Length-1;i>=0;i--)if(opened[i]&&scenes[i].IsValid()&&scenes[i].isLoaded)EditorSceneManager.CloseScene(scenes[i],true);}
        }
    }
}
