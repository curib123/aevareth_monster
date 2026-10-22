using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    public static class SanctuaryCodexSceneBuilder
    {
        public static void BuildAndRender(){HomeSceneBuilder.Build();RenderPreviews();}
        public static void RenderPreviews()
        {
            string output=Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if(string.IsNullOrEmpty(output)||Path.GetFullPath(output).StartsWith(Application.dataPath,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Preview output must be outside Assets.");
            Directory.CreateDirectory(output);var previous=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene=EditorSceneManager.OpenScene(AdventureUiBuilder.Root+"/Scenes/Home/Home.unity",OpenSceneMode.Single);
                var canvas=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<Canvas>()).Single();
                var farm=canvas.GetComponent<SanctuaryScreen>();
                var catalog=AssetDatabase.FindAssets("t:MonsterDefinition",new[]{AdventureUiBuilder.Root+"/Data/Adventure/Monsters"}).Select(g=>AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g))).OrderBy(m=>m.Id,StringComparer.Ordinal).ToArray();
                string[] ids={"leafkit","aquafin","flampio"};
                var farmFields=new SerializedObject(farm);
                string[] habitats={"WILDFLOWER MEADOW","PEARLWATER POND","SUNWARM STABLE"};
                for(int i=0;i<3;i++)
                {
                    var monster=catalog.Single(m=>m.Id==ids[i]);int level=i==1?10:1;farm.PlaceResident(i,monster.GetFrontForLevel(level));
                    ((Text)farmFields.FindProperty("_paddockLabels").GetArrayElementAtIndex(i).objectReferenceValue).text=habitats[i]+"\n"+monster.DisplayName+" · Lv. "+level+"\nFully recovered";
                }
                foreach(var size in new[]{new Vector2Int(540,960),new Vector2Int(540,1200),new Vector2Int(768,1024),new Vector2Int(1280,720)})
                    RenderPreview(canvas,canvas.worldCamera,size.x,size.y,Path.Combine(output,"sanctuary-"+size.x+"x"+size.y+".png"));
                var view=canvas.GetComponentInChildren<MonsterCodexView>(true);
                var session=new WorldSession();
                view.Open(session,"flampio",null);
                foreach(var size in new[]{new Vector2Int(540,960),new Vector2Int(540,1200),new Vector2Int(768,1024),new Vector2Int(1280,720)})
                {RenderPreview(canvas,canvas.worldCamera,size.x,size.y,Path.Combine(output,"codex-grid-"+size.x+"x"+size.y+".png"),view.ApplyLayout);}
                // Use existing UI events for authoring; this in-memory session cannot save player data.
                view.SetFilter("flampio",-1,CodexDiscovery.All);
                view.GetComponentsInChildren<MonsterCodexCard>(true).First(card=>card.gameObject.activeInHierarchy).Button.onClick.Invoke();
                foreach(var size in new[]{new Vector2Int(540,960),new Vector2Int(540,1200),new Vector2Int(768,1024),new Vector2Int(1280,720)})
                {RenderPreview(canvas,canvas.worldCamera,size.x,size.y,Path.Combine(output,"codex-detail-"+size.x+"x"+size.y+".png"),view.ApplyLayout);}
                view.SelectForm(4);
                RenderPreview(canvas,canvas.worldCamera,540,960,Path.Combine(output,"codex-essence.png"),view.ApplyLayout);
                view.SetTab(true);
                RenderPreview(canvas,canvas.worldCamera,540,960,Path.Combine(output,"codex-skills.png"),view.ApplyLayout);
                view.BackToLibrary();
                view.SetFilter("not discovered",-1,CodexDiscovery.All);RenderPreview(canvas,canvas.worldCamera,540,960,Path.Combine(output,"codex-empty.png"),view.ApplyLayout);
                view.Close();
            }
            finally {RestoreScenes(previous);}
        }
    }
}
