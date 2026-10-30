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
    public static class MonsterViewAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/Scenes/";

        [MenuItem("Tools/Aevareth/Project/Author Shared Monster View")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var theme=CommerceUiTheme.Load();
            if(theme==null||theme.Elements==null||theme.Elements.Length<10||theme.Elements.Any(sprite=>sprite==null))
                throw new InvalidOperationException("The ten authored elemental backgrounds are required.");
            foreach(string name in new[]{"Home/Home","World Map/World Map"})
            {
                string path=Root+name+".unity";var scene=SceneManager.GetSceneByPath(path);
                bool opened=!scene.IsValid()||!scene.isLoaded;
                if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
                try
                {
                    var view=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var data=new SerializedObject(view);var detail=(GameObject)data.FindProperty("_detail").objectReferenceValue;
                    if(detail==null)throw new InvalidOperationException("The shared detail view is missing in "+path);
                    if(data.FindProperty("_monsterPresentation").objectReferenceValue!=null)continue;
                    var frame=CommerceUi.Rect("Monster View Presentation",detail.transform);
                    frame.SetAsFirstSibling();
                    var heroSlot=CommerceUi.Rect("Monster Hero Slot",frame,0,.66f,1,1);
                    heroSlot.gameObject.AddComponent<RectMask2D>();
                    var background=CommerceUi.Art("Monster Hero Background",heroSlot,theme.Elements[0],0,0,1,1);
                    var fit=background.gameObject.AddComponent<AspectRatioFitter>();fit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;fit.aspectRatio=theme.Elements[0].rect.width/theme.Elements[0].rect.height;
                    var hp=CommerceUi.Surface("Monster HP Bar",frame,theme,.08f,.61f,.92f,.66f);
                    var track=CommerceUi.Rect("Monster HP Track",hp.transform,.13f,.27f,.75f,.73f).gameObject.AddComponent<Image>();track.color=new Color(.12f,.20f,.22f);track.raycastTarget=false;
                    var fill=CommerceUi.Rect("Monster HP Fill",track.transform).gameObject.AddComponent<Image>();fill.color=new Color(.16f,.65f,.47f);fill.raycastTarget=false;
                    CommerceUi.Text("Monster HP Label",hp.transform,"HP",theme,.01f,0,.12f,1,28,true);
                    var hpValue=CommerceUi.Text("Monster HP Value",hp.transform,"",theme,.76f,0,.99f,1,28,true);
                    var tabs=CommerceUi.Rect("Monster View Tabs",frame,.04f,.56f,.96f,.61f);
                    var buttons=new Button[3];string[] captions={"Overview","Skills","Growth"};string[] names={"Monster Overview Tab","Monster Skills Tab","Monster Growth Tab"};
                    for(int i=0;i<buttons.Length;i++)buttons[i]=CommerceUi.Button(names[i],tabs,captions[i],theme,i/3f,0,(i+1)/3f,1,null,true,30);
                    var growth=CommerceUi.Surface("Monster Growth",frame,theme,.04f,.05f,.96f,.55f).rectTransform;
                    var points=CommerceUi.Text("Monster Growth Points",growth,"",theme,.04f,.84f,.96f,.98f,32,true);
                    var values=new Text[4];var allocations=new Button[4];string[] stats={"Offence","Defence","Hp","Critical"};
                    for(int i=0;i<stats.Length;i++)
                    {
                        float top=.82f-i*.18f,bottom=top-.16f;
                        var row=CommerceUi.Surface("Monster Stat "+stats[i],growth,theme,.04f,bottom,.96f,top).rectTransform;
                        CommerceUi.Text("Monster Stat Label",row,stats[i]=="Hp"?"HP":stats[i],theme,.04f,.08f,.43f,.92f,30,true).alignment=TextAnchor.MiddleLeft;
                        values[i]=CommerceUi.Text("Monster Stat Value",row,"",theme,.44f,.08f,.72f,.92f,30,true);
                        allocations[i]=CommerceUi.Button("Monster Allocate "+stats[i],row,"+",theme,.77f,.08f,.98f,.92f,null,true,38);
                    }
                    frame.gameObject.SetActive(false);growth.gameObject.SetActive(false);
                    Set(data,"_monsterPresentation",frame.gameObject);Set(data,"_monsterHeroBackground",background);Array(data,"_monsterHeroBackgrounds",theme.Elements);
                    Set(data,"_monsterHpFill",fill.rectTransform);Set(data,"_monsterHpValue",hpValue);Set(data,"_monsterTabs",tabs);Array(data,"_monsterTabButtons",buttons);
                    Set(data,"_monsterGrowth",growth);Set(data,"_monsterGrowthPoints",points);Array(data,"_monsterGrowthValues",values);Array(data,"_monsterGrowthButtons",allocations);
                    data.ApplyModifiedPropertiesWithoutUndo();EditorSceneManager.MarkSceneDirty(scene);
                    if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save "+path);
                }
                finally {if(opened)EditorSceneManager.CloseScene(scene,true);}
            }
        }
        private static void Set(SerializedObject data,string name,UnityEngine.Object value)=>data.FindProperty(name).objectReferenceValue=value;
        private static void Array<T>(SerializedObject data,string name,T[] values) where T:UnityEngine.Object
        {var property=data.FindProperty(name);property.arraySize=values.Length;for(int i=0;i<values.Length;i++)property.GetArrayElementAtIndex(i).objectReferenceValue=values[i];}
    }
}
