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
    /// <summary>Explicit migration of the shared monster-view skill library.</summary>
    public static class MonsterSkillFilterAuthoring
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/Scenes/";
        private static readonly string[] FilterFields={"_skillFilterRoot","_skillFilterSearch","_skillFilterClear","_skillFilterElement",
            "_skillFilterKnown","_skillFilterReset","_skillFilterElementLabel","_skillFilterKnownLabel","_skillFilterEmpty"};

        [MenuItem("Tools/Aevareth/Project/Remove Monster Skill Filters")]
        public static void Remove()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string[] paths={Root+"Home/Home.unity",Root+"World Map/World Map.unity"};
            var scenes=new Scene[paths.Length];var opened=new bool[paths.Length];var views=new MonsterCodexView[paths.Length];
            var bars=new GameObject[paths.Length];var emptyLabels=new GameObject[paths.Length];
            try
            {
                for(int i=0;i<paths.Length;i++)
                {
                    scenes[i]=SceneManager.GetSceneByPath(paths[i]);opened[i]=!scenes[i].IsValid()||!scenes[i].isLoaded;
                    if(opened[i])scenes[i]=EditorSceneManager.OpenScene(paths[i],OpenSceneMode.Additive);
                    views[i]=scenes[i].GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var data=new SerializedObject(views[i]);var scroll=data.FindProperty("_detailScroll").objectReferenceValue as ScrollRect;
                    if(scroll==null||scroll.content==null)throw new InvalidOperationException("The authored monster detail scroll is missing: "+paths[i]);
                    var bar=scroll.content.Find("Monster Skill Filters");var empty=scroll.content.Find("Monster Skill Filter Empty");
                    if(bar==null&&empty==null&&FilterFields.All(field=>data.FindProperty(field)!=null&&data.FindProperty(field).objectReferenceValue==null))continue;
                    if(bar==null||empty==null||scroll.content.Find("CodexSkillLibraryLabel")==null)
                        throw new InvalidOperationException("The authored monster skill filters are incomplete: "+paths[i]);
                    UnityEngine.Object[] expected={bar,bar.Find("Monster Skill Search")?.GetComponent<InputField>(),
                        bar.Find("Monster Skill Clear")?.GetComponent<Button>(),bar.Find("Monster Skill Element")?.GetComponent<Button>(),
                        bar.Find("Monster Skill Known")?.GetComponent<Button>(),bar.Find("Monster Skill Reset")?.GetComponent<Button>(),
                        bar.Find("Monster Skill Element")?.GetComponentInChildren<Text>(true),bar.Find("Monster Skill Known")?.GetComponentInChildren<Text>(true),
                        empty.GetComponent<Text>()};
                    for(int j=0;j<FilterFields.Length;j++)
                    {
                        var property=data.FindProperty(FilterFields[j]);
                        if(property==null||expected[j]==null||property.objectReferenceValue!=expected[j])
                            throw new InvalidOperationException("The monster skill filter binding "+FilterFields[j]+" is invalid: "+paths[i]);
                    }
                    bars[i]=bar.gameObject;emptyLabels[i]=empty.gameObject;
                }
                for(int i=0;i<paths.Length;i++)
                {
                    if(bars[i]==null)continue;
                    var data=new SerializedObject(views[i]);
                    foreach(string field in FilterFields)data.FindProperty(field).objectReferenceValue=null;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    Undo.DestroyObjectImmediate(bars[i]);Undo.DestroyObjectImmediate(emptyLabels[i]);
                    EditorSceneManager.MarkSceneDirty(scenes[i]);
                    if(!EditorSceneManager.SaveScene(scenes[i]))throw new InvalidOperationException("Could not save "+paths[i]);
                }
            }
            finally{for(int i=scenes.Length-1;i>=0;i--)if(opened[i]&&scenes[i].IsValid()&&scenes[i].isLoaded)EditorSceneManager.CloseScene(scenes[i],true);}
        }
    }
}
