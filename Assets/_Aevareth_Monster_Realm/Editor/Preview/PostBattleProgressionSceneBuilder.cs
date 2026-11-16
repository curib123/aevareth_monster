using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    public static class PostBattleProgressionSceneBuilder
    {
        public static void RenderPreviews()
        {
            string output=Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if(string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Set an external preview directory.");
            Directory.CreateDirectory(output);
            var previous=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene=EditorSceneManager.OpenScene(AdventureUiBuilder.Root+"/Scenes/Battle/Battle.unity",OpenSceneMode.Single);
                Canvas canvas=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<Canvas>(true))
                    .Single(value=>value.name=="Battle Canvas");
                BattleScreen screen=canvas.GetComponent<BattleScreen>();
                var controller=canvas.GetComponentInChildren<ProgressionSequenceController>(true);
                foreach(MapElement element in Elements.All)
                {
                    var monster=AssetDatabase.FindAssets("t:MonsterDefinition",new[]{AdventureUiBuilder.Root+"/Data/Adventure/Monsters"})
                        .Select(id=>AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(id)))
                        .First(value=>value.Element==element && value.GetEvolutionStage(10)>1);
                    int before=MonsterGrowth.ExperienceForLevel(9),after=MonsterGrowth.ExperienceForLevel(10);
                    var record=MonsterProgressionRecord.Preview(monster,before,after);
                    screen.PreviewBattleGrowth(monster,before,after,after-before);
                    Capture(element+"-level",ProgressionPhase.LevelUp,.5f,540,960);
                    Capture(element+"-skill",ProgressionPhase.SkillUnlocked,.5f,540,960);
                    Capture(element+"-transform",ProgressionPhase.Evolution,.62f,540,960);
                    Capture(element+"-evolved",ProgressionPhase.EvolutionComplete,1f,540,960);
                    if(element==MapElement.Fire)
                    {
                        Capture("portrait-tall",ProgressionPhase.Summary,1,540,1200);
                        Capture("portrait-tablet",ProgressionPhase.Summary,1,768,1024);
                        Capture("portrait-wide",ProgressionPhase.Summary,1,1280,720);
                    }
                    void Capture(string name,ProgressionPhase phase,float time,int width,int height)
                    {
                        RenderPreview(canvas,canvas.worldCamera,width,height,Path.Combine(output,"progression-"+name+".png"),
                            ()=>{canvas.GetComponent<PortraitFrame>().ApplyLayout();controller.Preview(record,phase,time);});
                    }
                }
            }
            finally
            {
                if(previous.Any(scene=>scene.isLoaded&&scene.isActive&&!string.IsNullOrEmpty(scene.path))) EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            }
        }
    }
}
