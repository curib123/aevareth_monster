using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Debug=UnityEngine.Debug;
using Object=UnityEngine.Object;

namespace Aevareth.Editor
{
    public static partial class CinematicVfxDemoAuthoring
    {
        public static void Capture()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string output=Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if(!Application.isBatchMode||!JourneySavePaths.IsTestSession||string.IsNullOrEmpty(output)||
                Path.GetFullPath(output).StartsWith(Application.dataPath,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Use a scoped batch camera-preview session outside Assets.");
            Directory.CreateDirectory(output);
            int originalQuality=QualitySettings.GetQualityLevel();QualitySettings.SetQualityLevel(Mathf.Min(3,QualitySettings.names.Length-1),false);
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleScreen>(true)).Single();
                var canvas=screen.GetComponentInParent<Canvas>();var layout=screen.GetComponent<BattleStageLayout>();
                var data=new SerializedObject(screen);
                var player=(Image)data.FindProperty("_playerArt").objectReferenceValue;
                var enemy=(Image)data.FindProperty("_enemyArt").objectReferenceValue;
                var controller=(BattleCinematicPlayer)data.FindProperty("_cinematicPlayer").objectReferenceValue;
                var controllerData=new SerializedObject(controller);
                var arena=(RectTransform)controllerData.FindProperty("_arena").objectReferenceValue;
                var effects=(RectTransform)controllerData.FindProperty("_effectRoot").objectReferenceValue;
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"Data/Adventure/Worlds/verdant-reach.asset");
                var defender=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"Data/Adventure/Monsters/leafkit.asset");
                var monsters=AssetDatabase.FindAssets("t:MonsterDefinition",new[]{Root+"Data/Adventure/Monsters"})
                    .Select(g=>AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
                Vector2 arenaPosition=arena.anchoredPosition;Vector3 arenaScale=arena.localScale;Quaternion arenaRotation=arena.localRotation;
                foreach(string id in Ids)
                {
                    var skill=BattleSkills.Find(id);var caster=monsters.Where(m=>m.Element==skill.Element).OrderBy(m=>m.name).First();
                    screen.PreviewBattle(map,defender,caster,true);
                    var source=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Root+"Prefabs/Skills/"+id+".prefab");
                    var owner=Object.Instantiate(source,effects,false);owner.gameObject.SetActive(true);
                    var rect=(RectTransform)owner.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
                    var statusSource=owner.GetComponentInChildren<SkillStatusPresentation>(true);
                    var status=statusSource!=null?Object.Instantiate(statusSource,arena,false):null;
                    string directory=Path.Combine(output,id);Directory.CreateDirectory(directory);
                    long sampleTicks=0;int peakParticles=0;
                    try
                    {
                        for(int frame=0;frame<=20;frame++)
                        {
                            float progress=frame<=10?frame/10f*owner.ContactTime:Mathf.Lerp(owner.ContactTime,1,(frame-10)/10f);
                            owner.ResetEffect();if(status!=null)status.ClearStatus();
                            StartupSceneBuilder.RenderPreview(canvas,canvas.worldCamera,540,960,Path.Combine(directory,frame.ToString("D2")+".png"),()=>
                            {
                                arena.anchoredPosition=arenaPosition;arena.localScale=arenaScale;arena.localRotation=arenaRotation;
                                layout.RefreshItemDrawerLayout();Canvas.ForceUpdateCanvases();rect.ForceUpdateRectTransforms();
                                Vector2 from=skill.Kind==SkillKind.Buff||skill.Kind==SkillKind.Shield?layout.HitPoint(player):layout.CastPoint(player);
                                Vector2 to=skill.Kind==SkillKind.Buff||skill.Kind==SkillKind.Shield?from:layout.HitPoint(enemy);
                                Vector2 strike=layout.DirectStrikeDisplacement(player,enemy);
                                owner.AuthoredSequence.ConfigureCasterMotion(strike,from-player.rectTransform.anchoredPosition,false);
                                long before=Stopwatch.GetTimestamp();owner.Sample(from,to,progress,false,false);
                                var cameraFrame=SkillPrefabStudio.SampleAuthoredPreview(skill,owner.AuthoredSequence,strike,owner,player,enemy,progress,false,false,false);
                                arena.localScale=arenaScale*cameraFrame.Zoom;arena.anchoredPosition=arenaPosition+cameraFrame.Pan;
                                arena.localRotation=arenaRotation*Quaternion.Euler(0,0,cameraFrame.Tilt);
                                sampleTicks+=Stopwatch.GetTimestamp()-before;
                                peakParticles=Mathf.Max(peakParticles,owner.GetComponentsInChildren<ParticleSystem>().Sum(p=>p.particleCount));
                                if(status!=null)
                                {
                                    status.gameObject.SetActive(progress>=owner.ContactTime&&progress<1);
                                    if(status.gameObject.activeSelf)
                                    {
                                        var actor=skill.Kind==SkillKind.Debuff?enemy:player;
                                        status.rectTransform.position=actor.rectTransform.position;
                                        status.SetStatus(Mathf.Max(1,skill.DurationHits),100,0,1,120,true);
                                        status.Aura.Fit((layout.VisualCenter(actor).y-actor.rectTransform.anchoredPosition.y)*2,actor==enemy);
                                        status.Sample(progress*owner.Duration,false,false);
                                    }
                                }
                                layout.SyncGrounding();
                            });
                        }
                        Debug.Log("CINEMATIC_CAMERA_PREVIEW "+id+" frames=21 peakCpuParticles="+peakParticles+" meanSampleMs="+
                            (sampleTicks*1000.0/Stopwatch.Frequency/21).ToString("F3")+" (desktop Editor, not Android telemetry)");
                    }
                    finally
                    {
                        if(status!=null)Object.DestroyImmediate(status.gameObject);Object.DestroyImmediate(owner.gameObject);
                        arena.anchoredPosition=arenaPosition;arena.localScale=arenaScale;arena.localRotation=arenaRotation;
                    }
                }
                var electric=monsters.Where(m=>m.Element==MapElement.Electric&&m.Passive!=PassiveKind.None).OrderBy(m=>m.name).First();
                screen.PreviewBattle(map,defender,electric,true);
                var passive=(SkillPassivePresentation)data.FindProperty("_playerPassive").objectReferenceValue;
                for(int frame=0;frame<=20;frame++)
                {
                    string directory=Path.Combine(output,"electric-passive");Directory.CreateDirectory(directory);
                    StartupSceneBuilder.RenderPreview(canvas,canvas.worldCamera,540,960,Path.Combine(directory,frame.ToString("D2")+".png"),()=>
                    {layout.RefreshItemDrawerLayout();passive.Bind(electric,100,100,player,layout);passive.Sample(frame*.12f,false,false);});
                }
                Debug.Log("CINEMATIC_PASSIVE_CAMERA_PREVIEW "+electric.name+" actualPassive="+electric.Passive);
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);QualitySettings.SetQualityLevel(originalQuality,false);}
        }
    }
}
