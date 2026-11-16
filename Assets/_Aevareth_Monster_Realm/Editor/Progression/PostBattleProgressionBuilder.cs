using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    internal static class PostBattleProgressionBuilder
    {
        internal static void AuthorExistingSceneBatch()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            const string scenePath = AdventureUiBuilder.Root + "/Scenes/Battle/Battle.unity";
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                var controller = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ProgressionSequenceController>(true)).Single();
                var fields = new SerializedObject(controller);
                AddSkillReveal((RectTransform)controller.transform, fields);
                fields.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The Battle scene could not be saved.");
            }
            finally
            {
                if (previous.Any(item => item.isLoaded && item.isActive && !string.IsNullOrEmpty(item.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        internal static ProgressionSequenceController Build(RectTransform parent)
        {
            RectTransform root=CreateRect("Post Battle Progression",parent);Stretch(root);
            var controller=root.gameObject.AddComponent<ProgressionSequenceController>();
            Text ribbon=Label(root,"ProgressionParticipants",1440,820,56,22);
            Text name=Label(root,"ProgressionMonsterName",1368,840,60,38);name.color=new Color(1,.88f,.6f);
            Text stage=Label(root,"ProgressionStage",1312,800,42,25);
            Image flash=CreateImage("ProgressionSoftFlash",root,null);Stretch(flash.rectTransform);flash.color=Color.clear;flash.raycastTarget=false;
            RectTransform effectRoot=CreateRect("ProgressionElementalEffects",root);
            AdventureUiBuilder.Place(effectRoot,540,1088,650,650);
            var effects=effectRoot.gameObject.AddComponent<ProgressionCelebrationGraphic>();effects.raycastTarget=false;
            Image portrait=Portrait(root,"ProgressionPortrait");
            Image after=Portrait(root,"ProgressionAfterPortrait");
            Text floating=Label(root,"ProgressionFloatingExp",1190,340,58,36);floating.rectTransform.anchoredPosition=new Vector2(754,1190);
            floating.color=new Color(1,.86f,.42f);
            Text phase=Label(root,"ProgressionPhase",866,840,64,34);phase.color=new Color(1,.86f,.42f);
            Image track=CreateImage("Battle XP Track",root,null);
            AdventureUiBuilder.Place(track.rectTransform,540,795,760,24);track.color=new Color(.01f,.03f,.06f);
            FantasyUiStyle.Panel(track,3f);
            Image fill=CreateImage("Battle XP Fill",track.transform,null);Stretch(fill.rectTransform);
            fill.color=new Color(.47f,.87f,.86f);fill.raycastTarget=false;
            Text progress=Label(root,"BattleGrowthProgress",748,820,42,26);progress.color=new Color(.6f,.93f,.96f);
            Text summary=Label(root,"BattleGrowthSummary",618,840,206,26);summary.color=new Color(.98f,.92f,.76f);
            Text skills=Label(root,"ProgressionSkills",452,830,100,25);skills.color=new Color(.65f,.92f,.98f);
            Image advanceFace=CreateImage("ProgressionAdvance",root,null);
            AdventureUiBuilder.Place(advanceFace.rectTransform,540,338,800,88);FantasyUiStyle.Panel(advanceFace,8f);advanceFace.raycastTarget=true;
            Button advance=advanceFace.gameObject.AddComponent<Button>();advance.targetGraphic=advanceFace;
            Text buttonLabel=AdventureUiBuilder.Label("Label",advanceFace.transform,"SKIP ANIMATION",400,44,760,60,28);buttonLabel.raycastTarget=false;
            var audio=root.gameObject.AddComponent<AudioSource>();audio.playOnAwake=false;audio.spatialBlend=0;
            var fields=new SerializedObject(controller);
            AddSkillReveal(root,fields);
            Set(fields,"_participantRibbon",ribbon);Set(fields,"_monsterName",name);Set(fields,"_stageLabel",stage);
            Set(fields,"_phaseLabel",phase);Set(fields,"_floatingExp",floating);Set(fields,"_growthSummary",summary);
            Set(fields,"_growthProgress",progress);Set(fields,"_growthFill",fill.rectTransform);Set(fields,"_skills",skills);
            Set(fields,"_portrait",portrait);Set(fields,"_afterPortrait",after);Set(fields,"_flash",flash);
            Set(fields,"_effects",effects);Set(fields,"_advance",advance);Set(fields,"_audio",audio);
            var levelSound=AssetDatabase.LoadAssetAtPath<AudioClip>(AdventureUiBuilder.Root+"/Audio/Skills/light-release.wav");
            Set(fields,"_levelSound",levelSound);Set(fields,"_skillSound",levelSound);
            var sounds=fields.FindProperty("_evolutionSounds");sounds.arraySize=10;
            string[] elements={"grass","water","fire","air","electric","ice","light","dark","poison","psychic"};
            for(int i=0;i<10;i++) sounds.GetArrayElementAtIndex(i).objectReferenceValue=
                AssetDatabase.LoadAssetAtPath<AudioClip>(AdventureUiBuilder.Root+"/Audio/Skills/"+elements[i]+"-release.wav");
            fields.ApplyModifiedPropertiesWithoutUndo();
            controller.Hide();
            return controller;
        }

        private static void AddSkillReveal(RectTransform root, SerializedObject fields)
        {
            if (fields.FindProperty("_skillRevealRoot").objectReferenceValue != null) return;
            var theme = CommerceUiTheme.Load();
            Image skillReveal=CommerceUi.Surface("Progression Skill Reveal",root,theme,.22f,.44f,.78f,.66f,true);
            skillReveal.raycastTarget=false;
            var skillArt=SkillArtworkView.Create(skillReveal.transform,"Progression Skill Artwork");
            if(skillArt==null)throw new InvalidOperationException("The shared skill artwork socket could not be authored.");
            CommerceUi.Region((RectTransform)skillArt.transform,.035f,.10f,.32f,.90f);
            Text skillElementType=CommerceUi.Text("Progression Skill Element Type",skillReveal.transform,string.Empty,theme,.34f,.25f,.93f,.48f,28,true);
            skillElementType.color=new Color(.96f,.89f,.68f);
            var roleRoot=new GameObject("Progression Skill Role",typeof(RectTransform),typeof(CanvasRenderer),typeof(SkillRoleIcon));
            roleRoot.layer=skillReveal.gameObject.layer;roleRoot.transform.SetParent(skillReveal.transform,false);
            var roleIcon=roleRoot.GetComponent<SkillRoleIcon>();CommerceUi.Region(roleIcon.rectTransform,.84f,.58f,.96f,.86f);
            skillReveal.gameObject.SetActive(false);
            Set(fields,"_skillRevealRoot",skillReveal.gameObject);Set(fields,"_skillArt",skillArt);
            Set(fields,"_skillElementType",skillElementType);Set(fields,"_skillRoleIcon",roleIcon);
            var sound=AssetDatabase.LoadAssetAtPath<AudioClip>(AdventureUiBuilder.Root+"/Audio/Skills/light-release.wav");
            Set(fields,"_skillSound",sound);
            fields.ApplyModifiedPropertiesWithoutUndo();
        }
        private static Text Label(RectTransform parent,string name,float y,float width,float height,int size)=>
            AdventureUiBuilder.Label(name,parent,string.Empty,540,y,width,height,size);
        private static Image Portrait(RectTransform parent,string name)
        {
            Image image=CreateImage(name,parent,null);
            AdventureUiBuilder.Place(image.rectTransform,540,1088,340,340);image.preserveAspect=true;image.raycastTarget=false;
            return image;
        }
        private static void Set(SerializedObject target,string name,UnityEngine.Object value)=>target.FindProperty(name).objectReferenceValue=value;
    }
}
